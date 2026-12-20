using System;
using System.Collections.Generic;
using System.Linq;

namespace UniversalSqueaker.Responses;

#if !US_DISCOVERY_CONTRACT
internal static class TickDeadline
{
    internal static long Add(long tick, long nonnegativeInterval)
    {
        return tick > long.MaxValue - nonnegativeInterval ? long.MaxValue : tick + nonnegativeInterval;
    }
}

public enum SubjectFamily
{
    PawnRace,
    NonPawn,
    Thing,
    WorldObject
}

#endif
public enum Truth
{
    False,
    True,
    Unknown
}

#if !US_DISCOVERY_CONTRACT
public enum PlaybackResult
{
    Dispatched,
    AlreadyActive,
    Rejected,
    Indeterminate
}

public enum RandomPurpose
{
    Talking,
    Eligibility,
    Sound,
    StateWait,
    ModulationJitter
}

public interface IResponseRandom
{
    double Next(RandomPurpose purpose);
}

public interface IResponseOutput
{
    PlaybackReceipt Dispatch(PlaybackRequest request);
}

public readonly struct PlaybackReceipt
{
    public readonly PlaybackResult Result;
    public readonly string Reason;
    public PlaybackReceipt(PlaybackResult result, string reason = "")
    {
        Result = result;
        Reason = reason;
    }
}

/// <summary>A captured failure identity; logging never samples a provider again.</summary>
public readonly struct FactDiagnostic
{
    internal const string AssignedPacks = "AssignedPacks";
    public readonly string Key;
    public readonly string Provider;
    public readonly string Reason;
    public FactDiagnostic(string key, string provider, string reason)
    {
        Key = key;
        Provider = provider;
        Reason = reason;
    }
}

public sealed class FactSnapshot
{
    internal static readonly FactSnapshot Empty = new(Array.Empty<KeyValuePair<string, Truth>>());
    public readonly IngestionResultFact? Ingestion;
    private readonly Dictionary<string, Truth> facts;
    private readonly FactDiagnostic? singleDiagnostic;
    private readonly Dictionary<string, FactDiagnostic>? diagnostics;
    public FactSnapshot(IEnumerable<KeyValuePair<string, Truth>> values, IEnumerable<FactDiagnostic>? diagnostics = null, IngestionResultFact? ingestion = null)
    {
        Ingestion = ingestion;
        facts = values.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        if (diagnostics != null) this.diagnostics = Index(diagnostics);
    }

    // Capture owns both collections. A lone diagnostic (often WorkState) needs no grouping.
    internal FactSnapshot(IngestionResultFact? ingestion, Dictionary<string, Truth> ownedFacts, List<FactDiagnostic> diagnostics)
    {
        Ingestion = ingestion;
        facts = ownedFacts;
        if (diagnostics.Count == 1 && diagnostics[0].Key != null) singleDiagnostic = diagnostics[0];
        else if (diagnostics.Count != 0) this.diagnostics = Index(diagnostics);
    }

    // Multiple missing seams can explain the same fact, even when some seams remain available.
    private static Dictionary<string, FactDiagnostic> Index(IEnumerable<FactDiagnostic> diagnostics)
        => diagnostics
            .GroupBy(x => x.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count() == 1
                ? group.First()
                : new FactDiagnostic(group.Key,
                    string.Join("; ", group.Select(x => x.Provider).Distinct(StringComparer.Ordinal)),
                    string.Join("; ", group.Select(x => x.Reason))), StringComparer.Ordinal);

    public Truth Read(string key) => facts.TryGetValue(key, out var value) ? value : Truth.Unknown;
    public FactDiagnostic ExplainUnknown(string key)
    {
        if (singleDiagnostic is { } single && single.Key == key) return single;
        if (diagnostics != null && diagnostics.TryGetValue(key, out var diagnostic))
        {
            return diagnostic;
        }

        return new FactDiagnostic(key, "", facts.ContainsKey(key) ? "ReportedUnknown" : "MissingFact");
    }
}

#endif
public sealed class Condition
{
    public readonly string Operation;
    public readonly string Fact;
    public IReadOnlyList<Condition> Children { get; }
    private readonly HashSet<string> requiredFacts = new(StringComparer.Ordinal);
    internal IReadOnlyList<string> OrderedRequiredFacts { get; }
    public Condition(string operation, string fact = "", params Condition[] children)
    {
        Operation = operation;
        Fact = fact;
        if (operation != "ref" && operation != "all" && operation != "any" && operation != "not")
            throw new ArgumentException("Unknown condition operation");
        if (children == null || children.Any(x => x == null)
            || operation == "not" && children.Length != 1
            || operation == "ref" && (string.IsNullOrWhiteSpace(fact) || children.Length != 0))
            throw new ArgumentException("Invalid condition shape");
        Children = Array.AsReadOnly((Condition[])children.Clone());
        // Keep first occurrence order for diagnostics while using exact membership for routing.
        IEnumerable<string> keys = operation == "ref" ? new[] { fact } : Children.SelectMany(x => x.OrderedRequiredFacts);
        OrderedRequiredFacts = Array.AsReadOnly(keys.Where(requiredFacts.Add).ToArray());
    }

    internal bool RequiresFact(string key) => requiredFacts.Contains(key);

#if !US_DISCOVERY_CONTRACT
    public Truth Evaluate(FactSnapshot facts)
    {
        if (Operation == "ref")
        {
            return facts.Read(Fact);
        }

        if (Operation == "not")
        {
            return Negate(Children[0].Evaluate(facts));
        }

        bool unknown = false;
        for (int i = 0; i < Children.Count; i++)
        {
            var result = Children[i].Evaluate(facts);
            if (Operation == "all" && result == Truth.False)
            {
                return Truth.False;
            }

            if (Operation == "any" && result == Truth.True)
            {
                return Truth.True;
            }

            unknown |= result == Truth.Unknown;
        }

        if (unknown)
        {
            return Truth.Unknown;
        }

        return Operation == "all" ? Truth.True : Truth.False;
    }

#endif
    public IEnumerable<string> RequiredFacts()
    {
        if (Operation == "ref")
        {
            yield return Fact;
            yield break;
        }
        foreach (var child in Children)
        {
            foreach (string key in child.RequiredFacts())
            {
                yield return key;
            }
        }
    }
#if !US_DISCOVERY_CONTRACT
    private static Truth Negate(Truth value)
    {
        if (value == Truth.Unknown)
        {
            return Truth.Unknown;
        }

        return value == Truth.True ? Truth.False : Truth.True;
    }
#endif
}

