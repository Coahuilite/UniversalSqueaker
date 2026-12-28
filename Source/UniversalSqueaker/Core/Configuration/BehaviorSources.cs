using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace UniversalSqueaker;

#if !US_DISCOVERY_CONTRACT
public enum BehaviorSourceIntent
{
    Unconfigured,
    Inherit,
    Bound
}

#endif
/// <summary>Configuration identity, not a running Pawn or an audio pool.</summary>
public sealed class BehaviorDomain : IEquatable<BehaviorDomain>
{
    public Kernel.AudioDomain Identity { get; }
    public string Family => Identity.Host;
    public string Namespace => Identity.ObjectNamespace ?? "";
    public string Target => Identity.IsNonPawn ? Identity.ObjectTarget! : Identity.Race.DefName;
    public string Child => Identity.Xenotype?.DefName ?? "";
    public BehaviorDomain(string family, string targetNamespace, string target, string child = "")
    {
        if (family is "Thing" or "WorldObject")
        {
            if (targetNamespace != "" || child != "")
                throw new ArgumentException("Native objects use an exact Def, not a race or legacy namespace");
            Identity = Kernel.AudioDomain.NativeObject(family, target);
            return;
        }
        // The NonPawn component rule has exactly ONE origin (Kernel.AudioDomain.HasLegacyNonPawnForm),
        // shared with the legacy key constructor, its parser and the unified bridge probe, so a config
        // row can never accept a shape the audio key would later reject.
        if ((family != "Pawn" && family != "NonPawn") || string.IsNullOrWhiteSpace(target)
            || target != target.Trim() || child != child.Trim()
            || (family == "Pawn" && targetNamespace != "")
            || (family == "NonPawn" && (child != "" || !Kernel.AudioDomain.HasLegacyNonPawnForm(targetNamespace, target))))
        {
            throw new ArgumentException("Invalid behavior domain");
        }
        Identity = family == "NonPawn" ? Kernel.AudioDomain.NonPawn(targetNamespace, target)
            : new Kernel.AudioDomain(new Kernel.RaceKey(target), child == "" ? null : new Kernel.XenotypeKey(child));
    }
    /// <summary>显式目标根（UNIFIED §3.1）：Pawn 剥离子域，NonPawn 恒等自身。</summary>
    public BehaviorDomain TargetRoot => new(Family, Namespace, Target);
    /// <summary>旧公开入口：保留为 <see cref="TargetRoot"/> 的别名；新代码用 TargetRoot/Subject。</summary>
    public BehaviorDomain Parent => TargetRoot;
    /// <summary>统一类别域身份投影（作者层/配置层分类身份；不替代采集事实的实例 token）。</summary>
    public Kernel.SubjectDomain Subject => Identity.Subject;
    public bool Equals(BehaviorDomain? other) => other != null && Identity.Equals(other.Identity);
    public override bool Equals(object? obj) => Equals(obj as BehaviorDomain);
    public override int GetHashCode() => Identity.GetHashCode();
}

