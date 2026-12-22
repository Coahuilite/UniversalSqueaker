using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Responses;

/// <summary>
/// Serial owner for one stable subject. Current domain and captured configuration are inputs, not
/// session identity. The platform supplies synchronous facts/output; no native object is retained.
/// </summary>
public sealed class ResponseSession
{
    public string Subject { get; }
    public DecisionState State { get; }
    public DecisionOutcome LastOutcome { get; private set; }
    private StatePolicy policy;
    private readonly ResponseDecision decision = new();
    private readonly SustainedPlayback sustained = new();
    private readonly Dictionary<string, EffectiveBehavior> effectiveActions = new(StringComparer.Ordinal);
    private readonly System.Collections.ObjectModel.ReadOnlyDictionary<string, EffectiveBehavior> effectiveView;
    public IReadOnlyDictionary<string, EffectiveBehavior> EffectiveActions => effectiveView;
    // A single entry accompanies effectiveActions. The declaration array belongs to one
    // published catalog, including its source directory. Never retain the frame or its facts.
    private sealed class StateFold(BehaviorConfiguration configuration, UsResponsePolicy policy,
        BehaviorDomain domain, ActionPlan[] declarations, HashSet<string> available, ActionPlan[] plans)
    {
        private readonly HashSet<string> capabilities = new(available, StringComparer.Ordinal);
        internal readonly ActionPlan[] Plans = plans;

        internal bool Matches(BehaviorConfiguration current, UsResponsePolicy selected, BehaviorDomain target,
            ActionPlan[] candidates, HashSet<string> implemented)
            => ReferenceEquals(configuration, current) && ReferenceEquals(policy, selected)
                && ReferenceEquals(declarations, candidates) && domain.Equals(target) && capabilities.SetEquals(implemented);
    }
    private StateFold? stateFold;
    private long observedTick;
    private bool checksShared;
    public SessionObservation Observe() => new(LastOutcome.Action ?? "", LastOutcome.Reason ?? "", LastOutcome.Receipt,
        observedTick, State.SharedDeadline, State.ActionDeadline(LastOutcome.Action ?? ""), State.NextStateTick,
        State.ConfirmedTick, checksShared, sustained.ActiveKey);

    public ResponseSession(string subject, long firstOpportunity, StatePolicy policy)
    {
        if (string.IsNullOrWhiteSpace(subject)) throw new ArgumentException("Stable subject identity required", nameof(subject));
        Subject = subject;
        effectiveView = new System.Collections.ObjectModel.ReadOnlyDictionary<string, EffectiveBehavior>(effectiveActions);
        State = new DecisionState(firstOpportunity);
        this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
    }
    public ResponseSession(string subject, long firstOpportunity, StatePolicy policy, StatePhaseInput? phaseInput)
        : this(subject, firstOpportunity, policy)
    {
        if (!phaseInput.HasValue) return;
        State.BindPhaseInput(phaseInput.Value);
        State.NextStateTick = State.Align(firstOpportunity, policy, StateScheduleKind.Initial);
    }

    internal ResponseSession(string subject, long now, StatePolicy policy, long initialSpread, int subjectId,
        StatePhaseInput? phaseInput, double targetSpeedFactor) : this(subject, now, policy)
    {
        if (phaseInput.HasValue) State.BindPhaseInput(phaseInput.Value);
        if (State.PhaseActive(policy))
            State.NextStateTick = State.Align(now, policy, StateScheduleKind.Initial, targetSpeedFactor: targetSpeedFactor);
        else
        {
            long offset = initialSpread == 0 ? 0 : (long)((uint)subjectId % (ulong)initialSpread);
            State.NextStateTick = TickDeadline.Add(now, offset);
        }
    }

    // Future settlements use the new input; all already-reserved state and owned audio stay here.
    internal void UsePolicy(StatePolicy policy) => this.policy = policy ?? throw new ArgumentNullException(nameof(policy));

    public string ActiveAction => sustained.ActiveKey;
    internal bool HasSustainedHandle => sustained.HasHandle;
    public string LastEndReason => sustained.LastEndReason;
    internal long EndRevision => sustained.EndRevision;
    public bool ReviewDue(long tick) => sustained.ReviewDue(tick);

    public DecisionOutcome Respond(DecisionInput input, IResponseRandom random, IResponseOutput output)
    {
        if (input.Subject != Subject) throw new ArgumentException("SubjectOwnerMismatch", nameof(input));
        input.ActiveSustainedKey = sustained.ActiveKey;
        // Decision reserves AttemptTick before output. Re-entry observes this same State immediately.
        LastOutcome = decision.Run(State, policy, input, random, output);
        observedTick = input.Tick;
        checksShared = false;
        foreach (var action in input.Actions)
        {
            if (action.Key != LastOutcome.Action) continue;
            checksShared = action.CheckShared;
            break;
        }
        return LastOutcome;
    }