#if !US_DISCOVERY_CONTRACT
/// <summary>Immutable action input: declared defaults in the catalog, or an opportunity's folded values.
/// It is not mutable subject state, a playback request or confirmation that the condition succeeded.</summary>
public sealed class ActionPlan
{
    public readonly string Key;
    public readonly int Priority;
    public readonly string BaseAction;
    public readonly Condition Condition;
    public IReadOnlyList<string> RequiredFacts => Condition.OrderedRequiredFacts;
    internal bool RequiresFact(string key) => Condition.RequiresFact(key);
    public readonly long Interval;
    public readonly double InteractionIntervalSeconds;
    public readonly bool CheckShared;
    public readonly bool WriteShared;
    public readonly double Chance;
    public readonly bool SkipTalking;
    public readonly bool RequiresVocal;
    public readonly double Volume;
    public readonly double Pitch;
    public readonly bool Sustained;
    public readonly string? SubjectRole;
    public readonly BehaviorScope Scope;
    // Only a built-in root can supply a policy-dependent default. An explicit value
    // in the corresponding unit (including zero) ends that lookup for its descendants.
    internal readonly string? InheritedClock;
    internal readonly bool InheritTicks, InheritSeconds;
    // A compatible edge can pass a player's interval even when the child declares
    // its own default. Keep omission distinct from an explicit equal value.
    private readonly bool defaultTicksFromParent, defaultSecondsFromParent, talkingFromParent;
    internal bool InheritsDefault(string field) => field switch
    {
        "simulationIntervalTicks" => defaultTicksFromParent,
        "interactionIntervalSeconds" => defaultSecondsFromParent,
        "talkingEnabled" => talkingFromParent,
        _ => false
    };
    private readonly bool acceptsTicks, acceptsSeconds;
    // Built-ins enter the catalog directly, without an author declaration.
    internal bool AcceptsTicks => Kernel.BuiltInActionKeys.Contains(Key) ? !UsResponsePolicy.IsOfficialInteraction(Key) : acceptsTicks;
    internal bool AcceptsSeconds => Kernel.BuiltInActionKeys.Contains(Key) ? UsResponsePolicy.IsOfficialInteraction(Key) : acceptsSeconds;

    internal ActionPlan(Authoring.ActionDeclaration declaration, ActionPlan? parent)
        : this(declaration.Key, declaration.Priority, declaration.Condition,
            declaration.Interval ?? parent?.Interval ?? 0, declaration.CheckShared, declaration.WriteShared,
            declaration.Chance ?? parent?.Chance ?? 1, declaration.BaseAction,
            !declaration.TalkingEnabled ?? parent?.SkipTalking ?? true, sustained: declaration.Sustained,
            requiresVocal: declaration.RequiresVocal,
            interactionIntervalSeconds: declaration.InteractionIntervalSeconds ?? parent?.InteractionIntervalSeconds ?? 0)
    {
        (acceptsTicks, acceptsSeconds) = AcceptedClocks(Condition);
        if (parent == null) return;
        InheritSeconds = acceptsSeconds && parent.AcceptsSeconds;
        InheritTicks = acceptsTicks && parent.AcceptsTicks;
        defaultTicksFromParent = InheritTicks && !declaration.Interval.HasValue;
        defaultSecondsFromParent = InheritSeconds && !declaration.InteractionIntervalSeconds.HasValue;
        talkingFromParent = !declaration.TalkingEnabled.HasValue;
        if (!InheritTicks && !declaration.Interval.HasValue) Interval = 0;
        if (!InheritSeconds && !declaration.InteractionIntervalSeconds.HasValue) InteractionIntervalSeconds = 0;
        string clock = parent.InheritedClock ?? parent.Key;
        if (Kernel.BuiltInActionKeys.Contains(clock)
            && (UsResponsePolicy.IsOfficialInteraction(clock) ? defaultSecondsFromParent : defaultTicksFromParent))
            InheritedClock = clock;
    }

    // Classify once at registration using the same three-valued expression as playback.
    // A simulation has no accepted interaction. Each interaction has exactly one event.
    // Leave all other facts unknown and exclude a clock only when its use is impossible.
    private static (bool Ticks, bool Seconds) AcceptedClocks(Condition condition)
    {
        var interactions = condition.OrderedRequiredFacts.Where(InteractionOpportunity.IsOfficialInteractionFact).ToArray();
        if (interactions.Length == 0) return (true, false);
        bool Possible(string? accepted) => condition.Evaluate(new FactSnapshot(interactions.Select(fact =>
            new KeyValuePair<string, Truth>(fact, fact == accepted ? Truth.True : Truth.False)))) != Truth.False;
        return (Possible(null), interactions.Any(Possible));
    }

