using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace UniversalSqueaker;

/// <summary>Neutral captured player row; empty Target denotes a service profile, never a sound pool.</summary>
public sealed class BehaviorPlayerOverride
{
    public readonly string Family, Namespace, Target, Child, Action;
    private readonly BehaviorValues values;
    public readonly bool ValidScope;
    public BehaviorPlayerOverride(string family, string targetNamespace, string target, string child, string action, BehaviorValues values, bool validScope = true)
    {
        Family = family; Namespace = targetNamespace; Target = target; Child = child; Action = action;
        this.values = values.Copy(); ValidScope = validScope;
    }
    public int Layer => Target == "" ? 0 : Child == "" ? 1 : 2;
    public bool Applies(BehaviorDomain domain) => Family == domain.Family && Namespace == domain.Namespace
        && (Target == "" || Target == domain.Target && (Child == "" || Child == domain.Child));
    public string Origin => "player:" + Family + ":" + Namespace + (Target == "" ? ":profile" : ":" + Target + ":" + Child);
    public BehaviorValues Read() => values.Copy();
    // Only the configuration fold reads this detached row; never overlay onto it.
    internal BehaviorValues Captured => values;

    // Exact detached row comparison for a known one-action publication. Keep sequence order:
    // origin selection and the technical display can distinguish otherwise equal dictionaries.
    internal bool SameDisplayInputs(BehaviorPlayerOverride other)
        => Family == other.Family && Namespace == other.Namespace && Target == other.Target
            && Child == other.Child && Action == other.Action && ValidScope == other.ValidScope
            && values.SameDisplayInputs(other.values);
}

/// <summary>Values/attribution for one action. Accessors never expose the captured mutable contribution.</summary>
public sealed class EffectiveBehavior
{
    private readonly BehaviorValues values;
    public readonly bool Paused;
    public readonly string Failure;
    public readonly IReadOnlyDictionary<string, string> Origins;
    public readonly IReadOnlyList<string> Dependencies;
    public EffectiveBehavior(BehaviorValues values, bool paused, string failure, IDictionary<string, string> origins, IEnumerable<string> dependencies)
        : this(paused, failure, values.Copy(), new Dictionary<string, string>(origins, StringComparer.Ordinal),
            dependencies.Distinct(StringComparer.Ordinal)) { }

    // The resolver transfers its private fold; public input and readback remain detached.
    internal EffectiveBehavior(bool paused, string failure, BehaviorValues values, Dictionary<string, string> origins, IEnumerable<string> dependencies)
    {
        this.values = values; Paused = paused; Failure = failure;
        Origins = new ReadOnlyDictionary<string, string>(origins);
        Dependencies = Array.AsReadOnly(dependencies.OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }
    internal BehaviorValues Captured => values;
    public BehaviorValues Read() => values.Copy();
}

/// <summary>A bounded decision snapshot: authors first, all player layers after them; system controls stay separate.</summary>
public sealed class BehaviorConfiguration
{
    public readonly long Id;
    public readonly bool SystemEnabled;
    public readonly double Activity, SystemVolume;
    public readonly Kernel.SelectionMode SourceMode;
    public readonly bool AllowEggs, TalkingScaling;
    private readonly Dictionary<Kernel.AudioDomain, HashSet<string>>? selectedPacks;
    public bool IsPackSelected(Kernel.AudioDomain domain, string key) => selectedPacks == null
        || selectedPacks.TryGetValue(domain, out var keys) && keys.Contains(key);
    private readonly Dictionary<BehaviorDomain, BehaviorBinding>? sources;
    private readonly string sourcesXml;
    private readonly BehaviorPlayerOverride[] players;
    private readonly ILookup<string, BehaviorPlayerOverride> playersByAction;
    private readonly HashSet<Kernel.AudioDomain> configuredDomains = new();
    // Expose only existing tuning addresses. A pack selection alone is not a tuning record.
    internal IEnumerable<Kernel.AudioDomain> ConfiguredXenotypes =>
        configuredDomains.Where(domain => domain.Xenotype.HasValue);
    public bool HasDomain(Kernel.AudioDomain domain) => configuredDomains.Contains(domain)
        || selectedPacks != null && selectedPacks.TryGetValue(domain, out var keys) && keys.Count != 0;
    private readonly string failure = "";
    public BehaviorConfiguration(string sourcesXml, IEnumerable<BehaviorPlayerOverride> players, bool enabled, double activity, double systemVolume,
        Kernel.SelectionMode sourceMode = Kernel.SelectionMode.Fallback, IEnumerable<Kernel.AudioPackSelection>? selection = null,
        bool allowEggs = false, bool talkingScaling = true, long revision = 0)
        : this(sourcesXml, players, enabled, activity, systemVolume, sourceMode, selection, allowEggs, talkingScaling, revision, null) { }

