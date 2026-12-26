using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker.Authoring;

public sealed class VoiceEntry
{
    public string Key = "";
    public string Action = "";
    public string Sound = "";
    public List<string> Sounds = new();
    public Kernel.AgeBucket? Age;
    public bool Egg;
    public double Weight = 1;
    public bool? Enabled;
    public double? Volume;
    public double Pitch = 1;
    public Dictionary<string, bool> Participation = new(StringComparer.Ordinal);
}

/// <summary>RimWorld calls this same custom field loader during normal Def deserialization.</summary>
public sealed class VoicePackDeclaration
{
    public double Weight = 1;
    public double DefaultVolume = 1;
    public int FormatVersion = 1;
    public string Subject = "";
    public string? SubjectKind;
    public string Child = "";
    public readonly List<VoiceEntry> Entries = new();
    internal bool IgnoredLegacyFallbacks;
    public Dictionary<string, bool> Participation = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, bool>> ActionParticipation = new(StringComparer.Ordinal);

    internal void ValidateSubject()
    {
        if (!AuthorXml.ExactKey(Subject)) throw new ArgumentException("Expected an exact subject defName");
        if (SubjectKind != null && SubjectKind != "Thing" && SubjectKind != "WorldObject")
            throw new ArgumentException("Expected subject kind Thing or WorldObject");
        if (Child != "" && (!AuthorXml.ExactKey(Child) || SubjectKind == "WorldObject"))
            throw new ArgumentException("child must be an exact Pawn xenotype defName");
    }

    public void LoadDataFromXmlCustom(XmlNode node)
    {
        // A failed custom load must not leave a partially parsed pack eligible for admission.
        Subject = "";
        AuthorXml.Fields(node, "formatVersion", "subject", "child", "weight", "defaultVolume", "entries", "sounds", "fallbacks", "participation", "actionParticipation");
        var subject = node.SelectSingleNode("subject") ?? throw new ArgumentException("Missing subject defName");
        SubjectKind = subject.Attributes?["kind"]?.Value;
        if (subject.Attributes?.Count != (SubjectKind == null ? 0 : 1) || subject.ChildNodes.OfType<XmlElement>().Any())
            throw new ArgumentException("Expected subject text with only an optional kind attribute");
        var child = node.SelectSingleNode("child");
        if (child != null && (child.Attributes?.Count != 0 || child.ChildNodes.OfType<XmlElement>().Any()))
            throw new ArgumentException("Expected child xenotype defName text");
        Child = child == null ? "" : AuthorXml.Required(node, "child");
        Weight = double.Parse(node.SelectSingleNode("weight")?.InnerText ?? "1", CultureInfo.InvariantCulture);
        var volume = node.SelectSingleNode("defaultVolume");
        if (volume != null && (volume.Attributes?.Count != 0 || volume.ChildNodes.OfType<XmlElement>().Any()))
            throw new ArgumentException("Expected defaultVolume number");
        DefaultVolume = volume == null ? 1 : double.Parse(volume.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture);
        Participation = AuthorXml.Participation(node.SelectSingleNode("participation"));
        ActionParticipation.Clear();
        if (node.SelectSingleNode("actionParticipation")?.Attributes?.Count > 0)
        {
            throw new ArgumentException("Unexpected actionParticipation container attributes");
        }
        foreach (XmlNode action in AuthorXml.Elements(node.SelectSingleNode("actionParticipation")))
        {
            string key = action.Attributes?["action"]?.Value ?? "";
            if (action.Name != "li" || action.Attributes?.Count != 1 || !AuthorXml.ExactKey(key))
            {
                throw new ArgumentException("Expected pack-local action participation li with exact action");
            }
            ActionParticipation.Add(key, AuthorXml.Participation(action, actionContainer: true));
        }
        FormatVersion = AuthorXml.Version(node);
        Entries.Clear();
        // Retain only presence for a pack-level migration notice. Never bind legacy references.
        IgnoredLegacyFallbacks = node.SelectSingleNode("fallbacks") != null;
        foreach (XmlNode entry in AuthorXml.Elements(node.SelectSingleNode("entries")))
        {
            if (entry.Name != "li")
            {
                throw new ArgumentException("Unknown entries element " + entry.Name);
            }

            AuthorXml.Fields(entry, "key", "action", "sound", "sounds", "age", "egg", "weight", "enabled", "volume", "pitch", "participation");
            Entries.Add(ReadEntry(entry, AuthorXml.Required(entry, "key"), AuthorXml.Required(entry, "action")));
        }
        ReadSounds(node.SelectSingleNode("sounds"));
        Subject = subject.InnerText;
        ValidateSubject();
    }