    // Runtime-only fold. A source rejection still allows the next candidate to compete;
    // a selected but blocked action consumes this opportunity.
    internal readonly string? BlockReason, SourceRejection;
    internal readonly BehaviorValues? ResponseValues;
    internal ActionPlan(ActionPlan action, BehaviorValues behavior, UsResponsePolicy policy, bool stateOpportunity,
        string? blockReason, string? sourceRejection)
        : this(action.Key, action.Priority, BehaviorContract.EffectiveCondition(action, behavior),
            behavior.SimulationIntervalTicks ?? action.Interval, policy.ChecksShared(action), action.WriteShared,
            stateOpportunity ? action.Chance : action.Chance * policy.EventProbability, action.BaseAction,
            behavior.TalkingEnabled != true, behavior.Volume ?? 1, behavior.Pitch ?? 1, action.Sustained,
            action.RequiresVocal, action.SubjectRole, action.Scope, blockReason == null ? behavior.InteractionIntervalSeconds ?? 0 : 0)
    {
        BlockReason = blockReason;
        SourceRejection = sourceRejection;
        ResponseValues = behavior;
    }
    public ActionPlan(string key, int priority, Condition condition, long interval, bool checkShared = true, bool writeShared = true, double chance = 1, string? baseAction = null,
        bool skipTalking = true, double volume = 1, double pitch = 1, bool sustained = false, bool requiresVocal = false, string? subjectRole = null,
        BehaviorScope scope = BehaviorScope.AnyOccurrence, double interactionIntervalSeconds = 0)
    {
        if (interval < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }
        if (double.IsNaN(interactionIntervalSeconds) || double.IsInfinity(interactionIntervalSeconds) || interactionIntervalSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(interactionIntervalSeconds));

        if (double.IsNaN(chance) || chance < 0 || chance > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(chance));
        }
        if (double.IsNaN(volume) || double.IsInfinity(volume) || volume < 0 || volume > float.MaxValue
            || double.IsNaN(pitch) || double.IsInfinity(pitch) || pitch <= 0 || pitch > float.MaxValue)
            throw new ArgumentException("Invalid local parameters");

        Key = key;
        BaseAction = baseAction ?? key;
        Priority = priority;
        Condition = condition;
        Interval = interval;
        InteractionIntervalSeconds = interactionIntervalSeconds;
        CheckShared = checkShared;
        WriteShared = writeShared;
        Chance = chance;
        SkipTalking = skipTalking;
        RequiresVocal = requiresVocal;
        Volume = volume;
        Pitch = pitch;
        Sustained = sustained;
        SubjectRole = subjectRole;
        Scope = scope;
    }
}

public sealed class StatePolicy
{
    public readonly long SharedInterval;
    public readonly long Wait;
    public const long Retry = 60;
    public readonly StatePhasePolicy? Phase;
    public StatePolicy(long sharedInterval, long wait)
    {
        if (sharedInterval < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sharedInterval));
        }

        if (wait < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(wait));
        }

        SharedInterval = sharedInterval;
        Wait = wait;
    }
    public StatePolicy(long sharedInterval, long wait, StatePhasePolicy phase) : this(sharedInterval, wait)
        => Phase = phase ?? throw new ArgumentNullException(nameof(phase));
}

public sealed class DecisionState
{
    private readonly Dictionary<string, long> deadlines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> interactionDeadlines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> consumedOperations = new(StringComparer.Ordinal);
    public string LastGate { get; internal set; } = "";
    public long SharedDeadline { get; internal set; }
    public long NextStateTick { get; internal set; }
    public long AttemptTick { get; internal set; } = long.MinValue;
    public long? ConfirmedTick { get; internal set; }
    public string ConfirmedAction { get; internal set; } = "";
    public StatePhaseInput? PhaseInput { get; private set; }
    private long raisedPhaseWindow = 1;
    private uint scheduledPhasePattern;
    private bool scheduledWithPhase;
    internal StateScheduleObservation? Schedule { get; private set; }
    internal long ScheduleRevision { get; private set; }
    public bool PhaseActive(StatePolicy policy) => PhaseInput.HasValue && policy.Phase != null;
    // Binding affects future schedules only; it never rewrites a reserved wait or protection.
    public void BindPhaseInput(StatePhaseInput input) => PhaseInput = input;
    internal long Align(long lowerBound, StatePolicy policy, StateScheduleKind kind, long effectiveWait = 0, double targetSpeedFactor = 1)
    {
        if (kind == StateScheduleKind.SharedRaise)
        {
            long next = StatePhasePolicy.Align(lowerBound, scheduledPhasePattern, raisedPhaseWindow);
            Schedule = new StateScheduleObservation(kind, lowerBound, next, Schedule?.EffectiveWait,
                raisedPhaseWindow, raisedPhaseWindow, scheduledWithPhase ? scheduledPhasePattern : (uint?)null);
            ScheduleRevision++;
            return next;
        }
        if (!PhaseInput.HasValue || policy.Phase == null)
        {
            raisedPhaseWindow = 1;
            scheduledWithPhase = false;
            Schedule = new StateScheduleObservation(kind, lowerBound, lowerBound,
                kind == StateScheduleKind.Success ? effectiveWait : (long?)null, 1, 1, null);
            ScheduleRevision++;
            return lowerBound;
        }
        long window = policy.Phase.Window(kind, effectiveWait, targetSpeedFactor);
        scheduledPhasePattern = PhaseInput.Value.Pattern;
        raisedPhaseWindow = policy.Phase.RaisedWindow(kind, window, targetSpeedFactor);
        scheduledWithPhase = true;
        long aligned = StatePhasePolicy.Align(lowerBound, scheduledPhasePattern, window);
        Schedule = new StateScheduleObservation(kind, lowerBound, aligned,
            kind == StateScheduleKind.Success ? effectiveWait : (long?)null, window, raisedPhaseWindow, scheduledPhasePattern);
        ScheduleRevision++;
        return aligned;
    }

    public long ActionDeadline(string key) => deadlines.TryGetValue(key, out var value) ? value : long.MinValue;
    public double InteractionDeadline(string key) => interactionDeadlines.TryGetValue(key, out var value) ? value : double.NegativeInfinity;
    internal bool Consume(InteractionOpportunity opportunity)
    {
        if (consumedOperations.TryGetValue(opportunity.EventFact, out long previous) && opportunity.OperationId <= previous) return false;
        consumedOperations[opportunity.EventFact] = opportunity.OperationId;
        return true;
    }
    internal void Protect(ActionPlan action, DecisionInput input, StatePolicy policy)
    {
        long now = input.Tick;
        if (input.Interaction is InteractionOpportunity opportunity)
        {
            double seconds = input.InteractionIntervals.TryGetValue(action.Key, out double configured) ? configured : action.InteractionIntervalSeconds;
            interactionDeadlines[action.Key] = opportunity.MonotonicSeconds > double.MaxValue - seconds ? double.MaxValue : opportunity.MonotonicSeconds + seconds;
        }
        else deadlines[action.Key] = TickDeadline.Add(now, action.Interval);
        if (action.WriteShared)
        {
            SharedDeadline = Math.Max(SharedDeadline, TickDeadline.Add(now, policy.SharedInterval));
        }
    }