/// <summary>Sparse parameter contribution. Null is absence; false and zero are present values.</summary>
public sealed class BehaviorValues
{
    private const string AgeResponse = "us.core/Age", MoodResponse = "us.core/Mood";
    // Rejection evidence only, never an executable old-format contribution or a serialized new field.
    internal string UnsupportedTiming = "";
    // Author-only. The public fields also form the SDK's player override input.
    internal double? Chance;
    internal bool? CheckSharedCooldown, WriteSharedCooldown;
    internal bool HasSourceTiming => Chance.HasValue || CheckSharedCooldown.HasValue || WriteSharedCooldown.HasValue;
    public bool? Enabled;
    public bool? TalkingEnabled;
    public bool? AgeEnabled;
    public bool? MoodEnabled;
    public Dictionary<string, double> ResponseParameters = new(StringComparer.Ordinal);
    public Dictionary<string, bool> ResponseEnabled = new(StringComparer.Ordinal);
    public Dictionary<string, bool> Participation = new(StringComparer.Ordinal);
    public BehaviorScope? Scope;
    public long? SimulationIntervalTicks;
    public double? InteractionIntervalSeconds;
    public double? Volume;
    public double? Pitch;
    public EatPhase? Phase;
    public EatNutritionScope? NutritionScope;
    public EatDrugScope? DrugScope;
    public bool? SelectRequirePlayerControlled, SelectRequireAwake, SelectRequireNotDowned;
    public BehaviorValues Copy()
    {
        var copy = (BehaviorValues)MemberwiseClone();
        copy.ResponseParameters = new Dictionary<string, double>(ResponseParameters, StringComparer.Ordinal);
        copy.ResponseEnabled = new Dictionary<string, bool>(ResponseEnabled, StringComparer.Ordinal);
        copy.Participation = new Dictionary<string, bool>(Participation, StringComparer.Ordinal);
        return copy;
    }
#if !US_DISCOVERY_CONTRACT
    internal bool SameDisplayInputs(BehaviorValues other)
        => UnsupportedTiming == other.UnsupportedTiming && Enabled == other.Enabled
            && Chance == other.Chance && CheckSharedCooldown == other.CheckSharedCooldown && WriteSharedCooldown == other.WriteSharedCooldown
            && TalkingEnabled == other.TalkingEnabled && AgeEnabled == other.AgeEnabled && MoodEnabled == other.MoodEnabled
            && Scope == other.Scope && Nullable.Equals(SimulationIntervalTicks, other.SimulationIntervalTicks)
            && Nullable.Equals(InteractionIntervalSeconds, other.InteractionIntervalSeconds)
            && Nullable.Equals(Volume, other.Volume) && Nullable.Equals(Pitch, other.Pitch)
            && Phase == other.Phase && NutritionScope == other.NutritionScope && DrugScope == other.DrugScope
            && SelectRequirePlayerControlled == other.SelectRequirePlayerControlled
            && SelectRequireAwake == other.SelectRequireAwake && SelectRequireNotDowned == other.SelectRequireNotDowned
            && ResponseParameters.SequenceEqual(other.ResponseParameters)
            && ResponseEnabled.SequenceEqual(other.ResponseEnabled) && Participation.SequenceEqual(other.Participation);

    public void Overlay(BehaviorValues value)
    {
        if (value.UnsupportedTiming != "") UnsupportedTiming = value.UnsupportedTiming;
        Enabled = value.Enabled ?? Enabled;
        Scope = value.Scope ?? Scope;
        SimulationIntervalTicks = value.SimulationIntervalTicks ?? SimulationIntervalTicks;
        InteractionIntervalSeconds = value.InteractionIntervalSeconds ?? InteractionIntervalSeconds;
        Chance = value.Chance ?? Chance;
        CheckSharedCooldown = value.CheckSharedCooldown ?? CheckSharedCooldown;
        WriteSharedCooldown = value.WriteSharedCooldown ?? WriteSharedCooldown;
        TalkingEnabled = value.TalkingEnabled ?? TalkingEnabled;
        AgeEnabled = value.AgeEnabled ?? AgeEnabled;
        MoodEnabled = value.MoodEnabled ?? MoodEnabled;
        foreach (var parameter in value.ResponseParameters)
        {
            ResponseParameters[parameter.Key] = parameter.Value;
        }
        foreach (var response in value.ResponseEnabled)
        {
            if (response.Key == AgeResponse)
            {
                AgeEnabled = response.Value;
            }
            else if (response.Key == MoodResponse)
            {
                MoodEnabled = response.Value;
            }
            else ResponseEnabled[response.Key] = response.Value;
        }
        foreach (var response in value.Participation)
        {
            Participation[response.Key] = response.Value;
        }
        Volume = value.Volume ?? Volume;
        Pitch = value.Pitch ?? Pitch;
        Phase = value.Phase ?? Phase;
        NutritionScope = value.NutritionScope ?? NutritionScope;
        DrugScope = value.DrugScope ?? DrugScope;
        SelectRequirePlayerControlled = value.SelectRequirePlayerControlled ?? SelectRequirePlayerControlled;
        SelectRequireAwake = value.SelectRequireAwake ?? SelectRequireAwake;
        SelectRequireNotDowned = value.SelectRequireNotDowned ?? SelectRequireNotDowned;
    }
#endif
    public bool Valid => UnsupportedTiming == "" && (!Scope.HasValue || Enum.IsDefined(typeof(BehaviorScope), Scope.Value))
        && (!Phase.HasValue || Enum.IsDefined(typeof(EatPhase), Phase.Value))
        && (!NutritionScope.HasValue || Enum.IsDefined(typeof(EatNutritionScope), NutritionScope.Value))
        && (!DrugScope.HasValue || Enum.IsDefined(typeof(EatDrugScope), DrugScope.Value))
        && (!SimulationIntervalTicks.HasValue || SimulationIntervalTicks.Value >= 0)
        && (!Chance.HasValue || Chance.Value is >= 0 and <= 1)
        && (!InteractionIntervalSeconds.HasValue || Finite(InteractionIntervalSeconds.Value) && InteractionIntervalSeconds.Value >= 0)
        && (!Volume.HasValue || Finite(Volume.Value) && Volume.Value >= 0 && Volume.Value <= float.MaxValue)
        && (!Pitch.HasValue || Finite(Pitch.Value) && Pitch.Value > 0 && Pitch.Value <= float.MaxValue)
        && ResponseParameters.All(x => Exact(x.Key) && Finite(x.Value))
        && ResponseEnabled.Keys.All(Exact) && Participation.Keys.All(Exact)
        && (!AgeEnabled.HasValue || !ResponseEnabled.ContainsKey(AgeResponse))
        && (!MoodEnabled.HasValue || !ResponseEnabled.ContainsKey(MoodResponse));
    public bool ApplicableTo(string family) => family == "Pawn" || !Phase.HasValue && !NutritionScope.HasValue && !DrugScope.HasValue
        && !SelectRequirePlayerControlled.HasValue && !SelectRequireAwake.HasValue && !SelectRequireNotDowned.HasValue
        && !AgeEnabled.HasValue && !MoodEnabled.HasValue && !TalkingEnabled.HasValue && !Scope.HasValue
        && !ResponseEnabled.ContainsKey(AgeResponse) && !ResponseEnabled.ContainsKey(MoodResponse);

