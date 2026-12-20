using System;
using System.Collections.Generic;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.Responses;

/// <summary>Captured revision references only; not another data/lifecycle authority.</summary>
public readonly struct RuntimeView
{
    public readonly DefinitionCatalog Definitions;
    public readonly BehaviorConfiguration Configuration;
    public readonly AudioCatalog Audio;
    public RuntimeView(DefinitionCatalog definitions, BehaviorConfiguration configuration, AudioCatalog audio)
    { Definitions = definitions; Configuration = configuration; Audio = audio; }
}

/// <summary>Current neutral observations. The game adapter samples Pawn/Job/Def values before entering the owner.</summary>
public sealed class ResponseFrame
{
    public string Subject = "";
    public BehaviorDomain Domain = null!;
    public long Tick;
    public bool StateOpportunity;
    public InteractionOpportunity? Interaction;
    public string EventFact = "";
    public string SubjectRole = "Subject";
    public string? ActionFilter;
    public bool Eligible = true;
    public bool ActiveCommand;
    public bool HasVocalOrgans = true;
    public double TalkingChance = 1;
    public double StateWaitFactor = 1;
    public double TargetSpeedFactor = 1;
    public FactSnapshot Facts = FactSnapshot.Empty;
    public IReadOnlyDictionary<string, double> NumericFacts;
    public ISet<string> AvailableFacts;

    public ResponseFrame() : this(new Dictionary<string, double>(), null) { }

    internal ResponseFrame(IReadOnlyDictionary<string, double> numbers, ISet<string>? available)
    {
        NumericFacts = numbers;
        AvailableFacts = available ?? new HashSet<string>(StringComparer.Ordinal);
    }

    public AgeBucket Age = AgeBucket.Adult;
    public ISoundGate SoundGate = null!;
    // A subject-specific selection, captured once for this opportunity. Null keeps the
    // published domain choices. An empty selection still permits the normal final table.
    internal Func<AudioDomain, string, bool>? PackSelection { get; set; }
}

/// <summary>The same fixed/default/options explanation is used by response, sustained review and readers.</summary>
public static class BehaviorContract
{
    public static bool UsesEat(Condition condition) => condition.RequiresFact(EatPolicy.Process) || condition.RequiresFact(EatPolicy.Execution);
    public static bool ConsumesIngestionResult(ActionPlan action)
        => action.RequiresFact(EatPolicy.Result);
    public static Condition EffectiveCondition(ActionPlan action, BehaviorValues behavior)
    {
        var condition = UsesEat(action.Condition) ? new Condition("all", "", action.Condition, EatConditions.Restriction(
            behavior.Phase ?? EatPhase.WholeProcess, behavior.NutritionScope ?? EatNutritionScope.Any, behavior.DrugScope ?? EatDrugScope.Any)) : action.Condition;
        return SelectConditions.UsesSelection(action.Condition) && SelectPolicy.HasParameters(behavior)
            ? new Condition("all", "", condition, SelectConditions.Restriction(behavior)) : condition;
    }
    public static BehaviorValues DeclaredDefaults(ActionPlan action) => DeclaredDefaults(action, "Pawn");
    /// <summary>Only defaults applicable to this subject family enter the sparse configuration fold.</summary>
    public static BehaviorValues DeclaredDefaults(ActionPlan action, string family)
    {
        if (family is not ("Pawn" or "NonPawn" or "Thing" or "WorldObject"))
            throw new ArgumentException("Invalid subject family", nameof(family));
        bool pawn = family == "Pawn";
        return new BehaviorValues
        {
            Scope = pawn ? action.Scope : null, Enabled = true,
            SimulationIntervalTicks = BuiltInActionKeys.Contains(action.Key)
                || action.InheritedClock != null && !UsResponsePolicy.IsOfficialInteraction(action.InheritedClock) ? null : action.Interval,
            InteractionIntervalSeconds = BuiltInActionKeys.Contains(action.Key)
                || action.InheritedClock != null && UsResponsePolicy.IsOfficialInteraction(action.InheritedClock) ? null : action.InteractionIntervalSeconds,
            TalkingEnabled = pawn ? !action.SkipTalking : null, Volume = 1, Pitch = 1,
            Phase = pawn && UsesEat(action.Condition) ? EatPhase.WholeProcess : null,
            NutritionScope = pawn && UsesEat(action.Condition) ? EatNutritionScope.Any : null,
            DrugScope = pawn && UsesEat(action.Condition) ? EatDrugScope.Any : null,
            SelectRequirePlayerControlled = pawn && action.Key == CoreActions.Select ? true : null,
            SelectRequireAwake = pawn && action.Key == CoreActions.Select ? true : null,
            SelectRequireNotDowned = pawn && action.Key == CoreActions.Select ? true : null
        };
    }
    public static BehaviorValues Defaults(ActionPlan action, UsDevelopmentPolicy policy)
        => policy.RuntimePolicy.Defaults(action);
    public static BehaviorValues Defaults(ActionPlan action, UsResponsePolicy policy) => policy.Defaults(action);
    public static BehaviorValues Defaults(ActionPlan action, UsDevelopmentPolicy policy, string family)
        => policy.RuntimePolicy.Defaults(action, family);
    public static BehaviorValues Defaults(ActionPlan action, UsResponsePolicy policy, string family) => policy.Defaults(action, family);
    public static string InvalidTimingUnit(string action, BehaviorValues behavior)
        => UsResponsePolicy.IsOfficialInteraction(action) && behavior.SimulationIntervalTicks.HasValue
            ? "InteractionUsesRealSeconds:RemoveSimulationIntervalTicks:" + action
            : BuiltInActionKeys.Contains(action) && !UsResponsePolicy.IsOfficialInteraction(action) && behavior.InteractionIntervalSeconds.HasValue
                ? "SimulationUsesGameTicks:RemoveInteractionIntervalSeconds:" + action : "";
    public static string InvalidParameters(ActionPlan action, BehaviorValues behavior)
    {
        string timing = InvalidTimingUnit(action.Key, behavior);
        if (timing != "") return timing;
        return !UsesEat(action.Condition) && (behavior.Phase.HasValue || behavior.NutritionScope.HasValue || behavior.DrugScope.HasValue)
            ? "EatParametersRequireIngestionContract"
            : !SelectConditions.UsesSelection(action.Condition) && SelectPolicy.HasParameters(behavior)
                ? "SelectParametersRequireSelectionContract" : "";
    }
    public static bool Authorized(BehaviorConfiguration configuration, EffectiveBehavior effective, BehaviorValues behavior, ResponseFrame frame)
        => ConfigurationAllows(configuration, effective, behavior) && MatchesCommandScope(behavior, frame);

    internal static bool ConfigurationAllows(BehaviorConfiguration configuration, EffectiveBehavior effective, BehaviorValues behavior)
        => configuration.SystemEnabled && !effective.Paused && behavior.Enabled != false && behavior.Scope != BehaviorScope.Disabled;

    internal static bool MatchesCommandScope(BehaviorValues behavior, ResponseFrame frame)
        => behavior.Scope != BehaviorScope.ActiveCommand || frame.ActiveCommand && frame.Facts.Read("us.core/PlayerControlled") == Truth.True;
}