    public DecisionState(long firstOpportunity)
    {
        NextStateTick = firstOpportunity;
    }
}

public sealed class AudioCandidate
{
    public readonly string EntryKey;
    public readonly string PackKey;
    public readonly double PackWeight;
    public readonly string AudioId;
    public readonly IReadOnlyList<string> SoundIds;
    public readonly Kernel.AgeBucket? Age;
    public readonly bool Egg, IsFallback;
    // Set only on the detached dispatch copy. Composed volume also includes the
    // variant and modulation, so it cannot identify a muted action on its own.
    internal readonly bool? ActionMuted;
    public Kernel.AudioId? Resource => Kernel.AudioId.FromSoundKey(AudioId);
    public readonly string Action;
    public readonly string Domain;
    public readonly SubjectFamily Family;
    public readonly string TargetNamespace;
    public readonly string ChildDomain;
    public readonly Kernel.AudioDomain SourceDomain;
    public readonly Kernel.ChainTier? SourceTier;
    public readonly double Weight;
    public readonly double Volume;
    public readonly double Pitch;
    public readonly IReadOnlyDictionary<string, bool> Participation;
    internal AudioCandidate(AudioCandidate selected, double volume, double pitch, bool actionMuted)
        : this(selected.EntryKey, selected.AudioId, selected.Action, selected.Domain, selected.Weight,
            volume, selected.Family, selected.TargetNamespace, pitch: pitch,
            participation: selected.Participation, packKey: selected.PackKey, packWeight: selected.PackWeight,
            childDomain: selected.ChildDomain, sourceDomain: selected.SourceDomain, sourceTier: selected.SourceTier)
        => ActionMuted = actionMuted;

    public AudioCandidate(string entryKey, string audioId, string action, string domain, double weight, double volume = 1, SubjectFamily family = SubjectFamily.PawnRace, string targetNamespace = "", double pitch = 1,
        IReadOnlyDictionary<string, bool>? participation = null, string packKey = "", double packWeight = 1, string childDomain = "",
        Kernel.AudioDomain? sourceDomain = null, Kernel.ChainTier? sourceTier = null, IReadOnlyList<string>? sounds = null,
        Kernel.AgeBucket? age = null, bool egg = false, bool fallback = false)
    {
        if (audioId == null || double.IsNaN(weight) || double.IsInfinity(weight) || weight <= 0 || weight > float.MaxValue
            || double.IsNaN(volume) || double.IsInfinity(volume) || volume < 0 || volume > float.MaxValue
            || double.IsNaN(packWeight) || double.IsInfinity(packWeight) || packWeight <= 0 || packWeight > float.MaxValue)
        {
            throw new ArgumentException("Invalid audio candidate");
        }

        EntryKey = entryKey;
        PackKey = packKey;
        PackWeight = packWeight;
        AudioId = audioId;
        SoundIds = Array.AsReadOnly((sounds ?? (audioId == "" ? Array.Empty<string>() : new[] { audioId })).ToArray());
        Age = age; Egg = egg; IsFallback = fallback;
        Action = action;
        Domain = domain;
        Weight = weight;
        Volume = volume;
        Pitch = pitch;
        Participation = new System.Collections.ObjectModel.ReadOnlyDictionary<string, bool>(participation == null
            ? new Dictionary<string, bool>() : participation.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal));
        Family = family;
        TargetNamespace = targetNamespace;
        ChildDomain = childDomain;
        SourceDomain = sourceDomain ?? (family switch
        {
            SubjectFamily.NonPawn => Kernel.AudioDomain.NonPawn(targetNamespace, domain),
            SubjectFamily.Thing or SubjectFamily.WorldObject => Kernel.AudioDomain.NativeObject(family.ToString(), domain),
            _ => Kernel.AudioDomain.LegacyRaceForm(domain, childDomain == "" ? null : childDomain)
        });
        SourceTier = sourceTier;
    }
}

public sealed class PlaybackRequest
{
    public readonly string Subject;
    public readonly string Domain;
    public readonly SubjectFamily Family;
    public readonly string TargetNamespace;
    public readonly string Action;
    public readonly string SubjectRole;
    public readonly string ChildDomain;
    public readonly AudioCandidate Audio;
    public readonly long Tick;
    public readonly double Pitch;
    public readonly bool Sustained;
    public readonly int Priority;
    public readonly Condition? Condition;
    public readonly IngestionResultFact? Ingestion;
    public PlaybackRequest(string subject, string domain, string action, AudioCandidate audio, long tick, double pitch = 1,
        bool sustained = false, int priority = 0, Condition? condition = null, string subjectRole = "Subject", string childDomain = "", IngestionResultFact? ingestion = null)
    {
        Subject = subject;
        Ingestion = ingestion;
        SubjectRole = subjectRole;
        ChildDomain = childDomain;
        Domain = domain;
        Action = action;
        Audio = audio;
        Tick = tick;
        Pitch = pitch;

        Sustained = sustained;
        Priority = priority;
        Condition = condition;
        Family = audio.Family;
        TargetNamespace = audio.TargetNamespace;
    }
}