    // Keep the author's spelling on an input row. Attribution follows the field
    // actually written by Overlay, including a later layer using the other spelling.
    public IEnumerable<string> PresentKeys() => Keys(applied: false);
    internal IEnumerable<string> AppliedKeys() => Keys(applied: true);
    private IEnumerable<string> Keys(bool applied)
    {
        if (Enabled.HasValue) yield return "enabled";
        if (Scope.HasValue) yield return "scope";
        if (SimulationIntervalTicks.HasValue) yield return "simulationIntervalTicks";
        if (InteractionIntervalSeconds.HasValue) yield return "interactionIntervalSeconds";
        if (Chance.HasValue) yield return "chance";
        if (CheckSharedCooldown.HasValue) yield return "checkSharedCooldown";
        if (WriteSharedCooldown.HasValue) yield return "writeSharedCooldown";
        if (TalkingEnabled.HasValue) yield return "talkingEnabled";
        if (Volume.HasValue) yield return "volume";
        if (Pitch.HasValue) yield return "pitch";
        if (AgeEnabled.HasValue) yield return "ageEnabled";
        if (MoodEnabled.HasValue) yield return "moodEnabled";
        if (Phase.HasValue) yield return "phase";
        if (NutritionScope.HasValue) yield return "nutritionScope";
        if (DrugScope.HasValue) yield return "drugScope";
        if (SelectRequirePlayerControlled.HasValue) yield return "selectRequirePlayerControlled";
        if (SelectRequireAwake.HasValue) yield return "selectRequireAwake";
        if (SelectRequireNotDowned.HasValue) yield return "selectRequireNotDowned";
        foreach (string key in ResponseEnabled.Keys)
            yield return key switch
            {
                AgeResponse when applied => "ageEnabled",
                MoodResponse when applied => "moodEnabled",
                _ => "response:" + key
            };
        foreach (string key in ResponseParameters.Keys) yield return "parameter:" + key;
        foreach (string key in Participation.Keys) yield return "participation:" + key;
    }
    private static bool Exact(string key) => !string.IsNullOrWhiteSpace(key) && key == key.Trim();
    private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
}

public sealed class BehaviorContribution
{
    public string Action = "";
    public BehaviorValues Values = new();
    public string[] RequiredFacts = Array.Empty<string>();
    public BehaviorContribution Copy() => new() { Action = Action, Values = Values.Copy(), RequiredFacts = (string[])RequiredFacts.Clone() };
}

public sealed class BehaviorSource
{
    public string Id = "";
    public BehaviorDomain Domain = new("Pawn", "", "invalid");
    public int Semantics = 1;
    public List<BehaviorContribution> Contributions = new();
    public BehaviorSource Copy() => new() { Id = Id, Domain = Domain, Semantics = Semantics, Contributions = Contributions.Select(x => x.Copy()).ToList() };
}