    // Compact syntax expands once, before the ordinary pack validation and binding pass.
    // A variant key follows the action and reference, not its position in the file.
    private void ReadSounds(XmlNode? sounds)
    {
        if (sounds == null) return;
        if (sounds.Attributes?.Count > 0) throw new ArgumentException("Unexpected sounds attributes");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNode group in AuthorXml.Elements(sounds))
        {
            string action;
            if (group.Name == "li")
            {
                action = group.Attributes?["action"]?.Value ?? "";
                if (group.Attributes?.Count != 1 || !AuthorXml.ActionId(action))
                    throw new ArgumentException("Expected a sound group li with only a complete action ID");
            }
            else
            {
                action = "us.core/" + group.Name;
                if (group.Attributes?.Count > 0 || !CoreActions.All.Contains(action))
                    throw new ArgumentException("Unknown built-in sound group or unexpected attributes: " + group.Name);
            }
            if (!seen.Add(action)) throw new ArgumentException("Duplicate sound group: " + action);
            if (!group.ChildNodes.OfType<XmlElement>().Any())
            {
                AddVariant(action, group);
                continue;
            }
            foreach (XmlNode variant in AuthorXml.Elements(group))
            {
                if (variant.Name != "li" || variant.Attributes?.Count > 0)
                    throw new ArgumentException("Expected a sound variant li without attributes in " + action);
                AddVariant(action, variant);
            }
        }
    }

    private void AddVariant(string action, XmlNode variant)
    {
        if (!variant.ChildNodes.OfType<XmlElement>().Any())
        {
            string sound = AuthorXml.Required(variant, ".");
            Entries.Add(new VoiceEntry { Action = action, Sound = sound, Key = VariantKey(action, sound) });
            return;
        }
        AuthorXml.Fields(variant, "key", "sound", "age", "egg", "weight", "enabled", "volume", "pitch", "participation");
        foreach (XmlNode field in AuthorXml.Elements(variant))
            if (field.Name != "participation" && (field.Attributes?.Count > 0 || field.ChildNodes.OfType<XmlElement>().Any()))
                throw new ArgumentException("Expected a scalar sound variant field: " + field.Name);
        string reference = AuthorXml.Required(variant, "sound");
        string key = variant.SelectSingleNode("key") == null ? VariantKey(action, reference) : AuthorXml.Required(variant, "key");
        Entries.Add(ReadEntry(variant, key, action));
    }

    // Escape only the action component. Built-in keys and the original sound text stay unchanged.
    private static string VariantKey(string action, string sound)
        => "auto:" + action.Replace("%", "%25").Replace(":", "%3A") + ":" + sound;

    private static VoiceEntry ReadEntry(XmlNode entry, string key, string action)
    {
        var weightText = entry.SelectSingleNode("weight")?.InnerText;
        var enabledText = entry.SelectSingleNode("enabled")?.InnerText;
        var volumeText = entry.SelectSingleNode("volume")?.InnerText;
        return new VoiceEntry
        {
            Key = key,
            Action = action,
            Sound = entry.SelectSingleNode("sound") == null ? "" : AuthorXml.Required(entry, "sound"),
            Sounds = AuthorXml.Elements(entry.SelectSingleNode("sounds")).Select(x => x.Name == "li" ? AuthorXml.Required(x, ".") : throw new ArgumentException("Expected sound li")).ToList(),
            Age = entry.SelectSingleNode("age") == null ? null : (Kernel.AgeBucket)Enum.Parse(typeof(Kernel.AgeBucket), AuthorXml.Required(entry, "age")),
            Egg = bool.Parse(entry.SelectSingleNode("egg")?.InnerText ?? "false"),
            Weight = weightText == null ? 1 : double.Parse(weightText, CultureInfo.InvariantCulture),
            Enabled = enabledText == null ? null : bool.Parse(enabledText),
            Volume = volumeText == null ? null : double.Parse(volumeText, CultureInfo.InvariantCulture),
            Pitch = double.Parse(entry.SelectSingleNode("pitch")?.InnerText ?? "1", CultureInfo.InvariantCulture),
            Participation = AuthorXml.Participation(entry.SelectSingleNode("participation"))

        };
    }
}