public sealed class DecisionInput
{
    public string Subject = "";
    public string Domain = "";
    public SubjectFamily Family;
    public string TargetNamespace = "";
    public string ChildDomain = "";
    public string SubjectRole = "Subject";
    public long Tick;
    public bool StateOpportunity;
    public InteractionOpportunity? Interaction;
    public string EventFact = "";
    public IReadOnlyDictionary<string, double> InteractionIntervals = new Dictionary<string, double>();
    public bool Eligible = true;
    public ISet<string> BlockedActions = new HashSet<string>(StringComparer.Ordinal);
    public IDictionary<string, string> BlockedActionReasons = new Dictionary<string, string>(StringComparer.Ordinal);
    public bool HasVocalOrgans = true;
    public double TalkingChance = 1;
    public FactSnapshot Facts = FactSnapshot.Empty;
    public ActionPlan[] Actions = Array.Empty<ActionPlan>();
    public Kernel.AudioCatalog AudioCatalog = Kernel.AudioCatalog.Empty;
    public Func<Kernel.AudioDomain, string, bool>? SelectedPacks;
    public Kernel.SelectionMode SourceMode = Kernel.SelectionMode.Fallback;
    public Kernel.SelectionContext? AudioContext;
    public Kernel.ISoundGate? SoundGate;
    public double Activity = 1;
    public double StateWaitFactor = 1;
    public double TargetSpeedFactor = 1;
    public ModulationPlan Modulation;
    public IReadOnlyDictionary<string, ModulationPlan> ActionModulation = new Dictionary<string, ModulationPlan>();
    public string ActiveSustainedKey = "";
    internal string? FailedEnd;

    public DecisionInput() => Modulation = new();

    private readonly BehaviorDomain? capturedDomain;
    internal readonly IReadOnlyDictionary<string, IUsResponseRule>? RegisteredResponses;

    internal DecisionInput(string subject, BehaviorDomain domain, FactSnapshot facts, Authoring.DefinitionCatalog catalog,
        IReadOnlyDictionary<string, double> numericFacts, ActionPlan[] plans)
    {
        capturedDomain = domain;
        Subject = subject;
        var identity = domain.Subject;
        Family = domain.Identity.ResponseFamily;
        TargetNamespace = domain.Namespace;
        Domain = identity.Target;
        ChildDomain = identity.SubTarget ?? "";
        Facts = facts;
        Actions = plans;
        if (plans.Length != 0) RegisteredResponses = catalog.CaptureResponses();
        // Enumerate external data before any reservation, random or output. Only the winner
        // needs a combined response context, and callbacks cannot change its sampled values.
        var context = new ResponseContext(subject, null, plans.Length == 0
            ? Array.Empty<KeyValuePair<string, double>>() : numericFacts, facts.Ingestion);
        Modulation = new ModulationPlan(context, Array.Empty<IUsResponseRule>(), new Dictionary<string, bool>());
    }

    internal IEnumerable<ActionPlan> Candidates() => capturedDomain != null ? Actions
        : Actions.OrderByDescending(x => x.Priority).ThenBy(x => x.Key, StringComparer.Ordinal)
            .Where(x => StateOpportunity || x.RequiresFact(EventFact));

    // Only a direct caller supplies loose identity axes. Invalid input and a valid identity
    // without a representable audio key have distinct outcomes and consume different gates.
    internal bool ValidDomain()
    {
        if (capturedDomain != null) return true;
        if (string.IsNullOrWhiteSpace(Domain)) return false;
        if (AudioContext.HasValue)
            return AudioContext.Value.Domain.MatchesResponse(Family, TargetNamespace, Domain, ChildDomain);
        if (Family is SubjectFamily.Thing or SubjectFamily.WorldObject) return TryAudioDomain(out _);
        return Family == SubjectFamily.PawnRace && TargetNamespace == ""
            || Family == SubjectFamily.NonPawn && !string.IsNullOrWhiteSpace(TargetNamespace) && ChildDomain == "";
    }

    internal bool TryAudioDomain(out Kernel.AudioDomain domain)
    {
        if (capturedDomain != null) { domain = capturedDomain.Identity; return true; }
        switch (Family)
        {
            case SubjectFamily.Thing:
            case SubjectFamily.WorldObject:
                domain = default;
                if (TargetNamespace != "" || ChildDomain != "") return false;
                try { domain = Kernel.AudioDomain.NativeObject(Family.ToString(), Domain); }
                catch (ArgumentException) { return false; }
                return true;
            case SubjectFamily.NonPawn: return Kernel.AudioDomains.TryFromObjectForm(TargetNamespace, Domain, out domain);
            case SubjectFamily.PawnRace: return Kernel.AudioDomains.TryFromRaceKeys(Domain, ChildDomain, out domain);
            default: domain = default; return false;
        }
    }
}

public readonly struct DecisionOutcome
{
    public readonly string Action;
    public readonly string Reason;
    public readonly PlaybackReceipt? Receipt;
    public readonly IReadOnlyList<FactDiagnostic> Diagnostics;
    public DecisionOutcome(string action, string reason, PlaybackReceipt? receipt = null, IReadOnlyList<FactDiagnostic>? diagnostics = null)
    {
        Action = action;
        Reason = reason;
        Receipt = receipt;
        Diagnostics = diagnostics ?? Array.Empty<FactDiagnostic>();
    }
}