    internal BehaviorConfiguration(string sourcesXml, IEnumerable<BehaviorPlayerOverride> players, bool enabled, double activity, double systemVolume,
        Kernel.SelectionMode sourceMode, IEnumerable<Kernel.AudioPackSelection>? selection,
        bool allowEggs, bool talkingScaling, long revision, BehaviorConfiguration? previous)
    {
        Id = revision;
        // A captured row is sealed and owns its private values; Read still returns a copy. Capture
        // the current sequence on every publication, without copying those immutable rows again.
        this.players = players.ToArray();
        playersByAction = this.players.OrderBy(x => x.Layer).ToLookup(x => x.Action, StringComparer.Ordinal);
        this.sourcesXml = sourcesXml;
        SystemEnabled = enabled; Activity = activity; SystemVolume = systemVolume;
        SourceMode = sourceMode; AllowEggs = allowEggs; TalkingScaling = talkingScaling;
        if (selection != null)
        {
            selectedPacks = new Dictionary<Kernel.AudioDomain, HashSet<string>>();
            foreach (var row in selection) selectedPacks[row.Domain] = new HashSet<string>(row.Keys, StringComparer.Ordinal);
        }
        try
        {
            if (double.IsNaN(activity) || double.IsInfinity(activity) || activity <= 0 || double.IsNaN(systemVolume)
                || double.IsInfinity(systemVolume) || systemVolume < 0 || systemVolume > 1) throw new ArgumentException("InvalidSystemProfile");
            // The parsed state is private to immutable configurations and Resolve never mutates it.
            // Exact XML reuse does not skip capturing any public settings field/player/selection.
            sources = previous?.sources != null && string.Equals(previous.sourcesXml, sourcesXml, StringComparison.Ordinal)
                ? previous.sources : BehaviorSourceState.FromXml(sourcesXml).Bindings.ToDictionary(x => x.Domain);
            foreach (var domain in sources.Keys) configuredDomains.Add(domain.Identity);
            foreach (var row in this.players.Where(x => x.ValidScope && x.Target != ""))
                configuredDomains.Add(new BehaviorDomain(row.Family, row.Namespace, row.Target, row.Child).Identity);
        }
        catch (Exception error) { failure = "UnreadableBehaviorConfig:" + error.GetType().Name + ":" + error.Message; }
    }
    // No row is reprojected here. A real known mutation can be limited to one action only
    // when the currently published detached input proves every other action and the shared
    // environment/domain membership are identical. Unknown publications take the broad path.
    internal bool SameDisplayOutsideAction(BehaviorConfiguration other, string action)
    {
        if (SystemEnabled != other.SystemEnabled || !Activity.Equals(other.Activity)
            || !SystemVolume.Equals(other.SystemVolume) || SourceMode != other.SourceMode
            || AllowEggs != other.AllowEggs || TalkingScaling != other.TalkingScaling
            || sourcesXml != other.sourcesXml || failure != other.failure
            || !configuredDomains.SetEquals(other.configuredDomains)) return false;
        if ((selectedPacks == null) != (other.selectedPacks == null)) return false;
        if (selectedPacks != null && other.selectedPacks != null)
        {
            if (selectedPacks.Count != other.selectedPacks.Count) return false;
            foreach (var pair in selectedPacks)
                if (!other.selectedPacks.TryGetValue(pair.Key, out var keys) || !pair.Value.SetEquals(keys)) return false;
        }
        using var left = players.Where(row => row.Action != action).GetEnumerator();
        using var right = other.players.Where(row => row.Action != action).GetEnumerator();
        while (left.MoveNext())
            if (!right.MoveNext() || !left.Current.SameDisplayInputs(right.Current)) return false;
        return !right.MoveNext();
    }

    public EffectiveBehavior Resolve(BehaviorDomain domain, string action, BehaviorValues defaults, BehaviorSourceDirectory directory,
        Func<string, bool> implementationAvailable, IEnumerable<string>? fixedFacts = null)
        => ResolveCore(domain, domain.Family, domain.Namespace, action, defaults, directory, implementationAvailable, fixedFacts);

    // The policy creates a fresh set of defaults for this fold only. Public callers instead
    // retain ownership of their defaults and can still edit them after resolution.
    internal EffectiveBehavior ResolveAction(BehaviorDomain domain, Responses.ActionPlan action, UsResponsePolicy policy,
        BehaviorSourceDirectory directory, Func<string, bool> implementationAvailable)
        => ResolveCore(domain, domain.Family, domain.Namespace, action.Key, policy.Defaults(action, domain.Family),
            directory, implementationAvailable, action.RequiredFacts, ownsDefaults: true);

    public EffectiveBehavior ResolveProfile(string family, string targetNamespace, string action, BehaviorValues defaults, BehaviorSourceDirectory directory,
        Func<string, bool> implementationAvailable, IEnumerable<string>? fixedFacts = null)
        => ResolveCore(null, family, targetNamespace, action, defaults, directory, implementationAvailable, fixedFacts);