public sealed class ActionDeclaration
{
    public int FormatVersion = 1;
    public string Key = "";
    public string BaseAction = "";
    public Condition Condition = new("all");
    public bool Sustained;
    public int Priority;
    public long? Interval;
    public double? InteractionIntervalSeconds;
    public double? Chance;
    public bool CheckShared = true, WriteShared = true;
    public bool RequiresVocal;
    public bool? TalkingEnabled;
    private bool useDefName;
    internal ActionDeclaration ForDef(string defIdentity)
    {
        if (!useDefName) return this;
        var resolved = (ActionDeclaration)MemberwiseClone();
        resolved.Key = defIdentity;
        return resolved;
    }
    public void LoadDataFromXmlCustom(XmlNode node)
    {
        // A failed parse must never acquire a working identity from its containing Def.
        Key = "";
        useDefName = false;
        AuthorXml.Fields(node, "formatVersion", "key", "baseAction", "condition", "playback", "priority", "intervalTicks", "interactionIntervalSeconds", "chance", "checkShared", "writeShared", "requiresVocal", "talkingEnabled");
        string playback = node.SelectSingleNode("playback")?.InnerText ?? "OneShot";
        if (playback != "OneShot" && playback != "Sustained")
        {
            throw new ArgumentException("Expected OneShot or Sustained playback");
        }
        Sustained = playback == "Sustained";
        FormatVersion = AuthorXml.Version(node);
        string? key = node.SelectSingleNode("key") == null ? null : AuthorXml.Required(node, "key");
        BaseAction = node.SelectSingleNode("baseAction") == null ? "" : AuthorXml.Required(node, "baseAction");
        Priority = int.Parse(node.SelectSingleNode("priority")?.InnerText ?? "0", CultureInfo.InvariantCulture);
        Interval = node.SelectSingleNode("intervalTicks") is { } ticks ? long.Parse(ticks.InnerText, CultureInfo.InvariantCulture) : null;
        InteractionIntervalSeconds = node.SelectSingleNode("interactionIntervalSeconds") is { } seconds ? double.Parse(seconds.InnerText, CultureInfo.InvariantCulture) : null;
        Chance = node.SelectSingleNode("chance") is { } chance ? double.Parse(chance.InnerText, CultureInfo.InvariantCulture) : null;
        CheckShared = bool.Parse(node.SelectSingleNode("checkShared")?.InnerText ?? "true");
        WriteShared = bool.Parse(node.SelectSingleNode("writeShared")?.InnerText ?? "true");
        RequiresVocal = bool.Parse(node.SelectSingleNode("requiresVocal")?.InnerText ?? "false");
        TalkingEnabled = node.SelectSingleNode("talkingEnabled") is { } talking ? bool.Parse(talking.InnerText) : null;
        var roots = AuthorXml.Elements(node.SelectSingleNode("condition")).ToArray();
        if (roots.Length != 1)
        {
            throw new ArgumentException("condition requires exactly one root expression");
        }

        var root = roots[0];
        Condition = AuthorXml.Condition(root);
        Key = key ?? "";
        useDefName = key == null;
    }
}