#if !US_DISCOVERY_CONTRACT
public sealed class BehaviorBinding
{
    public BehaviorDomain Domain = new("Pawn", "", "invalid");
    public BehaviorSourceIntent Intent;
    public string SourceId = "";
    public BehaviorSource? Snapshot;
    // A known, well-shaped old timing snapshot is retained for rejection/replacement, never executed.
    public string RejectedTimingXml = "";
    public string[] RejectedTimingActions = Array.Empty<string>();
    public string RejectedTimingReason => RejectedTimingXml == "" ? "" : "UnsupportedBehaviorTiming:" + SourceId
        + ":" + string.Join(",", RejectedTimingActions) + ":hardIntervalTicks; select Inherit or explicitly rebind an updated source";
    public BehaviorBinding Copy() => new() { Domain = Domain, Intent = Intent, SourceId = SourceId, Snapshot = Snapshot?.Copy(),
        RejectedTimingXml = RejectedTimingXml, RejectedTimingActions = (string[])RejectedTimingActions.Clone() };
}

/// <summary>Complete startup candidates, independently of audio enablement. Duplicates never win by order.</summary>
public sealed partial class BehaviorSourceDirectory
{
    private readonly BehaviorSource[] sources;
    private readonly HashSet<Kernel.AudioDomain> domains;
    private readonly Dictionary<Kernel.AudioDomain, BehaviorSource[]> candidates;
    private readonly Dictionary<string, string[]> lineages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Key, string BaseAction, bool InheritTicks, bool InheritSeconds)> plans = new(StringComparer.Ordinal);
    internal string[] Lineage(string action) => lineages.TryGetValue(action, out var path) ? path : new[] { action };

    // Only common tuning crosses an edge. A clock-specific field stops at the first
    // action that cannot use it, including when a later descendant uses that unit again.
    internal BehaviorValues Inherited(string action, string ancestor, BehaviorValues values)
    {
        long? ticks = values.SimulationIntervalTicks;
        double? seconds = values.InteractionIntervalSeconds;
        for (string key = action; key != ancestor && (ticks.HasValue || seconds.HasValue);)
        {
            var plan = plans[key];
            if (!plan.InheritTicks) ticks = null;
            if (!plan.InheritSeconds) seconds = null;
            key = plan.BaseAction;
        }
        return new BehaviorValues
        {
            Enabled = values.Enabled, Volume = values.Volume, Pitch = values.Pitch, TalkingEnabled = values.TalkingEnabled,
            SimulationIntervalTicks = ticks, InteractionIntervalSeconds = seconds
        };
    }

    public BehaviorSourceDirectory(IEnumerable<BehaviorSource> sources)
    {
        this.sources = sources.Distinct().Select(x => x.Copy()).ToArray();
        domains = new HashSet<Kernel.AudioDomain>(this.sources.Select(x => x.Domain.Identity));
        candidates = this.sources.GroupBy(x => x.Domain.Identity).ToDictionary(g => g.Key, g => g
            .GroupBy(x => x.Id, StringComparer.Ordinal).Where(x => x.Count() == 1).Select(x => x.Single())
            .Where(x => !x.Contributions.GroupBy(c => c.Action).Any(a => a.Count() > 1))
            .OrderBy(x => x.Id, StringComparer.Ordinal).ToArray());
    }
    public bool HasDomain(Kernel.AudioDomain domain) => domains.Contains(domain);
    public BehaviorSource[] Candidates(BehaviorDomain domain) => domain != null && candidates.TryGetValue(domain.Identity, out var values)
        ? values.Select(x => x.Copy()).ToArray() : Array.Empty<BehaviorSource>();
    public BehaviorSource? Find(BehaviorDomain domain, string id) => FindCaptured(domain, id)?.Copy();
    // Only the resolver borrows this frozen directory entry. Public readers keep copy isolation.
    internal BehaviorSource? FindCaptured(BehaviorDomain domain, string id) => domain != null && candidates.TryGetValue(domain.Identity, out var values)
        ? values.SingleOrDefault(x => x.Id == id) : null;
}