/// <summary>The only owner of new OneShot opportunity, attempt and result settlement rules.</summary>
public sealed class ResponseDecision
{
    public DecisionOutcome Run(DecisionState state, StatePolicy policy, DecisionInput input, IResponseRandom random, IResponseOutput backend)
    {
        state.LastGate = "";
        if (input.StateOpportunity && input.Tick < state.NextStateTick)
        {
            return new DecisionOutcome("", "NotDue");
        }

        if (string.IsNullOrWhiteSpace(input.Subject)
            || string.IsNullOrWhiteSpace(input.SubjectRole)
            || !input.ValidDomain())
        {
            return Stop(state, policy, input, "", "InvalidIdentity");
        }

        bool interaction = input.Interaction.HasValue;
        if (input.StateOpportunity && input.EventFact != "")
            return Stop(state, policy, input, "", "StateOpportunityCannotCarryEventFact");
        if (!interaction && HasAcceptedInteractionFact(input.Facts))
            return Stop(state, policy, input, "", "AcceptedInteractionRequired:UpdateResponseOpportunity");
        string? opportunityRejection = OpportunityRejection(input.StateOpportunity, input.EventFact, input.Interaction);
        if (opportunityRejection != null)
            return Stop(state, policy, input, "", opportunityRejection);
        if (input.Interaction is InteractionOpportunity opportunity)
        {
            // Consume before conditions/random/backend: recursion and delayed older roots cannot replay.
            if (!state.Consume(opportunity)) return Stop(state, policy, input, "", "InteractionConsumedOrStale");
        }
        if (!input.Eligible)
        {
            return Stop(state, policy, input, "", "Ineligible");
        }
        if (!ValidRhythm(state, policy, input.Activity, input.StateWaitFactor, input.TargetSpeedFactor))
        {
            return Stop(state, policy, input, "", "InvalidSoftRhythm");
        }

        if (!interaction && state.AttemptTick == input.Tick)
        {
            return Stop(state, policy, input, "", "TickOccupied");
        }

        ActionPlan? action = ChooseAction(input, out string rejectedAction, out string selectionReason, out var diagnostics,
            out var selection, out var pass, out var supplyFailure);
        if (action == null)
        {
            return Stop(state, policy, input, "", selectionReason, diagnostics, rejectedAction);
        }
        if (input.FailedEnd != null)
        {
            if (!interaction) state.AttemptTick = input.Tick;
            var rejected = new PlaybackReceipt(PlaybackResult.Rejected, "NewStartNotEntered:" + input.FailedEnd);
            Settle(state, policy, input, action, rejected);
            return new DecisionOutcome(action.Key, rejected.Reason, rejected, diagnostics);
        }
        if (supplyFailure is PlaybackReceipt failure)
        {
            if (!interaction) state.AttemptTick = input.Tick;
            Settle(state, policy, input, action, failure);
            return new DecisionOutcome(action.Key, "UnhandledDispatchFault", failure, diagnostics);
        }
        if (action.BlockReason != null || input.BlockedActions.Contains(action.Key))
        {
            if (!interaction) state.AttemptTick = input.Tick;
            string reason = action.BlockReason ?? (input.BlockedActionReasons.TryGetValue(action.Key, out var detail) ? detail : "ActionOrScopeRejected");
            return Stop(state, policy, input, action.Key, reason, diagnostics);
        }
        if (action.RequiresVocal && !input.HasVocalOrgans)
        {
            if (!interaction) state.AttemptTick = input.Tick;
            return Stop(state, policy, input, action.Key, "NoVocalOrgans", diagnostics);
        }
        if (action.Sustained && action.Key == input.ActiveSustainedKey)
        {
            var existing = new PlaybackReceipt(PlaybackResult.AlreadyActive, "SameOwnedSustainer");
            Settle(state, policy, input, action, existing);
            return new DecisionOutcome(action.Key, existing.Reason, existing, diagnostics);
        }

        // Only a new attempt reserves this tick; maintenance still requires current authorization.
        if (!interaction) state.AttemptTick = input.Tick;

        if (!interaction && (input.Tick < state.ActionDeadline(action.Key) || action.CheckShared && input.Tick < state.SharedDeadline))
        {
            state.LastGate = input.Tick < state.ActionDeadline(action.Key) ? "OwnGameTickInterval" : "SharedGameTickInterval";
            return Stop(state, policy, input, action.Key, "HardDeadline", diagnostics);
        }
        if (interaction && input.InteractionIntervals.TryGetValue(action.Key, out double seconds)
            && (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0))
            return Stop(state, policy, input, action.Key, "InteractionClockRequiredOrInvalidInterval", diagnostics);
        if (input.Interaction is InteractionOpportunity clock && clock.MonotonicSeconds < state.InteractionDeadline(action.Key))
            return Stop(state, policy, input, action.Key, "InteractionDeadline", diagnostics);

        bool enteredBackend = false;
        try
        {
            if (!action.SkipTalking && !Pass(input.TalkingChance, RandomPurpose.Talking, random))
            {
                return Stop(state, policy, input, action.Key, "TalkingRejected", diagnostics);
            }

            double chance = input.StateOpportunity ? action.Chance : Math.Min(1, action.Chance * input.Activity);
            if (!Pass(chance, RandomPurpose.Eligibility, random))
            {
                return Stop(state, policy, input, action.Key, "ChanceRejected", diagnostics);
            }

            var audio = input.AudioCatalog.Select(selection, input.SourceMode, pass, input.SoundGate ?? BoundAudioGate.Instance,
                new SelectionRandom(random), input.SelectedPacks);
            if (audio == null)
            {
                return Stop(state, policy, input, action.Key, "NoBoundAudio", diagnostics);
            }

            var modulation = action.ResponseValues != null
                ? ResponseModulation.Resolve(input.Subject, action.ResponseValues, input.Modulation.Context.Values, input.Modulation.Rules, input.Facts.Ingestion)
                : input.ActionModulation.TryGetValue(action.Key, out var configured) ? configured : input.Modulation;
            var local = ResponseModulation.ComposeCore(audio.Pitch * action.Pitch, audio.Volume * action.Volume, modulation,
                audio.Participation, random, input.RegisteredResponses);
            if (!local.Valid)
                return Stop(state, policy, input, action.Key, local.Reason, diagnostics);
            audio = new AudioCandidate(audio, local.Volume, local.Pitch, action.Volume == 0);
            enteredBackend = true;
            var receipt = backend.Dispatch(new PlaybackRequest(input.Subject, input.Domain, action.Key, audio, input.Tick, local.Pitch,
                action.Sustained, action.Priority, action.Condition, action.SubjectRole ?? input.SubjectRole, input.ChildDomain, input.Facts.Ingestion));
            Settle(state, policy, input, action, receipt);
            return new DecisionOutcome(action.Key, receipt.Reason, receipt, diagnostics);
        }
        catch (Exception error)
        {
            // Backends must translate side-effect uncertainty; an escaping backend fault is conservative.
            var receipt = new PlaybackReceipt(enteredBackend ? PlaybackResult.Indeterminate : PlaybackResult.Rejected, error.GetType().Name);
            Settle(state, policy, input, action, receipt);
            return new DecisionOutcome(action.Key, "UnhandledDispatchFault", receipt, diagnostics);
        }
    }