public static partial class AuthorXml
{
    public static Dictionary<string, bool> Participation(XmlNode? node, bool actionContainer = false)
    {
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        if (node?.Attributes?.Count > (actionContainer ? 1 : 0))
        {
            throw new ArgumentException("Unexpected participation container attributes");
        }
        foreach (XmlNode entry in Elements(node))
        {
            if (entry.Name != "li" || entry.Attributes?.Count != 1 || entry.Attributes["key"] == null
                || entry.ChildNodes.OfType<XmlElement>().Any())
            {
                throw new ArgumentException("Expected participation li with key and Apply or Skip text");
            }
            string key = entry.Attributes["key"]!.Value;
            if (!ExactKey(key))
            {
                throw new ArgumentException("Invalid participation identity");
            }
            result.Add(key, BehaviorSourceXml.ReadParticipation(entry.InnerText));
        }
        return result;
    }
    public static void Fields(XmlNode node, params string[] allowed)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (!allowed.Contains(child.Name) || !seen.Add(child.Name))
            {
                throw new ArgumentException("Unknown/duplicate field " + child.Name);
            }
        }
    }

    public static IEnumerable<XmlNode> Elements(XmlNode? node)
    {
        if (node == null)
        {
            yield break;
        }

        foreach (XmlNode child in node.ChildNodes)
        {
            if (child.NodeType == XmlNodeType.Element)
            {
                yield return child;
            }
            else if (child.NodeType != XmlNodeType.Comment && !string.IsNullOrWhiteSpace(child.InnerText))
            {
                throw new ArgumentException("Unexpected text in " + node.Name);
            }
        }
    }

    public static int Version(XmlNode node)
    {
        var text = node.SelectSingleNode("formatVersion")?.InnerText;
        int version = text == null ? 1 : int.Parse(text, CultureInfo.InvariantCulture);
        if (version != 1)
        {
            throw new ArgumentException("Unsupported formatVersion: " + version);
        }

        return version;
    }

    public static string Required(XmlNode node, string name)
    {
        string value = node.SelectSingleNode(name)?.InnerText ?? "";
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
        {
            throw new ArgumentException("Invalid " + name);
        }

        return value;
    }

    public static Condition Condition(XmlNode node)
    {
        if (node.Attributes?.Count > 0)
        {
            throw new ArgumentException("Condition attributes are not supported");
        }

        if (node.Name == "ref")
        {
            if (node.ChildNodes.Cast<XmlNode>().Any(x => x.NodeType == XmlNodeType.Element))
            {
                throw new ArgumentException("ref must be a text leaf");
            }

            return new Condition("ref", Required(node, "."));
        }

        if (node.Name != "all" && node.Name != "any" && node.Name != "not")
        {
            throw new ArgumentException("Unknown condition " + node.Name);
        }

        var children = Elements(node).Select(Condition).ToArray();
        if (children.Length == 0 || (node.Name == "not" && children.Length != 1))
        {
            throw new ArgumentException("Invalid condition arity");
        }

        return new Condition(node.Name, "", children);
    }
}

public interface IUsDefinitionProvider
{
    void Collect(ProviderBatch batch);
}

public interface IUsFactSource
{
    string Key { get; }

    Truth Capture(string subject);
}

public sealed class ProviderBatch
{
    private readonly List<IUsFactSource> facts = new();
    private readonly List<IUsResponseRule> responses = new();
    public IReadOnlyList<IUsFactSource> Facts => facts;
    public IReadOnlyList<IUsResponseRule> Responses => responses;

    public void AddResponse(IUsResponseRule response)
    {
        if (response == null)
        {
            throw new ArgumentNullException(nameof(response));
        }
        responses.Add(response);
    }

    public void AddFactSource(IUsFactSource fact)
    {
        if (fact == null)
        {
            throw new ArgumentNullException(nameof(fact));
        }

        facts.Add(fact);
    }
}