    public DecisionOutcome Respond(RuntimeView view, ResponseFrame frame, UsDevelopmentPolicy selectedPolicy,
        IResponseRandom random, IResponseOutput output)
        => Respond(view, frame, selectedPolicy.RuntimePolicy, random, output);

    public DecisionOutcome Respond(RuntimeView view, ResponseFrame frame, UsResponsePolicy selectedPolicy,
        IResponseRandom random, IResponseOutput output)
        => Respond(view, frame, selectedPolicy, random, output, candidates: null);

    internal DecisionOutcome Respond(RuntimeView view, ResponseFrame frame, UsResponsePolicy selectedPolicy,
        IResponseRandom random, IResponseOutput output, ActionPlan[]? candidates)
    {
        if (frame.Subject != Subject) throw new ArgumentException("SubjectOwnerMismatch", nameof(frame));
        var domain = frame.Domain ?? throw new ArgumentException("Response frame requires a domain", nameof(frame));
        var facts = frame.Facts ?? throw new ArgumentException("Response frame requires a fact snapshot", nameof(frame));
        candidates ??= view.Definitions.Candidates(frame.StateOpportunity, frame.EventFact, frame.ActionFilter);
        if (!frame.StateOpportunity && candidates.Length == 0
            && !string.IsNullOrWhiteSpace(frame.SubjectRole)
            && (frame.Interaction.HasValue || !ResponseDecision.HasAcceptedInteractionFact(facts))
            && ResponseDecision.OpportunityRejection(false, frame.EventFact, frame.Interaction) == null
            && ResponseDecision.ValidRhythm(State, policy, view.Configuration.Activity,
                selectedPolicy.StateWaitFactor * frame.StateWaitFactor, frame.TargetSpeedFactor))
            return new DecisionOutcome("", "NoTrueAction");

        // Custom sets may have arbitrary Contains behavior. Only compare detached,
        // ordinal capabilities for the unfiltered state pass. Events replace the live view.
        var available = frame.AvailableFacts as HashSet<string>;
        bool reusable = frame.StateOpportunity && view.Definitions.IsPublishedStateSet(candidates)
            && available?.GetType() == typeof(HashSet<string>) && ReferenceEquals(available.Comparer, StringComparer.Ordinal);
        var previous = reusable && stateFold != null && stateFold.Matches(view.Configuration, selectedPolicy,
            domain, candidates, available!) ? stateFold.Plans : null;
        if (previous == null)
        {
            stateFold = null;
            effectiveActions.Clear();
        }
        var plans = new ActionPlan[candidates.Length];
        for (int i = 0; i < candidates.Length; i++)
        {
            var action = candidates[i];
            var effective = previous != null ? effectiveActions[action.Key]
                : view.Configuration.ResolveAction(domain, action, selectedPolicy, view.Definitions.BehaviorSources, frame.AvailableFacts.Contains);
            if (previous == null) effectiveActions.Add(action.Key, effective);
            var behavior = effective.Captured;
            string invalid = BehaviorContract.InvalidParameters(action, behavior);
            string? block = null, source = null;
            if (!BehaviorContract.ConfigurationAllows(view.Configuration, effective, behavior) || invalid != "")
                block = effective.Paused ? effective.Failure : invalid != "" ? invalid : "ActionOrScopeRejected";
            else
            {
                if (action.Key == CoreActions.Equip) source = selectedPolicy.EquipSourceRejection(facts);
                if (source == null && !BehaviorContract.MatchesCommandScope(behavior, frame))
                {
                    if (frame.StateOpportunity) block = "ActionOrScopeRejected";
                    else source = "ActionOrScopeRejected";
                }
            }
            // Command scope and Equip qualification are sampled again even on a retry.
            var prior = previous?[i];
            plans[i] = prior != null && prior.BlockReason == block && prior.SourceRejection == source
                ? prior : new ActionPlan(action, behavior, selectedPolicy, frame.StateOpportunity, block, source);
        }

        if (reusable && previous == null)
            stateFold = new StateFold(view.Configuration, selectedPolicy, domain, candidates, available!, (ActionPlan[])plans.Clone());
        // Fold in declaration order. Only sort this opportunity's detached, unique-key plans.
        if (plans.Length > 1) Array.Sort(plans, (a, b) => a.Priority != b.Priority
            ? b.Priority.CompareTo(a.Priority) : StringComparer.Ordinal.Compare(a.Key, b.Key));
        // An event can arrive between a settings publication and the next maintenance
        // pass. A new mapping for the same action cannot keep the old handle alive.
        string? failedEnd = null;
        if (sustained.ActiveAudio is { } active && !AudioAuthorized(view, frame, active, selectedPolicy)
            && !Stop("CurrentAudioAuthorizationUnavailable"))
            failedEnd = LastEndReason;
        return Respond(new DecisionInput(frame.Subject, domain, facts, view.Definitions, frame.NumericFacts, plans)
        {
            FailedEnd = failedEnd,
            SubjectRole = frame.SubjectRole, Tick = frame.Tick,
            StateOpportunity = frame.StateOpportunity, Eligible = frame.Eligible, Interaction = frame.Interaction,
            EventFact = frame.EventFact,
            HasVocalOrgans = frame.HasVocalOrgans, TalkingChance = frame.TalkingChance,
            Activity = view.Configuration.Activity, StateWaitFactor = selectedPolicy.StateWaitFactor * frame.StateWaitFactor,
            TargetSpeedFactor = frame.TargetSpeedFactor, AudioCatalog = view.Audio,
            LimitToPacks = view.Configuration.LimitToPacks,
            AudioContext = new Kernel.SelectionContext(domain.Identity, "", frame.Age, true, view.Configuration.AllowEggs),
            SoundGate = frame.SoundGate, SourceMode = view.Configuration.SourceMode, SelectedPacks = view.Configuration.IsPackSelected
        }, random, output);
    }