    // The management view can also ask which action contributed each winning field.
    // The playback path keeps its original attribution strings and allocates no trace.
    internal EffectiveBehavior Explain(BehaviorDomain? domain, string family, Responses.ActionPlan action,
        BehaviorValues defaults, BehaviorSourceDirectory directory, Func<string, bool> available,
        IDictionary<string, string>? sourceActions)
        => ResolveCore(domain, family, domain?.Namespace ?? "", action.Key, defaults, directory, available,
            action.RequiredFacts, sourceActions: sourceActions);

    private EffectiveBehavior ResolveCore(BehaviorDomain? domain, string family, string targetNamespace, string action,
        BehaviorValues defaults, BehaviorSourceDirectory directory, Func<string, bool> implementationAvailable, IEnumerable<string>? fixedFacts,
        bool ownsDefaults = false, IDictionary<string, string>? sourceActions = null)
    {
        var origins = new Dictionary<string, string>(StringComparer.Ordinal);
        var dependencies = new HashSet<string>(StringComparer.Ordinal);
        if (fixedFacts != null) foreach (string fact in fixedFacts) dependencies.Add(fact);
        string problem = failure;
        bool paused = failure != "";
        BehaviorValues? result = null;
        try
        {
            if (!paused)
            {
                var path = directory.Lineage(action);
                // Stable sort retains ancestor-to-child order within one target layer.
                // A narrow parent setting must still override a wider child setting.
                var rows = path.Length == 1 ? playersByAction[action]
                    : path.SelectMany(key => playersByAction[key]).OrderBy(row => row.Layer);
                var layers = rows.Where(x => domain != null ? x.Applies(domain)
                    : x.Target == "" && x.Family == family && x.Namespace == targetNamespace).ToArray();
                if (layers.Any(x => !x.ValidScope)) throw new ArgumentException("InvalidPlayerScope");
                BehaviorValues Values(BehaviorPlayerOverride row) => row.Action == action ? row.Captured : directory.Inherited(action, row.Action, row.Captured);
                if (domain != null)
                    result = BehaviorSourceState.ResolveLayers(domain, action, directory, layers.Select(Values), implementationAvailable,
                        out paused, reason => problem = reason, origins, dependencies, FindBinding, sourceActions);
                else
                    for (int i = 0; i < layers.Length; i++)
                    {
                        var values = Values(layers[i]); (result ??= new BehaviorValues()).Overlay(values);
                        foreach (string key in values.AppliedKeys()) origins[key] = "player:" + i;
                    }
                foreach (string key in origins.Keys.ToArray())
                    if (origins[key].StartsWith("player:", StringComparison.Ordinal))
                    {
                        var row = layers[int.Parse(origins[key].Substring(7), System.Globalization.CultureInfo.InvariantCulture)];
                        origins[key] = row.Origin;
                        if (sourceActions != null) sourceActions[key] = row.Action;
                    }
            }
            // Fill absent fields only after every sparse contribution has been folded.
            var completed = ownsDefaults ? defaults : defaults.Copy();
            foreach (string key in defaults.PresentKeys())
            {
                if (origins.ContainsKey(key)) continue;
                origins[key] = "package:" + action;
                if (sourceActions != null) sourceActions[key] = directory.DefaultSource(action, key);
            }
            if (result != null) completed.Overlay(result);
            result = completed;
            if (result.UnsupportedTiming != "") throw new ArgumentException(result.UnsupportedTiming);
            if (!result.Valid || !result.ApplicableTo(family)) throw new ArgumentException("InvalidEffectiveBehavior");
            if (result.Phase == EatPhase.Execution) dependencies.Add(EatPolicy.Execution);
            if (result.NutritionScope.HasValue && result.NutritionScope != EatNutritionScope.Any) dependencies.Add(EatPolicy.Nutrition);
            if (result.DrugScope.HasValue && result.DrugScope != EatDrugScope.Any) dependencies.Add(EatPolicy.Drug);
            if (result.SelectRequirePlayerControlled == true) dependencies.Add("us.core/PlayerControlled");
            if (result.SelectRequireAwake == true) dependencies.Add("us.core/Awake");
            if (result.SelectRequireNotDowned == true) dependencies.Add("us.core/NotDowned");
            foreach (string required in dependencies)
                if (!implementationAvailable(required)) { paused = true; problem = "MissingRequiredImplementation:" + required; }
        }
        catch (Exception error) { paused = true; problem = error.GetType().Name + ":" + error.Message; }
        return new EffectiveBehavior(paused, problem, result ?? new BehaviorValues(), origins, dependencies);
    }
    private BehaviorBinding? FindBinding(BehaviorDomain domain) => sources!.TryGetValue(domain, out var binding) ? binding : null;
}