#if !US_DISCOVERY_CONTRACT
/// <summary>Captured author facts beside the retained issue text; exception details are never reason codes.</summary>
internal readonly struct AuthoringIssue
{
    internal readonly string Message, Target, Reason;
    internal readonly string? Source, Detail, Action, Claim;
    internal readonly bool DetailOnly;
    internal AuthoringIssue(string message, string target, string reason, string? source = null, string? detail = null,
        string? action = null, string? claim = null, bool detailOnly = false)
    { Message = message; Target = target; Reason = reason; Source = source; Detail = detail; Action = action; Claim = claim; DetailOnly = detailOnly; }
    // Original input facts distinguish once claims; this value is never a display field.
    internal static string Inputs(string? target, string? source = null, string? action = null)
        => Part(target) + Part(source) + Part(action);
    private static string Part(string? value) => value == null ? "-:" : value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value;
}

public sealed class DefinitionCatalog
{
    private bool published;
    internal bool IsPublished => published;
    private BehaviorSourceDirectory? sourceDirectory;
    private ActionPlan[]? stateCandidates;
    private Dictionary<string, ActionPlan[]>? eventCandidates;
    public DefinitionCatalog Publish()
    {
        if (published) return this;
        sourceDirectory = new BehaviorSourceDirectory(behaviorSources, actions.Values);
        stateCandidates = actions.Values.ToArray();
        eventCandidates = stateCandidates.SelectMany(action => action.RequiredFacts, (action, fact) => (action, fact))
            .GroupBy(x => x.fact, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(x => x.action).ToArray(), StringComparer.Ordinal);
        published = true;
        return this;
    }
    private void RequireBuilding() { if (published) throw new InvalidOperationException("DefinitionRevisionAlreadyPublished"); }
    public DefinitionCatalog NextRevision()
    {
        var next = new DefinitionCatalog(0, 0, true);
        next.facts.Clear(); foreach (var pair in facts) next.facts.Add(pair.Key, pair.Value);
        next.actions.Clear(); foreach (var pair in actions) next.actions.Add(pair.Key, pair.Value);
        next.responses.Clear(); foreach (var pair in responses) next.responses.Add(pair.Key, pair.Value);
        foreach (var pair in notifications) next.notifications.Add(pair.Key, pair.Value);
        foreach (var source in behaviorSources) next.behaviorSources.Add(source.Copy());
        next.Issues.AddRange(Issues);
        next.IssueRecords.AddRange(IssueRecords);
        return next;
    }
    private readonly Dictionary<string, RegisteredFact> facts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ActionPlan> actions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> notifications = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IUsResponseRule> responses = new(StringComparer.Ordinal)
    {
        ["us.core/Age"] = new NativeAgeResponse(),
        ["us.core/Mood"] = new MoodResponse()
    };
    public IUsResponseRule[] Responses => responses.Values.ToArray();
    // Published keys and stages are captured at registration. An editable catalog still needs
    // one detached snapshot before any random, sound-gate or dispatch callback can re-enter.
    internal IReadOnlyDictionary<string, IUsResponseRule> CaptureResponses() => published
        ? responses : new Dictionary<string, IUsResponseRule>(responses, StringComparer.Ordinal);
    public readonly List<string> Issues = new();
    internal readonly List<AuthoringIssue> IssueRecords = new();
    internal void AddIssue(string message, string target, string reason, string? source = null, string? detail = null, string? action = null, string? claim = null)
    {
        Issues.Add(message);
        IssueRecords.Add(new AuthoringIssue(message, target, reason, source, detail ?? message, action, claim));
    }
    public DefinitionCatalog(long workInterval, long woundedInterval, bool fullDevCandidate = false)
    {
        foreach (var builtIn in BuiltInPawnContracts.Create(workInterval, woundedInterval, fullDevCandidate))
        {
            foreach (string fact in builtIn.RequiredFacts)
            {
                if (!facts.ContainsKey(fact))
                {
                    facts.Add(fact, new RegisteredFact(new BuiltInFact(fact), "us.core"));
                }
            }
            actions.Add(builtIn.Key, builtIn);
        }
        if (fullDevCandidate)
        {
            foreach (string key in new[] { "IngestionExecution", "IngestibleNutrition", "IngestibleDrug", "IngestionResultEvent", "ActiveCommand", "PlayerControlled", "Awake", "NotDowned", "PlayerEquipCommand", "Responsive", "HasCurrentInjury", "BiotechAvailable" })
            {
                string identity = "us.core/" + key;
                facts.Add(identity, new RegisteredFact(new BuiltInFact(identity), "us.core"));
            }
        }
    }