/// <summary>Only author contributions are retained here. Player settings stay in their existing records.</summary>
public sealed class BehaviorSourceState
{
    public readonly List<BehaviorBinding> Bindings = new();
    public BehaviorSourceState Copy()
    {
        var result = new BehaviorSourceState();
        result.Bindings.AddRange(Bindings.Select(x => x.Copy()));
        return result;
    }
    public BehaviorBinding Read(BehaviorDomain domain) => Bindings.SingleOrDefault(x => x.Domain.Equals(domain))?.Copy()
        ?? new BehaviorBinding { Domain = domain };

    public void Forget(BehaviorDomain domain)
    {
        Bindings.RemoveAll(x => x.Domain.Equals(domain));
        Bindings.Add(new BehaviorBinding { Domain = domain, Intent = BehaviorSourceIntent.Inherit });
    }

    public bool Bind(BehaviorDomain domain, string sourceId, BehaviorSourceDirectory directory)
    {
        var source = directory.Find(domain, sourceId);
        if (string.IsNullOrWhiteSpace(sourceId) || source == null || source.Semantics != 1 || source.Contributions.Any(x => !Valid(x, domain.Family)))
        {
            return false;
        }
        Bindings.RemoveAll(x => x.Domain.Equals(domain));
        Bindings.Add(new BehaviorBinding { Domain = domain, Intent = BehaviorSourceIntent.Bound, SourceId = sourceId, Snapshot = source });
        return true;
    }

    // Explicit Dev injection only; callers must choose it. Never invoked during ordinary initialization.
    public bool AdoptUniqueDevCandidate(BehaviorDomain domain, BehaviorSourceDirectory directory)
    {
        if (Read(domain).Intent != BehaviorSourceIntent.Unconfigured)
        {
            return false;
        }
        var choices = directory.Candidates(domain);
        return choices.Length == 1 && Bind(domain, choices[0].Id, directory);
    }

    public void Refresh(BehaviorSourceDirectory directory)
    {
        foreach (var binding in Bindings.Where(x => x.Intent == BehaviorSourceIntent.Bound))
        {
            if (binding.RejectedTimingXml != "") continue; // Recovery is an explicit domain transaction, not startup refresh.
            var current = directory.Find(binding.Domain, binding.SourceId);
            if (current == null || current.Semantics != 1)
            {
                continue;
            }
            // A bad action update preserves that action's last good contribution; unrelated actions refresh.
            var next = current.Copy();
            next.Contributions = current.Contributions.Where(x => Valid(x, current.Domain.Family)).Select(x => x.Copy()).ToList();
            foreach (var bad in current.Contributions.Where(x => !Valid(x, current.Domain.Family)))
            {
                var previous = binding.Snapshot?.Contributions.SingleOrDefault(x => x.Action == bad.Action);
                if (previous != null)
                {
                    next.Contributions.Add(previous.Copy());
                }
            }
            binding.Snapshot = next;
        }
    }

    private static bool Valid(BehaviorContribution value, string family) => Authoring.AuthorXml.ActionId(value.Action)
        && value.Values.Valid && value.Values.ApplicableTo(family) && value.Values.Participation.Count == 0
        && Responses.BehaviorContract.InvalidTimingUnit(value.Action, value.Values) == ""
        && value.RequiredFacts.All(x => !string.IsNullOrWhiteSpace(x));

    public BehaviorValues Resolve(BehaviorDomain domain, string action, BehaviorSourceDirectory directory,
        IEnumerable<BehaviorValues> playerLayers, Func<string, bool> implementationAvailable, out bool paused,
        Action<string>? reportPause = null)
        => Resolve(domain, action, directory, playerLayers, implementationAvailable, out paused, reportPause, null);

    public BehaviorValues Resolve(BehaviorDomain domain, string action, BehaviorSourceDirectory directory,
        IEnumerable<BehaviorValues> playerLayers, Func<string, bool> implementationAvailable, out bool paused,
        Action<string>? reportPause, IDictionary<string, string>? origins, ISet<string>? dependencies = null)
        => ResolveLayers(domain, action, directory, playerLayers, implementationAvailable, out paused, reportPause, origins, dependencies, Read);

