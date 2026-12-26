using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker;

/// <summary>The official product consumes the same admitted directory and publication contract
/// as any embedded product. No raw author XML is interpreted by the settings surface.</summary>
internal sealed class ProductCatalog
{
    private readonly UsClient client;
    private readonly UsCatalog catalog;
    private readonly HashSet<string> selections;
    internal string Id => client.PackageId;
    internal bool Ready => Configuration != null;
    internal BehaviorConfiguration Configuration { get; private set; } = null!;
    internal BehaviorSourceDirectory BehaviorSources { get; }

    internal ProductCatalog(UsClient client, UsCatalog catalog)
    {
        this.client = client;
        this.catalog = catalog;
        selections = new HashSet<string>(catalog.Packs.Select(p => p.Key), StringComparer.Ordinal);
        BehaviorSources = new BehaviorSourceDirectory(catalog.SourceDescriptions
            .SelectMany(xml => BehaviorSourceState.FromXml(xml).Bindings)
            .Select(row => row.Snapshot).OfType<BehaviorSource>());
        VoicePackDirectory.Refresh(catalog.Packs);
    }

    internal bool OwnsPack(string key) => selections.Contains(key);
    internal bool OwnsSource(string id) => catalog.Sources.Contains(id);
    internal bool OwnsAction(string id) => catalog.Actions.Contains(id);
    internal bool OtherProduct(string package) => catalog.OtherProducts.Contains(package);
    internal bool IsRelativeAction(string key) => catalog.RelativeActions.Contains(key);
    internal bool UnavailablePack(string key) => catalog.UnavailablePacks.Contains(key);
    internal bool ImplementationAvailable(string key) => catalog.AvailableFacts.Contains(key);
    internal bool OwnsTarget(string family, string ns, string target, string child)
        => catalog.Packs.Any(p => p.Family == family && p.Namespace == ns && p.Target == target
            && (child == "" || p.Child == "" || p.Child == child));

    internal UsExplanation[] Explain(string family, string target, string child) =>
        client.Explain(new UsTarget { Family = family, Target = target, Child = child });

    internal static (string ActionId, BehaviorValues Values) Preset(PresetActionValues item)
    {
        if (OfficialProduct.Instance?.Client.Resolve("us.configuration.preset", 1) is not Func<PresetActionValues, string> read)
            throw new InvalidOperationException("TemplateUnavailable");
        var row = UsWire.Read<UsOverride>(read(item));
        return (row.Action, row.Values.Deserialize<BehaviorValues>(UsWire.Format) ?? throw new JsonException("InvalidTemplate"));
    }

    internal string Validate(BehaviorConfiguration next, FloatRange distance, SqueakDevLoggingMode logging)
        => client.Validate(next.Project(this, distance, logging));

    internal void Publish(BehaviorConfiguration next, FloatRange distance, SqueakDevLoggingMode logging)
    {
        string reason = client.Publish(next.Project(this, distance, logging));
        if (reason != "") throw new InvalidOperationException(reason);
        Configuration = next;
    }
}

public sealed partial class BehaviorConfiguration
{
    internal UsSnapshot Project(ProductCatalog catalog, FloatRange distance, SqueakDevLoggingMode logging)
    {
        if (failure.Length != 0) throw new InvalidOperationException(failure);
        var selection = new List<UsSelection>();
        if (selectedPacks != null)
            foreach (var pair in selectedPacks)
            {
                var id = pair.Key;
                string family = id.Host, ns = id.ObjectNamespace ?? "";
                string target = id.IsNonPawn ? id.ObjectTarget! : id.Race.DefName;
                string child = id.Xenotype?.DefName ?? "";
                if (!catalog.OwnsTarget(family, ns, target, child)) continue;
                selection.Add(new UsSelection
                {
                    Family = family, Namespace = ns, Target = target, Child = child,
                    Keys = pair.Value.Where(key => HostPackSelection.Matches(catalog, id, key)).ToArray()
                });
            }

        var overrides = new List<UsOverride>();
        foreach (var row in players)
        {
            // Dormant rows remain in the owner's document. They acquire no authority in another product.
            if (!catalog.OwnsAction(row.Action)
                || row.Target != "" && !catalog.OwnsTarget(row.Family, row.Namespace, row.Target, row.Child)) continue;
            if (!row.ValidScope) throw new InvalidOperationException("InvalidPlayerScope");
            var parameters = row.Read();
            var values = JsonSerializer.SerializeToNode(parameters, UsWire.Format)!.AsObject();
            if (parameters.UnsupportedTiming.Length != 0)
                values["UnsupportedTiming"] = "UnsupportedBehaviorTiming:" + row.Action;
            overrides.Add(new UsOverride
            {
                Family = row.Family, Namespace = row.Namespace, Target = row.Target, Child = row.Child,
                Action = row.Action, Values = values
            });
        }
        return new UsSnapshot
        {
            Enabled = SystemEnabled, Activity = Activity, Volume = SystemVolume,
            AllowEggs = AllowEggs, TalkingScaling = TalkingScaling, Logging = logging.ToString(),
            FadeStart = distance.min, MaxDistance = distance.max, SourcesXml = sourcesXml,
            Selections = selection.ToArray(), Overrides = overrides.ToArray()
        };
    }
}

internal static class ContributionAccess
{
    internal static bool Allows(Def def) =>
        OfficialProduct.Instance?.Client.Resolve("us.configuration.contributes", 1) is Func<Def, bool> allows && allows(def);
}

internal static class VoicePackDirectory
{
    internal static IReadOnlyList<VoicePackInfo> Directory { get; private set; } = Array.Empty<VoicePackInfo>();

    internal static IEnumerable<VoicePackInfo> ForAssignments(SqueakXenotypeCatalogSnapshot catalog)
        => catalog.PackByKey.Values.Concat(Directory.Where(p =>
            p.scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject));

    internal static void Refresh(IEnumerable<UsPack> packs)
    {
        var declarations = DefDatabase<UsVoicePackDef>.AllDefsListForReading
            .ToLookup(d => (UsPackageIdentity.Of(d.modContentPack), d.defName));
        var entries = new List<VoicePackInfo>();
        foreach (var p in packs)
        {
            if (p.Family is not ("Pawn" or "Thing" or "WorldObject")) continue;
            var declaration = declarations[(p.PackageId, p.DefName)].FirstOrDefault(ContributionAccess.Allows);
            if (declaration == null) continue;
            entries.Add(new VoicePackInfo
            {
                defName = declaration.defName, label = declaration.label, description = declaration.description,
                modContentPack = declaration.modContentPack, weight = (float)p.Weight,
                scope = p.Family switch
                {
                    "Thing" => SqueakVoicePackScope.Thing,
                    "WorldObject" => SqueakVoicePackScope.WorldObject,
                    _ => p.Child == "" ? SqueakVoicePackScope.Race : SqueakVoicePackScope.Xenotype
                },
                raceDefName = p.Family == "Pawn" ? p.Target : "",
                targetDefName = p.Family == "Pawn" ? p.Child : p.Target,
                MappedActions = p.MappedActions.Length, HasBoundSounds = p.HasAudio
            });
        }
        Directory = entries.AsReadOnly();
        HostPackSelection.Index(Directory);
    }
}
