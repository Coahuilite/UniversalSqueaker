using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;
using UniversalSqueaker.Responses;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class RuntimeDomain
{
    // Validate closed write contracts strictly. Read models may grow optional fields.
    private static readonly JsonSerializerOptions submission = new(UsWire.Format)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };
    private long revision;
    private string? description;
    private readonly Dictionary<string, string> recommendations = new(StringComparer.Ordinal);

    // A hint is never a binding. Unknown IDs, conflicts and recommendations for a
    // different target must not affect admission, playback or other packs.
    internal void Recommend(string key, string? id)
    {
        if (!string.IsNullOrWhiteSpace(id)) recommendations[key] = id;
    }
    private SqueakDevLoggingMode logging;
    internal bool TraceEnabled => logging == SqueakDevLoggingMode.Enabled
#if US_DEV
        || logging == SqueakDevLoggingMode.Auto
#endif
        ;

    private IEnumerable<BehaviorSourceState> SourceCandidates()
    {
        foreach (var address in sourceDomains)
            foreach (var source in BehaviorSources.Candidates(address))
            {
                var state = new BehaviorSourceState();
                if (state.Bind(address, source.Id, BehaviorSources)) yield return state;
            }
    }

    private UsPack DescribePack(AudioInputBuilder.AdmittedVoicePack pack, ILookup<string, AudioCandidate> entries)
    {
        var target = pack.Domain;
        var names = pack.SelectionKey.Split(':', 2);
        return new UsPack
        {
            Key = pack.SelectionKey, PackageId = names[0], DefName = names[1], Weight = pack.Weight,
            Family = target.Family, Namespace = target.Namespace, Target = target.Target, Child = target.Child,
            RecommendedBehaviorSource = recommendations.TryGetValue(pack.SelectionKey, out var id)
                && new BehaviorSourceState().Bind(target, id, BehaviorSources) ? id : null,
            HasAudio = entries[pack.SelectionKey].Any(e => e.SoundIds.Count != 0),
            MappedActions = entries[pack.SelectionKey].Select(e => e.Action).Distinct(StringComparer.Ordinal).ToArray()
        };
    }

    internal string Describe()
    {
        if (description != null) return description;
        var entries = Inputs.Entries.ToLookup(e => e.PackKey, StringComparer.Ordinal);
        var members = SqueakerRuntime.Members(this);
        return description = UsWire.Write(new UsCatalog
        {
            OverrideScalars = UsScalar.Known,
            Packs = Inputs.Packs.Select(p => DescribePack(p, entries)).ToArray(),
            Sources = sources.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            Actions = Catalog.Actions.Select(a => a.Key).ToArray(), Members = members,
            RelativeActions = DefDatabase<UsActionDef>.AllDefsListForReading
                .Where(ContractAdapter.UsesDefName).Select(d => UsPackageIdentity.Of(d.modContentPack) + "/" + d.defName)
                .Where(OwnsAction).ToArray(),
            OtherProducts = LoadedModManager.RunningModsListForReading.Select(UsPackageIdentity.Of)
                .Where(OutsideProduct).Distinct(StringComparer.Ordinal).ToArray(),
            UnavailablePacks = SqueakerRuntime.Domains.Where(d => d != this).SelectMany(d => d.selections).ToArray(),
            // Pre-sources clients parse every XML description with a closed grammar.
            // Offer an extended choice only through the service-owned source catalog.
            SourceDescriptions = SourceCandidates()
                .Where(state => !state.Bindings.Any(b => b.Snapshot!.Contributions.Any(c => c.Values.HasSourceTiming)))
                .Select(candidate => candidate.ToXml()).ToArray(),
            AvailableFacts = Catalog.FactKeys.Where(f => SqueakerRuntime.ImplementationAvailable(Catalog, f)).ToArray()
        });
    }

    // A domain owns its own sparse rows. It has no authority to change another domain's
    // selection, even on a shared race. Preserve the difference between an empty row and no row.
    private bool Addressed(UsTarget target, bool profile)
    {
        if (target.Family is not ("Pawn" or "Thing" or "WorldObject") || target.Namespace != ""
            || target.Child == null || target.Child != target.Child.Trim()
            || target.Family != "Pawn" && target.Child != "") return false;
        if (target.Target == "") return profile && target.Child == "";
        return OwnsTarget(target.Family, target.Namespace, target.Target, target.Child);
    }

    // A genuinely missing author may still have a usable player-owned snapshot.
    // A present but refused integration must not be revived by a saved delegation.
    private bool OutsideProduct(string owner)
        => SqueakerRuntime.DomainFor(owner) is { } actual ? actual != this :
            KernelComposition.IsHost(owner) || DiscoveryRuntime.AcceptsPackage?.Invoke(owner) != true;

    private bool ForeignSource(string source)
    {
        int slash = source.IndexOf('/');
        if (slash <= 0) return false;
        string owner = source[..slash];
        return LoadedModManager.RunningModsListForReading.Any(mod => UsPackageIdentity.Of(mod) == owner)
            && OutsideProduct(owner);
    }

    internal string Submit(string body, bool publish)
    {
        try
        {
            var value = JsonSerializer.Deserialize<UsSnapshot>(body, submission);
            if (value == null) return "InvalidConfiguration";
            if (!double.IsFinite(value.Activity) || value.Activity <= 0
                || !double.IsFinite(value.Volume) || value.Volume is < 0 or > 1
                || !float.IsFinite(value.FadeStart) || !float.IsFinite(value.MaxDistance)
                || value.FadeStart < 0 || value.MaxDistance <= value.FadeStart
                || !Enum.TryParse<SqueakDevLoggingMode>(value.Logging, out var mode) || mode.ToString() != value.Logging
                || !Enum.IsDefined(mode)) return "InvalidSystemProfile";
            var selection = new List<AudioPackSelection>();
            var seen = new HashSet<AudioDomain>();
            foreach (var row in value.Selections)
            {
                if (!Addressed(row, false)) return "UnavailableTarget";
                var target = new BehaviorDomain(row.Family, row.Namespace, row.Target, row.Child);
                if (!seen.Add(target.Identity)) return "DuplicateSelection";
                foreach (var key in row.Keys)
                    if (!Inputs.Packs.Any(p => p.SelectionKey == key && p.Domain.Equals(target)))
                        return "UnavailablePack";
                selection.Add(new AudioPackSelection(target.Identity, row.Keys));
            }
            var overrides = new List<BehaviorPlayerOverride>();
            foreach (var row in value.Overrides)
            {
                if (!Addressed(row, true)) return "UnavailableTarget";
                if (Catalog.FindAction(row.Action) is not { } action) return "UnavailableAction";
                // Persisted legacy timing is rejection evidence. Keep the row (including
                // explicit false/zero) and pause only that action until the owner repairs it.
                bool legacy = row.Values.Remove("UnsupportedTiming", out var evidence);
                if (legacy && evidence?.GetValue<string>() != "UnsupportedBehaviorTiming:" + row.Action)
                    return "InvalidTimingEvidence";
                var parameters = row.Values.Deserialize<BehaviorValues>(submission);
                if (parameters == null || !parameters.Valid || !parameters.ApplicableTo(row.Family))
                    return "InvalidPlayerOverride";
                var rejected = BehaviorContract.InvalidParameters(action, parameters);
                if (rejected.Length != 0) return rejected;
                if (legacy) parameters.UnsupportedTiming = "UnsupportedBehaviorTiming:" + row.Action
                    + ":hardIntervalTicks; explicitly replace/reset this row using simulationIntervalTicks or interactionIntervalSeconds";
                overrides.Add(new BehaviorPlayerOverride(row.Family, row.Namespace, row.Target, row.Child, row.Action, parameters));
            }
            foreach (var binding in BehaviorSourceState.FromXml(value.SourcesXml).Bindings)
            {
                var target = binding.Domain;
                if (!OwnsTarget(target.Family, target.Namespace, target.Target, target.Child)) return "UnavailableTarget";
                if (binding.Intent == BehaviorSourceIntent.Bound && ForeignSource(binding.SourceId))
                    return "ForeignBehaviorSource";
            }
            var next = new BehaviorConfiguration(value.SourcesXml, overrides, value.Enabled, value.Activity,
                value.Volume, selection, value.AllowEggs, value.TalkingScaling, revision + 1, Configuration);
            if (next.Failure.Length != 0) return next.Failure;
            if (!publish) return "";
            logging = mode;
            SqueakLog.Configure(SqueakerRuntime.Domains.Any(d => d.TraceEnabled)
                ? SqueakDevLoggingMode.Enabled : SqueakDevLoggingMode.Disabled);
            revision = next.Id;
            Publish(next, new FloatRange(value.FadeStart, value.MaxDistance));
            return "";
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error))
        {
            return "InvalidConfiguration:" + error.GetType().Name;
        }
    }

    private bool Supports(string family, ActionPlan action)
    {
        if (family == "Pawn") return true;
        return !action.RequiresVocal
            && action.RequiredFacts.Any(f => f == UsSelectObservation.FactKey || Catalog.IsNotificationFact(f))
            && action.RequiredFacts.All(f => f == UsSelectObservation.FactKey || Catalog.HasProviderFact(f));
    }

    internal string Explain(string requested)
    {
        if (!Ready) return "[]";
        var target = UsWire.Read<UsTarget>(requested);
        if (!Addressed(target, true)) return "[]";
        string family = target.Family;
        bool Available(string key) => family == "Pawn" ? SqueakerRuntime.ImplementationAvailable(Catalog, key)
            : SqueakerRuntime.ObjectFactAvailable(Catalog, family, key);
        var rows = new List<UsExplanation>();
        foreach (var action in Catalog.Actions.Where(a => Supports(family, a)))
        {
            var effective = SqueakerRuntime.ExplainSubject(Configuration, action, family, target.Target, target.Child,
                Available, BehaviorSources);
            rows.Add(new UsExplanation
            {
                Action = action.Key, CanEditSeconds = action.AcceptsSeconds,
                BaseAction = action.BaseAction == action.Key || action.BaseAction.Length == 0 ? null : action.BaseAction,
                AllowedScopes = family != "Pawn" ? Array.Empty<string>() : Enum.GetValues<BehaviorScope>()
                    .Where(s => !BuiltInActionKeys.Contains(action.Key) || BuiltInPawnContracts.NormalizeScope(action.Key, s) == s)
                    .Select(s => s.ToString()).ToArray(),
                CanEditTicks = action.AcceptsTicks && (family == "Pawn" || action.RequiredFacts.Any(Catalog.IsNotificationFact)),
                UsesSelection = SelectConditions.UsesSelection(action.Condition), UsesEat = BehaviorContract.UsesEat(action.Condition),
                Values = DescribeValues(effective.Captured),
                Failure = effective.Failure, Paused = effective.Paused,
                Origins = new(effective.Origins, StringComparer.Ordinal), Dependencies = effective.Dependencies.ToArray()
            });
        }
        return UsWire.Write(rows);
    }

    internal string Preset(PresetActionValues item)
    {
        // A template has no write authority. The reader can only project rows that belong
        // to this product and refer to a valid action in this directory.
        var row = ContractAdapter.Preset(item);
        if (Catalog.FindAction(row.ActionId) is not { } plan
            || BehaviorContract.InvalidParameters(plan, row.Values) != "")
            throw new ArgumentException("UnavailableTemplateAction");
        return UsWire.Write(new UsOverride
        {
            Action = row.ActionId, Values = JsonSerializer.SerializeToNode(row.Values, UsWire.Format)!.AsObject()
        });
    }
}