    public ActionPlan[] Actions => actions.Values.ToArray();
    internal ActionPlan? FindAction(string key) => actions.TryGetValue(key, out var action) ? action : null;
    internal bool IsPublishedStateSet(ActionPlan[] candidates) => ReferenceEquals(candidates, stateCandidates);

    // Borrowed in declaration order. Only index declared facts, never an incoming event or filter.
    internal ActionPlan[] Candidates(bool stateOpportunity, string eventFact, string? actionFilter = null)
    {
        if (actionFilter != null)
            return actions.TryGetValue(actionFilter, out var action) && (stateOpportunity || action.RequiresFact(eventFact))
                ? new[] { action } : Array.Empty<ActionPlan>();
        if (!published) return actions.Values.Where(x => stateOpportunity || x.RequiresFact(eventFact)).ToArray();
        if (stateOpportunity) return stateCandidates!;
        return eventFact != null && eventCandidates!.TryGetValue(eventFact, out var matches) ? matches : Array.Empty<ActionPlan>();
    }

    public bool HasAction(string key) => actions.ContainsKey(key);
    public bool TryGetNotificationFact(string actionId, out string factId) => notifications.TryGetValue(actionId, out factId!);
    internal string? KnownAction(string? key) => key != null && actions.TryGetValue(key, out var action) ? action.Key : null;
    private readonly List<BehaviorSource> behaviorSources = new();
    public BehaviorSourceDirectory BehaviorSources => sourceDirectory ?? new(behaviorSources, actions.Values);
    public bool HasFact(string key) => facts.ContainsKey(key);
    // The host supplies only the built-ins it actually observes. External facts are captured
    // against the same instance key, and declared notifications have explicit true/false values.
    internal bool HasProviderFact(string key) => facts.TryGetValue(key, out var fact) && fact.Provider != "us.core";
    internal bool IsNotificationFact(string key) => facts.TryGetValue(key, out var fact) && fact.Provider == "us.notification";
    public IEnumerable<string> FactKeys => facts.Keys;
    // A second host must pass the same checks as the first. Hide only the
    // provisional notification in a detached copy, never in the live catalog.
    internal bool ValidateCompetingNotification(NotificationContract contract)
    {
        var check = NextRevision();
        if (check.notifications.TryGetValue(contract.ActionId, out var fact))
        {
            check.notifications.Remove(contract.ActionId);
            check.actions.Remove(contract.ActionId);
            check.facts.Remove(fact);
        }
        return check.DeclareNotification(contract);
    }

    public bool DeclareNotification(NotificationContract contract)
    {
        RequireBuilding();
        if (contract == null) throw new ArgumentNullException(nameof(contract));
        if (actions.ContainsKey(contract.ActionId) || facts.ContainsKey(contract.FactId))
        {
            AddIssue("Notification:" + contract.ActionId + ":DuplicateIdentity", KnownAction(contract.ActionId) ?? "Notification", "DuplicateIdentity", source: "Notification", claim: AuthoringIssue.Inputs(contract.ActionId));
            return false;
        }
        facts.Add(contract.FactId, new RegisteredFact(new BuiltInFact(contract.FactId), "us.notification"));
        var declaration = new ActionDeclaration
        {
            Key = contract.ActionId, Interval = contract.IntervalTicks, Priority = contract.Priority,
            Condition = new Condition("all", "", new Condition("ref", contract.FactId), contract.Restriction)
        };
        if (AddAction(declaration))
        {
            notifications.Add(contract.ActionId, contract.FactId);
            return true;
        }
        facts.Remove(contract.FactId);
        return false;
    }
    public void AddBehaviorSource(BehaviorSource source) => AddBehaviorSource(source, null);
    // Only the native adapter supplies a loaded Def identity; public source input remains unconfirmed.
    internal void AddBehaviorSource(BehaviorSource source, string? diagnosticTarget)
    {
        RequireBuilding();
        behaviorSources.Add(source.Copy());
        foreach (var contribution in source.Contributions)
            foreach (string required in contribution.RequiredFacts.Where(x => !HasFact(x)))
                AddIssue(source.Id + ":" + contribution.Action + ":Missing required fact " + required,
                    diagnosticTarget ?? "BehaviorSource", "MissingRequiredFact", action: KnownAction(contribution.Action),
                    claim: AuthoringIssue.Inputs(source.Id, required, contribution.Action));
    }

