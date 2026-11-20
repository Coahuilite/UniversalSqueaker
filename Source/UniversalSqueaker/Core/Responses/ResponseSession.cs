using System;
using System.Collections.Generic;
using System.Linq;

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
    public string LastEndReason => sustained.LastEndReason;
    internal long EndRevision => sustained.EndRevision;
    public bool ReviewDue(long tick) => sustained.ReviewDue(tick);

    public DecisionOutcome Respond(DecisionInput input, IResponseRandom random, IResponseOutput output)
        => Respond(input, random, output, catalogCandidates: false);

    private DecisionOutcome Respond(DecisionInput input, IResponseRandom random, IResponseOutput output, bool catalogCandidates)
    {
        if (input.Subject != Subject) throw new ArgumentException("SubjectOwnerMismatch", nameof(input));
        input.ActiveSustainedKey = sustained.ActiveKey;
        // Decision reserves AttemptTick before output. Re-entry observes this same State immediately.
        LastOutcome = decision.Run(State, policy, input, random, output, catalogCandidates);
        observedTick = input.Tick;
        checksShared = input.Actions.FirstOrDefault(x => x.Key == LastOutcome.Action)?.CheckShared ?? false;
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

        var plans = new List<ActionPlan>();
        var modulation = new Dictionary<string, ModulationPlan>(StringComparer.Ordinal);
        var blocked = new HashSet<string>(StringComparer.Ordinal);
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string>? sourceRejections = null;
        var interactionIntervals = new Dictionary<string, double>(StringComparer.Ordinal);
        effectiveActions.Clear();
        foreach (var action in candidates)
        {
            var effective = view.Configuration.Resolve(domain, action.Key, BehaviorContract.Defaults(action, selectedPolicy, domain.Family),
                view.Definitions.BehaviorSources, frame.AvailableFacts.Contains, action.RequiredFacts);
            effectiveActions.Add(action.Key, effective);
            var behavior = effective.Read();
            if (behavior.InteractionIntervalSeconds.HasValue) interactionIntervals[action.Key] = behavior.InteractionIntervalSeconds.Value;
            string invalid = BehaviorContract.InvalidParameters(action, behavior);
            if (!BehaviorContract.ConfigurationAllows(view.Configuration, effective, behavior) || invalid != "")
            {
                blocked.Add(action.Key);
                if (effective.Paused) reasons[action.Key] = effective.Failure;
                else if (invalid != "") reasons[action.Key] = invalid;
            }
            else
            {
                // Only a source mismatch may let another action compete; configuration failures still block after selection.
                string? sourceRejection = action.Key == CoreActions.Equip ? selectedPolicy.EquipSourceRejection(facts) : null;
                if (sourceRejection == null && !BehaviorContract.MatchesCommandScope(behavior, frame))
                {
                    // A state sample can fail its configured scope without an event source to exclude.
                    if (frame.StateOpportunity) blocked.Add(action.Key);
                    else sourceRejection = "ActionOrScopeRejected";
                }
                if (sourceRejection != null)
                    (sourceRejections ??= new Dictionary<string, string>(StringComparer.Ordinal)).Add(action.Key, sourceRejection);
            }
            plans.Add(new ActionPlan(action.Key, action.Priority, BehaviorContract.EffectiveCondition(action, behavior),
                behavior.SimulationIntervalTicks ?? action.Interval, selectedPolicy.ChecksShared(action), action.WriteShared,
                frame.StateOpportunity ? action.Chance : action.Chance * selectedPolicy.EventProbability, action.BaseAction,
                domain.Family != "Pawn" || (behavior.TalkingEnabled.HasValue ? !behavior.TalkingEnabled.Value : action.SkipTalking),
                behavior.Volume ?? 1, behavior.Pitch ?? 1, action.Sustained, action.RequiresVocal, action.SubjectRole, action.Scope));
            modulation.Add(action.Key, ResponseModulation.Resolve(frame.Subject, behavior, frame.NumericFacts, view.Definitions.Responses, facts.Ingestion));
        }
        return Respond(new DecisionInput
        {
            Subject = frame.Subject, Domain = domain.Target, ChildDomain = domain.Child,
            Family = domain.Family == "Pawn" ? SubjectFamily.PawnRace : SubjectFamily.NonPawn,
            TargetNamespace = domain.Namespace, SubjectRole = frame.SubjectRole, Tick = frame.Tick,
            StateOpportunity = frame.StateOpportunity, Eligible = frame.Eligible, Interaction = frame.Interaction,
            EventFact = frame.EventFact,
            InteractionIntervals = interactionIntervals,
            HasVocalOrgans = frame.HasVocalOrgans, TalkingChance = frame.TalkingChance,
            Activity = view.Configuration.Activity, StateWaitFactor = selectedPolicy.StateWaitFactor * frame.StateWaitFactor,
            TargetSpeedFactor = frame.TargetSpeedFactor,
            Facts = facts, Actions = plans.ToArray(), ActionModulation = modulation,
            BlockedActions = blocked, BlockedActionReasons = reasons, CandidateSourceRejections = sourceRejections, AudioCatalog = view.Audio,
            AudioContext = new Kernel.SelectionContext(domain.Identity, "", frame.Age, true, view.Configuration.AllowEggs),
            SoundGate = frame.SoundGate, SourceMode = view.Configuration.SourceMode, SelectedPacks = view.Configuration.IsPackSelected
        }, random, output, catalogCandidates: true);
    }

    public string Review(RuntimeView view, ResponseFrame frame, UsDevelopmentPolicy selectedPolicy, bool force)
        => Review(view, frame, selectedPolicy.RuntimePolicy, force);

    public string Review(RuntimeView view, ResponseFrame frame, UsResponsePolicy selectedPolicy, bool force)
    {
        if (frame.Subject != Subject) throw new ArgumentException("SubjectOwnerMismatch", nameof(frame));
        var action = view.Definitions.Actions.FirstOrDefault(x => x.Key == ActiveAction);
        if (action == null) { Stop("CurrentContractUnavailable"); return LastEndReason; }
        var effective = view.Configuration.Resolve(frame.Domain, action.Key, BehaviorContract.Defaults(action, selectedPolicy, frame.Domain.Family),
            view.Definitions.BehaviorSources, frame.AvailableFacts.Contains, action.RequiredFacts);
        var behavior = effective.Read();
        var active = sustained.ActiveAudio;
        if (active != null && !view.Audio.Authorizes(active,
            new Kernel.SelectionContext(frame.Domain.Identity, action.Key, frame.Age, true, view.Configuration.AllowEggs),
            view.Configuration.SourceMode, frame.SoundGate, view.Configuration.IsPackSelected))
        {
            Stop("CurrentAudioAuthorizationUnavailable");
            return LastEndReason;
        }
        return Review(frame.Tick, frame.Facts, BehaviorContract.EffectiveCondition(action, behavior),
            frame.Eligible && BehaviorContract.Authorized(view.Configuration, effective, behavior, frame)
            && BehaviorContract.InvalidParameters(action, behavior) == "" && (!action.RequiresVocal || frame.HasVocalOrgans), force);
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