    // A mutable authoring state still snapshots each layer before invoking callbacks. A published
    // configuration can borrow the same frozen binding for all actions without copying its subtree.
    internal static BehaviorValues ResolveLayers(BehaviorDomain domain, string action, BehaviorSourceDirectory directory,
        IEnumerable<BehaviorValues> playerLayers, Func<string, bool> implementationAvailable, out bool paused,
        Action<string>? reportPause, IDictionary<string, string>? origins, ISet<string>? dependencies,
        Func<BehaviorDomain, BehaviorBinding?> find)
    {
        var result = new BehaviorValues();
        paused = false;
        var path = directory.Lineage(action);
        Dictionary<string, (string Source, BehaviorContribution Row)>? inheritedRequirements = null;
        // 统一域身份：解算入口一次可复用 typed 映射，层序由 SubjectDomain 的 ExactDomain/TargetRoot
        // 状态机判定（root != exact）；合法 Pawn 与历史 NonPawn 在桥接形态中区分，非法投影走单层。
        bool hasAuthorSubLayer = domain.Identity.HasSeparateTargetRoot;
        foreach (var layer in hasAuthorSubLayer ? new[] { domain.TargetRoot, domain } : new[] { domain })
        {
            var binding = find(layer);
            if (binding == null || binding.Intent != BehaviorSourceIntent.Bound)
            {
                continue;
            }
            var current = directory.FindCaptured(layer, binding.SourceId);
            foreach (string key in path)
            {
                var contribution = FindContribution(binding, current, key, out bool fromSnapshot, out string failure);
                if (failure != "")
                {
                    paused = true;
                    reportPause?.Invoke(failure);
                    continue;
                }
                if (contribution == null) continue;

                bool own = key == action;
                if (own && !RequirementsAvailable(binding.SourceId, contribution)) paused = true;
                var values = own ? contribution.Values : directory.Inherited(action, key, contribution.Values);
                result.Overlay(values);
                foreach (string field in values.AppliedKeys())
                {
                    // An ancestor's requirements accompany only fields still read from it.
                    if (!own && contribution.RequiredFacts.Length != 0)
                        (inheritedRequirements ??= new(StringComparer.Ordinal))[field] = (binding.SourceId, contribution);
                    else inheritedRequirements?.Remove(field);
                    if (origins != null) origins[field] = "author:" + binding.SourceId
                        + "@" + layer.Family + ":" + layer.Namespace + ":" + layer.Target + ":" + layer.Child + (fromSnapshot ? ":snapshot" : "");
                }
            }
        }
        int playerIndex = 0;
        foreach (var player in playerLayers)
        {
            if (player.UnsupportedTiming != "") throw new ArgumentException(player.UnsupportedTiming);
            if (player.HasSourceTiming || !player.Valid || !player.ApplicableTo(domain.Family))
            {
                throw new ArgumentException("InvalidPlayerBehaviorContribution");
            }
            result.Overlay(player);
            foreach (string key in player.AppliedKeys())
            {
                inheritedRequirements?.Remove(key);
                if (origins != null) origins[key] = "player:" + playerIndex;
            }
            playerIndex++;
        }
        if (inheritedRequirements != null)
            foreach (var entry in inheritedRequirements.Values.Distinct())
                if (!RequirementsAvailable(entry.Source, entry.Row)) paused = true;
        return result;

        bool RequirementsAvailable(string source, BehaviorContribution row)
        {
            if (dependencies != null) foreach (string required in row.RequiredFacts) dependencies.Add(required);
            if (row.RequiredFacts.All(implementationAvailable)) return true;
            reportPause?.Invoke("MissingRequiredImplementation:" + source + ":" + row.Action);
            return false;
        }
    }

    private static BehaviorContribution? FindContribution(BehaviorBinding binding, BehaviorSource? current,
        string action, out bool fromSnapshot, out string failure)
    {
        fromSnapshot = false;
        failure = "";
        if (binding.RejectedTimingActions.Contains(action, StringComparer.Ordinal))
        {
            failure = binding.RejectedTimingReason;
            return null;
        }
        var live = current?.Contributions.SingleOrDefault(x => x.Action == action);
        if (current?.Semantics == 1)
        {
            // A valid live source omitting this action deliberately contributes nothing.
            if (live == null || Valid(live, binding.Domain.Family)) return live;
        }
        var saved = binding.Snapshot?.Contributions.SingleOrDefault(x => x.Action == action);
        if (current?.Semantics != 1 && binding.Snapshot?.Semantics != 1)
        {
            if (live != null || saved != null) failure = "IncompatibleAuthorSnapshot:" + binding.SourceId + ":" + action;
            return null;
        }
        fromSnapshot = true;
        if (binding.Snapshot?.Semantics != 1) saved = null;
        if (saved == null && live != null) failure = "InvalidAuthorContribution:" + binding.SourceId + ":" + action;
        return saved;
    }