    public bool AddProvider(IUsDefinitionProvider provider) =>
        AddProvider(provider, provider?.GetType().FullName ?? provider?.GetType().Name ?? "Provider");

    internal bool AddProvider(IUsDefinitionProvider provider, string providerId,
        ISet<string>? admittedFacts = null, ISet<string>? admittedResponses = null)
    {
        RequireBuilding();
        try
        {
            var batch = new ProviderBatch();
            provider.Collect(batch);
            var pending = new Dictionary<string, RegisteredFact>(StringComparer.Ordinal);
            var pendingResponses = new Dictionary<string, IUsResponseRule>(StringComparer.Ordinal);
            foreach (var fact in batch.Facts)
            {
                // Key is author code: read exactly once before publishing any fact.
                string key = fact.Key;
                if (!AuthorXml.ExactKey(key) || facts.ContainsKey(key) || admittedFacts?.Contains(key) == true || pending.ContainsKey(key))
                {
                    throw new ArgumentException("Duplicate/invalid fact " + key);
                }

                pending.Add(key, new RegisteredFact(fact, providerId));
            }

            foreach (var response in batch.Responses)
            {
                string key = response.Key;
                var stage = response.Stage;
                if (!AuthorXml.ExactKey(key) || responses.ContainsKey(key) || admittedResponses?.Contains(key) == true || pendingResponses.ContainsKey(key)
                    || !Enum.IsDefined(typeof(ResponseStage), stage))
                {
                    throw new ArgumentException("Duplicate/invalid response " + key);
                }
                pendingResponses.Add(key, new RegisteredResponse(key, stage, response));
            }
            foreach (var entry in pending)
            {
                facts.Add(entry.Key, entry.Value);
                admittedFacts?.Add(entry.Key);
            }
            foreach (var entry in pendingResponses)
            {
                responses.Add(entry.Key, entry.Value);
                admittedResponses?.Add(entry.Key);
            }

            return true;
        }
        catch (Exception error)
        {
            AddIssue("Provider:" + error.Message, providerId, "ProviderRejected", detail: error.Message);
            return false;
        }
    }

    public bool AddAction(ActionDeclaration declaration) => AddActions(new[] { declaration }) == 1;