    public string Review(RuntimeView view, ResponseFrame frame, UsDevelopmentPolicy selectedPolicy, bool force)
        => Review(view, frame, selectedPolicy.RuntimePolicy, force);

    public string Review(RuntimeView view, ResponseFrame frame, UsResponsePolicy selectedPolicy, bool force)
    {
        if (frame.Subject != Subject) throw new ArgumentException("SubjectOwnerMismatch", nameof(frame));
        var action = view.Definitions.FindAction(ActiveAction);
        if (action == null) { Stop("CurrentContractUnavailable"); return LastEndReason; }
        var effective = view.Configuration.ResolveAction(frame.Domain, action, selectedPolicy, view.Definitions.BehaviorSources, frame.AvailableFacts.Contains);
        var behavior = effective.Captured;
        var active = sustained.ActiveAudio;
        if (active != null && !AudioAuthorized(view, frame, active, selectedPolicy, effective))
        {
            Stop("CurrentAudioAuthorizationUnavailable");
            return LastEndReason;
        }
        return Review(frame.Tick, frame.Facts, BehaviorContract.EffectiveCondition(action, behavior),
            frame.Eligible && BehaviorContract.Authorized(view.Configuration, effective, behavior, frame)
            && BehaviorContract.InvalidParameters(action, behavior) == "" && (!action.RequiresVocal || frame.HasVocalOrgans), force);
    }

    private bool AudioAuthorized(RuntimeView view, ResponseFrame frame, AudioCandidate active,
        UsResponsePolicy policy, EffectiveBehavior? current = null)
    {
        if (view.Definitions.FindAction(active.Action) is not { Sustained: true } action) return false;
        if (view.Configuration.LimitToPacks && active.SourceTier == Kernel.ChainTier.BuiltInFallback) return false;
        // A zero local gain with a positive action gain is already silent independently
        // of this setting. Changing the action alone cannot make that handle audible.
        if (active.ActionMuted is bool muted && (muted || active.Volume != 0))
        {
            // An unrelated event may omit the active action from this opportunity's plans.
            // Maintenance always supplies its own fresh fold, never the previous event's.
            current ??= effectiveActions.TryGetValue(active.Action, out var folded) ? folded
                : view.Configuration.ResolveAction(frame.Domain, action, policy,
                    view.Definitions.BehaviorSources, frame.AvailableFacts.Contains);
            if ((current.Captured.Volume == 0) != muted) return false;
        }
        return view.Audio.Authorizes(active,
            new Kernel.SelectionContext(frame.Domain.Identity, active.Action, frame.Age, true, view.Configuration.AllowEggs, true),
            view.Configuration.SourceMode, frame.SoundGate, view.Configuration.IsPackSelected);
    }

    public PlaybackReceipt StartPrepared(PlaybackRequest request, bool sustainedMaterial, Func<SustainedStart> start)
    {
        if (request.Subject != Subject) return new PlaybackReceipt(PlaybackResult.Rejected, "SubjectOwnerMismatch");
        return sustained.Dispatch(request, sustainedMaterial, start);
    }

    public string Review(long tick, FactSnapshot facts, Condition? currentCondition, bool authorized, bool force = false)
    {
        if (!authorized)
        {
            sustained.Stop("CurrentAuthorizationUnavailable");
            return sustained.LastEndReason;
        }
        return sustained.Review(tick, facts, currentCondition, force);
    }

    public void Maintain() => sustained.Maintain();
    public bool Stop(string reason = "SessionReleased") => sustained.Stop(reason);
}