    public string ToXml()
    {
        var document = new XmlDocument();
        var root = document.CreateElement("behaviorSources");
        root.SetAttribute("format", "1");
        document.AppendChild(root);
        foreach (var binding in Bindings.OrderBy(x => x.Domain.Family, StringComparer.Ordinal).ThenBy(x => x.Domain.Namespace, StringComparer.Ordinal)
            .ThenBy(x => x.Domain.Target, StringComparer.Ordinal).ThenBy(x => x.Domain.Child, StringComparer.Ordinal))
        {
            var node = document.CreateElement("binding");
            WriteDomain(node, binding.Domain);
            node.SetAttribute("intent", binding.Intent.ToString());
            node.SetAttribute("source", binding.SourceId);
            root.AppendChild(node);
            if (binding.RejectedTimingXml != "")
            {
                var rejected = new XmlDocument { XmlResolver = null };
                rejected.LoadXml(binding.RejectedTimingXml);
                node.AppendChild(document.ImportNode(rejected.DocumentElement!, true));
            }
            else if (binding.Snapshot != null)
            {
                WriteSource(document, node, binding.Snapshot);
            }
        }
        return root.OuterXml;
    }

    public static BehaviorSourceState FromXml(string xml)
    {
        var result = new BehaviorSourceState();
        if (string.IsNullOrEmpty(xml))
        {
            return result;
        }
        var document = new XmlDocument { XmlResolver = null };
        document.LoadXml(xml);
        var root = document.DocumentElement!;
        if (root.Name != "behaviorSources" || root.GetAttribute("format") != "1")
        {
            throw new ArgumentException("Unsupported behavior snapshot format");
        }
        CheckAttributes(root, "format");
        foreach (XmlElement node in root.ChildNodes.OfType<XmlElement>())
        {
            if (node.Name != "binding")
            {
                throw new ArgumentException("Unknown behavior state element " + node.Name);
            }
            CheckAttributes(node, "family", "namespace", "target", "child", "intent", "source");
            if (node.ChildNodes.OfType<XmlElement>().Any(x => x.Name != "snapshot") || node.ChildNodes.OfType<XmlElement>().Count() > 1)
            {
                throw new ArgumentException("Binding requires at most one snapshot");
            }
            var domain = ReadDomain(node);
            if (result.Bindings.Any(x => x.Domain.Equals(domain)))
            {
                throw new ArgumentException("Duplicate behavior domain");
            }
            var intent = (BehaviorSourceIntent)Enum.Parse(typeof(BehaviorSourceIntent), node.GetAttribute("intent"));
            if (!Enum.IsDefined(typeof(BehaviorSourceIntent), intent))
            {
                throw new ArgumentException("Invalid source intent");
            }
            var binding = new BehaviorBinding { Domain = domain, Intent = intent, SourceId = node.GetAttribute("source") };
            var snapshot = node["snapshot"];
            if (snapshot != null)
            {
                var legacy = snapshot.ChildNodes.OfType<XmlElement>().Where(x => x.Name == "action" && x.HasAttribute("hardIntervalTicks")).ToArray();
                if (legacy.Length == 0) binding.Snapshot = ReadSource(snapshot, domain, binding.SourceId);
                else
                {
                    // Validate everything except the precisely known rejected attribute. Unknown shapes
                    // still throw; removing it here never creates executable defaults for that action.
                    var shape = (XmlElement)snapshot.CloneNode(true);
                    foreach (XmlElement action in shape.ChildNodes.OfType<XmlElement>()) action.RemoveAttribute("hardIntervalTicks");
                    var validated = ReadSource(shape, domain, binding.SourceId);
                    if (validated.Semantics != 1 || validated.Contributions.Any(x => !Valid(x, domain.Family)))
                        throw new ArgumentException("Invalid author snapshot:" + binding.SourceId);
                    binding.RejectedTimingXml = snapshot.OuterXml;
                    binding.RejectedTimingActions = legacy.Select(x => x.GetAttribute("key")).ToArray();
                    validated.Contributions.RemoveAll(x => binding.RejectedTimingActions.Contains(x.Action, StringComparer.Ordinal));
                    binding.Snapshot = validated;
                }
            }
            if (binding.Snapshot?.Semantics == 1 && binding.Snapshot.Contributions.Any(x => !Valid(x, domain.Family)))
            {
                throw new ArgumentException("Invalid author snapshot");
            }
            if (intent == BehaviorSourceIntent.Bound && (binding.SourceId == "" || binding.Snapshot == null))
            {
                throw new ArgumentException("Bound source requires author snapshot");
            }
            if (intent != BehaviorSourceIntent.Bound && (binding.SourceId != "" || binding.Snapshot != null))
            {
                throw new ArgumentException("Unbound source cannot own snapshot");
            }
            result.Bindings.Add(binding);
        }
        return result;
    }