    /// <summary>Resolve the complete declaration graph, independent of Def enumeration order.</summary>
    public int AddActions(IEnumerable<ActionDeclaration> declarations)
    {
        RequireBuilding();
        var groups = declarations.GroupBy(x => x.Key, StringComparer.Ordinal).ToArray();
        var pending = new Dictionary<string, ActionDeclaration>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (!AuthorXml.ActionId(group.Key) || group.Key.StartsWith("us.core/", StringComparison.Ordinal)
                || group.Count() != 1 || actions.ContainsKey(group.Key))
            {
                AddIssue("Action:" + group.Key + ":Duplicate/invalid identity", KnownAction(group.Key) ?? "Action", "InvalidActionIdentity", claim: AuthoringIssue.Inputs(group.Key));
                continue;
            }
            pending.Add(group.Key, group.Single());
        }
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var failed = new HashSet<string>(StringComparer.Ordinal);
        bool Resolve(string key)
        {
            if (actions.ContainsKey(key)) return true;
            if (failed.Contains(key) || !pending.TryGetValue(key, out var declaration)) return false;
            if (!visiting.Add(key))
            {
                AddIssue("Action:" + key + ":Inheritance cycle", "Action", "InheritanceCycle", claim: AuthoringIssue.Inputs(key));
                failed.Add(key);
                return false;
            }
            try
            {
                if (declaration.FormatVersion != 1) throw new ArgumentException("Unsupported formatVersion");
                ActionPlan? parent = null;
                if (declaration.BaseAction != "")
                {
                    if (!Resolve(declaration.BaseAction)) throw new ArgumentException("Unavailable parent " + declaration.BaseAction);
                    parent = actions[declaration.BaseAction];
                }
                // Only the child's expression can route an event or require a subject fact.
                foreach (string fact in declaration.Condition.OrderedRequiredFacts)
                    if (!facts.ContainsKey(fact)) throw new ArgumentException("Missing required fact " + fact);
                actions.Add(key, new ActionPlan(declaration, parent));
                return true;
            }
            catch (Exception error)
            {
                failed.Add(key);
                AddIssue("Action:" + key + ":" + error.Message, "Action", "ActionRejected", claim: AuthoringIssue.Inputs(key));
                return false;
            }
            finally { visiting.Remove(key); }
        }
        int before = actions.Count;
        foreach (string key in pending.Keys.OrderBy(x => x, StringComparer.Ordinal)) Resolve(key);
        return actions.Count - before;
    }

    public FactSnapshot Capture(string subject, IDictionary<string, Truth> builtIns)
        => Capture(subject, builtIns, null);

    public FactSnapshot Capture(string subject, IDictionary<string, Truth> builtIns, IEnumerable<FactDiagnostic>? builtInDiagnostics)
        => Capture(subject, builtIns, builtInDiagnostics, null);
    public FactSnapshot Capture(string subject, IDictionary<string, Truth> builtIns, IEnumerable<FactDiagnostic>? builtInDiagnostics, IngestionResultFact? ingestion)
        => CaptureOwned(subject, new Dictionary<string, Truth>(builtIns, StringComparer.Ordinal),
            new List<FactDiagnostic>(builtInDiagnostics ?? Array.Empty<FactDiagnostic>()), ingestion);

    // The native adapter hands off a fresh private sample. Public callers still get
    // an independent snapshot before the first provider can call back.
    internal FactSnapshot CaptureOwned(string subject, Dictionary<string, Truth> snapshot,
        List<FactDiagnostic> diagnostics, IngestionResultFact? ingestion)
    {
        foreach (var entry in facts)
        {
            string key = entry.Key;
            var registered = entry.Value;
            if (registered.Provider == "us.notification")
            {
                if (!snapshot.ContainsKey(key)) snapshot[key] = Truth.False;
                continue;
            }
            if (registered.Provider == "us.core")
            {
                continue;
            }

            try
            {
                Truth value = registered.Source.Capture(subject);
                snapshot[key] = value;
                if (value == Truth.Unknown)
                {
                    diagnostics.Add(new FactDiagnostic(key, registered.Provider, "ReportedUnknown"));
                }
            }
            catch (Exception error)
            {
                snapshot[key] = Truth.Unknown;
                diagnostics.Add(new FactDiagnostic(key, registered.Provider, error.GetType().Name + ":" + error.Message));
            }
        }

        return new FactSnapshot(ingestion, snapshot, diagnostics);
    }

    private sealed class RegisteredFact
    {
        public readonly IUsFactSource Source;
        public readonly string Provider;
        public RegisteredFact(IUsFactSource source, string provider)
        {
            Source = source;
            Provider = provider;
        }
    }

    private sealed class RegisteredResponse : IUsResponseRule
    {
        public string Key { get; }
        public ResponseStage Stage { get; }
        private readonly IUsResponseRule source;
        internal RegisteredResponse(string key, ResponseStage stage, IUsResponseRule source)
        {
            Key = key;
            Stage = stage;
            this.source = source;
        }
        public ResponseContribution Evaluate(ResponseContext context) => source.Evaluate(context);
    }

    private sealed class BuiltInFact : IUsFactSource
    {
        public string Key { get; }

        public BuiltInFact(string key)
        {
            Key = key;
        }

        public Truth Capture(string subject) => Truth.Unknown;
    }
}
#endif