    internal static bool HasAcceptedInteractionFact(FactSnapshot facts) => facts.Read("us.core/SelectEvent") == Truth.True
        || facts.Read("us.core/DraftEvent") == Truth.True || facts.Read("us.core/UndraftEvent") == Truth.True;

    internal static string? OpportunityRejection(bool stateOpportunity, string eventFact, InteractionOpportunity? interaction)
    {
        if (!stateOpportunity && string.IsNullOrWhiteSpace(eventFact)) return "EventFactRequired:UpdateResponseOpportunity";
        if (!interaction.HasValue && InteractionOpportunity.IsOfficialInteractionFact(eventFact))
            return "AcceptedInteractionRequired:UpdateResponseOpportunity";
        if (interaction is InteractionOpportunity opportunity
            && (stateOpportunity || eventFact != opportunity.EventFact || string.IsNullOrWhiteSpace(opportunity.EventFact)
                || opportunity.OperationId <= 0 || double.IsNaN(opportunity.MonotonicSeconds)
                || double.IsInfinity(opportunity.MonotonicSeconds) || opportunity.MonotonicSeconds < 0))
            return "InvalidInteractionOpportunity";
        return null;
    }

    internal static bool ValidRhythm(DecisionState state, StatePolicy policy, double activity, double waitFactor, double targetSpeedFactor)
        => !double.IsNaN(activity) && !double.IsInfinity(activity) && activity > 0
            && !double.IsNaN(waitFactor) && !double.IsInfinity(waitFactor) && waitFactor > 0
            && (!state.PhaseActive(policy) || !double.IsNaN(targetSpeedFactor) && !double.IsInfinity(targetSpeedFactor));

    private static ActionPlan? ChooseAction(DecisionInput input, out string rejectedAction, out string reason,
        out IReadOnlyList<FactDiagnostic> diagnostics, out Kernel.SelectionContext selection,
        out Kernel.AudioPass pass, out PlaybackReceipt? supplyFailure)
    {
        selection = default;
        pass = input.AudioCatalog.FirstPass(input.SourceMode);
        supplyFailure = null;
        rejectedAction = "";
        string? sourceRejection = null;
        bool hasDomain = input.TryAudioDomain(out var domain);
        var captured = input.AudioContext;
        reason = "NoTrueAction";
        var failures = new List<FactDiagnostic>();
        diagnostics = failures.AsReadOnly();
        List<(ActionPlan Action, Kernel.AudioSupply Supply)>? deferred = null;

        Kernel.AudioSupply Supply(ActionPlan plan, Kernel.AudioPass currentPass,
            out Kernel.SelectionContext context, out PlaybackReceipt? fault)
        {
            context = new Kernel.SelectionContext(domain, plan.Key, captured?.Age ?? Kernel.AgeBucket.Adult,
                captured?.Production ?? true, captured?.AllowEggs ?? false, plan.Sustained);
            fault = null;
            try
            {
                return hasDomain ? input.AudioCatalog.Supply(context, input.SourceMode, currentPass, input.SoundGate, input.SelectedPacks)
                    : Kernel.AudioSupply.None;
            }
            catch (Exception error)
            {
                // A broken gate is a failed attempt, never permission to try another sound.
                fault = new PlaybackReceipt(PlaybackResult.Rejected, error.GetType().Name);
                return Kernel.AudioSupply.Unavailable;
            }
        }

        void Missing(ActionPlan plan, Kernel.AudioSupply supply, string source)
        {
            if (supply == Kernel.AudioSupply.Unavailable)
                failures.Add(new FactDiagnostic(plan.Key, "AudioSupply", "Unavailable"));
            failures.Add(new FactDiagnostic(plan.Key, source, "NoBoundAudio"));
        }

        foreach (var action in input.Candidates())
        {
            Truth result;
            try
            {
                result = action.Condition.Evaluate(input.Facts);
            }
            catch (Exception error)
            {
                result = Truth.Unknown;
                reason = "ContractFault";
                failures.Add(new FactDiagnostic(action.Key, "Condition", error.GetType().Name + ":" + error.Message));
            }

            if (result == Truth.True)
            {
                if (action.SourceRejection is { } rejected)
                    failures.Add(new FactDiagnostic(action.Key, "CandidateSource", rejected));
                else
                {
                    var supply = Supply(action, pass, out selection, out supplyFailure);
                    if (supplyFailure.HasValue || supply == Kernel.AudioSupply.Playable)
                    {
                        if (deferred != null)
                            foreach (var earlier in deferred)
                                Missing(earlier.Action, earlier.Supply, FactDiagnostic.AssignedPacks);
                        return action;
                    }
                    if (pass == Kernel.AudioPass.PacksOnly && hasDomain)
                        (deferred ??= new()).Add((action, supply));
                    else
                        Missing(action, supply, "CandidateSource");
                }
                if (sourceRejection == null)
                {
                    rejectedAction = action.Key;
                    sourceRejection = action.SourceRejection ?? "NoBoundAudio";
                }
            }

            if (result == Truth.Unknown)
            {
                var required = action.RequiredFacts;
                for (int i = 0; i < required.Count; i++)
                {
                    string key = required[i];
                    if (input.Facts.Read(key) == Truth.Unknown && !AlreadyReported(key))
                    {
                        failures.Add(input.Facts.ExplainUnknown(key));
                    }
                }

                if (reason != "ContractFault")
                {
                    reason = "UnknownFacts";
                }
            }
        }

        // Reuse the original order and eligibility. A pack winner never asks the final table
        // for a sound, even if its later cooldown, random draw or output fails.
        if (deferred != null)
        {
            pass = Kernel.AudioPass.FinalOnly;
            foreach (var (action, packSupply) in deferred)
            {
                var supply = Supply(action, pass, out selection, out supplyFailure);
                if (supplyFailure.HasValue || supply == Kernel.AudioSupply.Playable) return action;
                Missing(action, supply == Kernel.AudioSupply.None ? packSupply : supply, "CandidateSource");
            }
        }
        reason = sourceRejection ?? reason;
        return null;

        bool AlreadyReported(string key)
        {
            foreach (var diagnostic in failures)
                if (diagnostic.Key == key) return true;
            return false;
        }
    }