    public static BehaviorDomain ReadDomain(XmlElement node) => BehaviorSourceXml.ReadDomain(node);
    private static void WriteDomain(XmlElement node, BehaviorDomain domain)
    {
        node.SetAttribute("family", domain.Family);
        node.SetAttribute("namespace", domain.Namespace);
        node.SetAttribute("target", domain.Target);
        node.SetAttribute("child", domain.Child);
    }
    public static BehaviorSource ReadSource(XmlElement node, BehaviorDomain domain, string id) => BehaviorSourceXml.ReadSource(node, domain, id);
    private static void WriteSource(XmlDocument document, XmlElement parent, BehaviorSource source)
    {
        var node = document.CreateElement("snapshot");
        node.SetAttribute("semantics", source.Semantics.ToString(CultureInfo.InvariantCulture));
        parent.AppendChild(node);
        foreach (var contribution in source.Contributions.OrderBy(x => x.Action, StringComparer.Ordinal))
        {
            var action = document.CreateElement("action");
            action.SetAttribute("key", contribution.Action);
            var v = contribution.Values;
            Field(action, "enabled", v.Enabled);
            Field(action, "scope", v.Scope);
            Field(action, "simulationIntervalTicks", v.SimulationIntervalTicks);
            Field(action, "interactionIntervalSeconds", v.InteractionIntervalSeconds);
            Field(action, BehaviorSourceXml.SavedChance, v.Chance);
            Field(action, BehaviorSourceXml.SavedCheck, v.CheckSharedCooldown);
            Field(action, BehaviorSourceXml.SavedWrite, v.WriteSharedCooldown);
            Field(action, "talkingEnabled", v.TalkingEnabled);
            Field(action, "ageEnabled", v.AgeEnabled);
            Field(action, "moodEnabled", v.MoodEnabled);
            Field(action, "volume", v.Volume);
            Field(action, "pitch", v.Pitch);
            Field(action, "phase", v.Phase);
            Field(action, "nutritionScope", v.NutritionScope);
            Field(action, "drugScope", v.DrugScope);
            Field(action, "selectRequirePlayerControlled", v.SelectRequirePlayerControlled);
            Field(action, "selectRequireAwake", v.SelectRequireAwake);
            Field(action, "selectRequireNotDowned", v.SelectRequireNotDowned);
            foreach (var parameter in v.ResponseParameters.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var element = document.CreateElement("parameter");
                element.SetAttribute("key", parameter.Key);
                element.SetAttribute("value", parameter.Value.ToString("R", CultureInfo.InvariantCulture));
                action.AppendChild(element);
            }
            foreach (string identity in v.ResponseEnabled.Keys.OrderBy(x => x, StringComparer.Ordinal))
            {
                var element = document.CreateElement("response");
                element.SetAttribute("key", identity);
                if (v.ResponseEnabled.TryGetValue(identity, out bool enabled))
                {
                    element.SetAttribute("enabled", enabled.ToString());
                }
                action.AppendChild(element);
            }
            foreach (var pair in v.Participation.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var element = document.CreateElement("participation");
                element.SetAttribute("key", pair.Key); element.SetAttribute("apply", pair.Value.ToString());
                action.AppendChild(element);
            }
            if (contribution.RequiredFacts.Length > 0) action.SetAttribute("requires", string.Join(" ", contribution.RequiredFacts));
            node.AppendChild(action);
        }
    }
    private static void Field<T>(XmlElement node, string key, T? value) where T : struct
    {
        if (value.HasValue) node.SetAttribute(key, Convert.ToString(value.Value, CultureInfo.InvariantCulture)!);
    }

    public static bool ReadParticipation(string text) => BehaviorSourceXml.ReadParticipation(text);
    private static void CheckAttributes(XmlElement node, params string[] allowed) => BehaviorSourceXml.CheckAttributes(node, allowed);
}
#endif