    private sealed class BoundAudioGate : Kernel.ISoundGate
    {
        internal static readonly BoundAudioGate Instance = new();
        public bool Playable(string audioId, Kernel.SelectionContext context) => true;
    }

    private sealed class SelectionRandom : Kernel.IRollSource
    {
        private readonly IResponseRandom source;
        public SelectionRandom(IResponseRandom source)
        {
            this.source = source;
        }

        public double Next01() => Roll(source, RandomPurpose.Sound);
    }

    private static bool Pass(double chance, RandomPurpose purpose, IResponseRandom random)
    {
        if (double.IsNaN(chance) || chance < 0 || chance > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(chance));
        }

        return chance >= 1 || (chance > 0 && Roll(random, purpose) < chance);
    }

    private static double Roll(IResponseRandom random, RandomPurpose purpose)
    {
        double value = random.Next(purpose);
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || value >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        return value;
    }

    private static DecisionOutcome Stop(DecisionState state, StatePolicy policy, DecisionInput input, string action, string reason,
        IReadOnlyList<FactDiagnostic>? diagnostics = null, string? rejectedAction = null)
    {
        if (input.StateOpportunity)
        {
            // Before selection there is no shared exemption: retain the existing conservative floor.
            // After selection the folded plan owns exactly the same applicable H as settlement.
            var selected = action.Length == 0 ? null : input.Actions.FirstOrDefault(x => x.Key == action);
            long applicableShared = selected == null || selected.CheckShared ? state.SharedDeadline : input.Tick;
            long lowerBound = Math.Max(TickDeadline.Add(input.Tick, StatePolicy.Retry), applicableShared);
            state.NextStateTick = state.Align(lowerBound, policy, StateScheduleKind.Retry, targetSpeedFactor: input.TargetSpeedFactor);
        }

        return new DecisionOutcome(rejectedAction ?? action, reason, diagnostics: diagnostics);
    }

    private static void Settle(DecisionState state, StatePolicy policy, DecisionInput input, ActionPlan action, PlaybackReceipt receipt)
    {
        long previousShared = state.SharedDeadline;
        if (receipt.Result == PlaybackResult.Dispatched || receipt.Result == PlaybackResult.Indeterminate)
        {
            state.Protect(action, input, policy);
        }

        if (receipt.Result == PlaybackResult.Dispatched)
        {
            state.ConfirmedTick = input.Tick;
            state.ConfirmedAction = action.Key;
        }

        if (input.StateOpportunity)
        {
            long applicableShared = action.CheckShared ? state.SharedDeadline : input.Tick;
            if (receipt.Result == PlaybackResult.Dispatched)
            {
                double softWait = Math.Ceiling(policy.Wait * (input.StateWaitFactor / input.Activity));
                long wait = softWait >= long.MaxValue ? long.MaxValue : Math.Max(1, (long)softWait);
                long lowerBound = TickDeadline.Add(Math.Max(input.Tick, applicableShared), wait);
                state.NextStateTick = state.Align(lowerBound, policy, StateScheduleKind.Success, wait, input.TargetSpeedFactor);
            }
            else
            {
                long lowerBound = Math.Max(TickDeadline.Add(input.Tick, StatePolicy.Retry), applicableShared);
                state.NextStateTick = state.Align(lowerBound, policy, StateScheduleKind.Retry, targetSpeedFactor: input.TargetSpeedFactor);
            }
        }
        else if (state.SharedDeadline > previousShared && state.SharedDeadline > state.NextStateTick)
        {
            state.NextStateTick = state.Align(state.SharedDeadline, policy, StateScheduleKind.SharedRaise);
        }
    }
}

/// <summary>Native float boundary, not a new modulation range or a clamp.</summary>
public static class OneShotOutput
{
    public static bool TryPrepare(double localVolume, double localPitch, double globalVolume, out float volume, out float pitch)
    {
        double finalVolume = localVolume * globalVolume;
        volume = 0;
        pitch = 0;
        if (double.IsNaN(localVolume) || double.IsInfinity(localVolume) || localVolume < 0
            || double.IsNaN(globalVolume) || double.IsInfinity(globalVolume) || globalVolume < 0
            || double.IsNaN(finalVolume) || double.IsInfinity(finalVolume) || finalVolume < 0 || finalVolume > float.MaxValue
            || double.IsNaN(localPitch) || double.IsInfinity(localPitch) || localPitch <= 0 || localPitch > float.MaxValue)
        {
            return false;
        }
        volume = (float)finalVolume;
        pitch = (float)localPitch;
        return !float.IsInfinity(volume) && !float.IsInfinity(pitch) && pitch > 0 && (finalVolume == 0 || volume > 0);
    }
}

/// <summary>Translates platform evidence without letting diagnostic errors rewrite a receipt.</summary>
public static class OneShotDispatch
{
    public static PlaybackReceipt Execute(Func<bool> preflight, Action nativeCall, Action? diagnostics = null)
    {
        try
        {
            if (!preflight())
            {
                return new PlaybackReceipt(PlaybackResult.Rejected, "PreflightRejected");
            }
        }
        catch (Exception e)
        {
            return new PlaybackReceipt(PlaybackResult.Rejected, "Preflight:" + e.GetType().Name);
        }

        try
        {
            nativeCall();
        }
        catch (Exception e)
        {
            return new PlaybackReceipt(PlaybackResult.Indeterminate, "NativeCall:" + e.GetType().Name);
        }

        try
        {
            diagnostics?.Invoke();
        }
        catch (Exception error)
        {
            return new PlaybackReceipt(PlaybackResult.Dispatched, "NativeCallReturned;Diagnostic:" + error.GetType().Name);
        }

        return new PlaybackReceipt(PlaybackResult.Dispatched, "NativeCallReturned");
    }
}
#endif
