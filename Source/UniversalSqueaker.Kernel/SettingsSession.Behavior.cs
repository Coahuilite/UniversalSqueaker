extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Responses;
using Verse;
using A = author::UniversalSqueaker;
using Field = author::UniversalSqueaker.SettingsField;

namespace UniversalSqueaker;

internal sealed partial class SettingsSession
{
    private (A.SettingsTarget Target, object? Config, object? Catalog, object? Policy, object? Language) behaviorKey;
    private A.SettingsBehavior? behavior;
    private static readonly A.SettingsBehavior noBehavior = new(Array.Empty<A.SettingsAction>(),
        Array.Empty<A.SettingsOption>(), null, false, Array.Empty<A.SettingsOption>(), "UnavailableTarget");

    private bool HasTarget(A.SettingsTarget target)
        => target.DefName == "" ? target.Child == "" && Enum.IsDefined(target.Kind)
            : Domains().Any(r => r.Target == target && r.Editable);

    private static bool Supports(A.SettingsTarget target, ActionPlan action)
    {
        if (target.Kind == A.SettingsKind.Pawn) return true;
        // Only the two native event sources run on ordinary objects. Do not offer a Pawn
        // contract just because a pack declared a sound for an occurrence we cannot observe.
        var definitions = SqueakerRuntime.Definitions;
        return !action.RequiresVocal
            && action.RequiredFacts.Any(f => f == UsSelectObservation.FactKey || definitions.IsNotificationFact(f))
            && action.RequiredFacts.All(f => f == UsSelectObservation.FactKey || definitions.HasProviderFact(f));
    }

    private static string Label(string key) => ActionPresentations.IsKnown(key)
        ? ActionPresentations.Get(key).DisplayKey.Translate().ToString() : key;
    private static bool Matches(ActionTuningRecord row, A.SettingsTarget target, string key)
        => row.actionKey == key && row.serviceFamily == target.Kind.ToString() && row.targetNamespace == ""
           && row.xenotypeDefName == target.Child
           && (target.Kind == A.SettingsKind.Pawn ? row.raceDefName == target.DefName && row.objectTarget == ""
               : row.objectTarget == target.DefName && row.raceDefName == "");

    private BehaviorValues Own(A.SettingsTarget target, string key)
        => GameSettings.FoldPlayerActionOverrides(settings.actionTuning.Where(r => Matches(r, target, key)));

    // The runtime can see a child through tuning alone, without an assignable pack.
    // Reading that exact action must neither admit a new edit target nor redirect to its race.
    public A.SettingsAction? InspectAction(A.SettingsDecision decision)
    {
        var target = decision.Target;
        if (closed || !GameRuntime.IsOwnerThread || target.DefName == "" || decision.Action == "") return null;
        if (target.Child != "")
        {
            if (target.Kind != A.SettingsKind.Pawn || !ModsConfig.BiotechActive
                || DefinitionFor(target) is not ThingDef race || !IsRace(race)
                || !SqueakXenotypeCatalog.Current.XenotypeByDefName.ContainsKey(target.Child)
                || !GameRuntimeView.HasChildDomain(target.DefName, target.Child, settings.CaptureBehaviorConfiguration())) return null;
        }
        else if (!HasTarget(target)) return null;
        var view = ProjectBehavior(target);
        var action = view.Actions.FirstOrDefault(a => a.Id == decision.Action);
        return action == null || view.Status == "" ? action
            : action with { Status = (view.Status + " " + action.Status).Trim() };
    }

    public A.SettingsBehavior Behavior(A.SettingsTarget target) => HasTarget(target) ? ProjectBehavior(target) : noBehavior;

    private A.SettingsBehavior ProjectBehavior(A.SettingsTarget target)
    {
        var config = settings.CaptureBehaviorConfiguration();
        var current = (target, config, SqueakerRuntime.Definitions, SqueakerRuntime.CurrentPolicy, LanguageDatabase.activeLanguage);
        if (behavior != null && behaviorKey == current) return behavior;
        string family = target.Kind.ToString();
        bool Available(string key) => target.Kind == A.SettingsKind.Pawn ? SqueakerRuntime.ImplementationAvailable(key)
            : SqueakerRuntime.ObjectFactAvailable(family, key);
        var actions = new List<A.SettingsAction>();
        foreach (var action in SqueakerRuntime.Definitions.Actions.OrderByDescending(a => a.Key == CoreActions.Select))
        {
            if (!Supports(target, action)) continue;
            var inherited = action.BaseAction == "" || action.BaseAction == action.Key
                ? null : new Dictionary<string, string>(StringComparer.Ordinal);
            var value = SqueakerRuntime.ExplainSubject(config, action, family, target.DefName, target.Child, Available, inherited);
            try
            {
                var fields = new List<A.ActionField>();
                VisitFields(target, action, Own(target, action.Key), value, fields, null, inherited);
                actions.Add(new(action.Key, Label(action.Key), fields.AsReadOnly(), value.Failure));
            }
            catch (ArgumentException)
            {
                actions.Add(new(action.Key, Label(action.Key), Array.Empty<A.ActionField>(), "InvalidPlayerOverride"));
            }
        }

        var sources = new List<A.SettingsOption>();
        string? sourceId = null;
        string status = "";
        bool canBind = false;
        if (target.DefName != "")
        {
            var domain = Domain(target);
            foreach (var source in SqueakerRuntime.BehaviorSources.Candidates(domain))
                sources.Add(new(source.Id, source.Id));
            try
            {
                var binding = BehaviorSourceState.FromXml(settings.behaviorSourcesXml).Read(domain);
                if (binding.Intent == BehaviorSourceIntent.Bound) sourceId = binding.SourceId;
                canBind = sourceId != null || sources.Count > 0;
                if (sourceId != null && !sources.Any(x => x.Key == sourceId)) status = "MissingBehaviorSource";
            }
            catch (Exception error) when (SqueakLog.IsOrdinary(error)) { status = "UnreadableBehaviorConfig"; }
        }
        var presets = new List<A.SettingsOption>();
        if (target.Kind == A.SettingsKind.Pawn && target.DefName.Length != 0)
            foreach (var preset in DefDatabase<UsBehaviorPresetDef>.AllDefsListForReading)
                if (ContributionAccess.Allows(preset) && Applicable(preset, target))
                    presets.Add(new(preset.defName, string.IsNullOrWhiteSpace(preset.presetLabel) ? preset.defName : preset.presetLabel));

        behavior = new(actions.AsReadOnly(), sources.AsReadOnly(), sourceId, canBind, presets.AsReadOnly(), status);
        behaviorKey = current;
        return behavior;
    }

    // The projection and the edit traverse exactly the same capabilities. A command updates a
    // single member of the latest sparse row; no resolved parent or author value is copied in.
    private static bool VisitFields(A.SettingsTarget target, ActionPlan action, BehaviorValues own,
        EffectiveBehavior? effective, List<A.ActionField>? fields, A.SettingsCommand? command,
        IReadOnlyDictionary<string, string>? sourceActions = null)
    {
        var actual = effective?.Read() ?? own;
        bool accepted = false;
        void Visit<T>(Field key, T? saved, T? value, Action<T?> write, T[]? choices = null) where T : struct
        {
            if (effective != null)
            {
                string name = key.ToString();
                string field = char.ToLowerInvariant(name[0]) + name.Substring(1);
                effective.Origins.TryGetValue(field, out var origin);
                var row = new A.ActionField<T>(key, saved, value, origin ?? "", choices == null ? null : Array.AsReadOnly(choices));
                if (sourceActions != null && sourceActions.TryGetValue(field, out string? from) && from != action.Key)
                {
                    var path = SqueakerRuntime.BehaviorSources.Lineage(action.Key);
                    row = row with { InheritedActions = Array.AsReadOnly(path.SkipWhile(id => id != from).ToArray()) };
                }
                fields!.Add(row);
            }
            if (command is not A.SetAction<T> change || change.Field != key) return;
            if (change.Value.HasValue && choices != null && !choices.Contains(change.Value.Value)) return;
            write(change.Value);
            accepted = true;
        }

        Visit(Field.Enabled, own.Enabled, actual.Enabled, v => own.Enabled = v);
        Visit(Field.Volume, own.Volume, actual.Volume, v => own.Volume = v);
        Visit(Field.Pitch, own.Pitch, actual.Pitch, v => own.Pitch = v);
        if (action.AcceptsSeconds)
            Visit(Field.InteractionIntervalSeconds, own.InteractionIntervalSeconds, actual.InteractionIntervalSeconds, v => own.InteractionIntervalSeconds = v);
        // Only Pawns get periodic state opportunities. Other subjects need a notification to use ticks.
        if (action.AcceptsTicks && (target.Kind == A.SettingsKind.Pawn || action.RequiredFacts.Any(SqueakerRuntime.Definitions.IsNotificationFact)))
            Visit(Field.SimulationIntervalTicks, own.SimulationIntervalTicks, actual.SimulationIntervalTicks, v => own.SimulationIntervalTicks = v);
        if (target.Kind != A.SettingsKind.Pawn) return accepted;

        var scopes = Enum.GetValues<A.BehaviorScope>().Where(x => !ActionPresentations.IsKnown(action.Key)
            || BuiltInPawnContracts.NormalizeScope(action.Key, (BehaviorScope)x) == (BehaviorScope)x).ToArray();
        Visit(Field.Scope, (A.BehaviorScope?)own.Scope, (A.BehaviorScope?)actual.Scope, v => own.Scope = (BehaviorScope?)v, scopes);
        Visit(Field.TalkingEnabled, own.TalkingEnabled, actual.TalkingEnabled, v => own.TalkingEnabled = v);
        Visit(Field.AgeEnabled, own.AgeEnabled, actual.AgeEnabled, v => own.AgeEnabled = v);
        Visit(Field.MoodEnabled, own.MoodEnabled, actual.MoodEnabled, v => own.MoodEnabled = v);
        if (SelectConditions.UsesSelection(action.Condition))
        {
            Visit(Field.SelectRequirePlayerControlled, own.SelectRequirePlayerControlled, actual.SelectRequirePlayerControlled, v => own.SelectRequirePlayerControlled = v);
            Visit(Field.SelectRequireAwake, own.SelectRequireAwake, actual.SelectRequireAwake, v => own.SelectRequireAwake = v);
            Visit(Field.SelectRequireNotDowned, own.SelectRequireNotDowned, actual.SelectRequireNotDowned, v => own.SelectRequireNotDowned = v);
        }
        if (BehaviorContract.UsesEat(action.Condition))
        {
            Visit(Field.Phase, (A.EatPhase?)own.Phase, (A.EatPhase?)actual.Phase, v => own.Phase = (EatPhase?)v, Enum.GetValues<A.EatPhase>());
            Visit(Field.NutritionScope, (A.EatNutritionScope?)own.NutritionScope, (A.EatNutritionScope?)actual.NutritionScope,
                v => own.NutritionScope = (EatNutritionScope?)v, Enum.GetValues<A.EatNutritionScope>());
            Visit(Field.DrugScope, (A.EatDrugScope?)own.DrugScope, (A.EatDrugScope?)actual.DrugScope,
                v => own.DrugScope = (EatDrugScope?)v, Enum.GetValues<A.EatDrugScope>());
        }
        return accepted;
    }

    private A.SettingsResult Tune(A.SettingsCommand command)
    {
        var (target, key) = command switch
        {
            A.ResetAction c => (c.Target, c.Action),
            A.SetAction<bool> c => (c.Target, c.Action),
            A.SetAction<double> c => (c.Target, c.Action),
            A.SetAction<long> c => (c.Target, c.Action),
            A.SetAction<A.BehaviorScope> c => (c.Target, c.Action),
            A.SetAction<A.EatPhase> c => (c.Target, c.Action),
            A.SetAction<A.EatNutritionScope> c => (c.Target, c.Action),
            A.SetAction<A.EatDrugScope> c => (c.Target, c.Action),
            _ => default
        };
        if (key == null || !HasTarget(target) || SqueakerRuntime.Definitions.FindAction(key) is not { } action
            || !Supports(target, action)) return Rejected("UnavailableAction");
        if (command is A.ResetAction)
        {
            if (settings.actionTuning.RemoveAll(r => Matches(r, target, key)) == 0) return Unchanged;
        }
        else
        {
            BehaviorValues values;
            try { values = Own(target, key); }
            catch (ArgumentException) { return Rejected("InvalidPlayerOverride"); }
            var before = values.Copy();
            if (!VisitFields(target, action, values, null, null, command)) return Rejected("UnsupportedField");
            if (values.SameDisplayInputs(before)) return Unchanged;
            if (!settings.TryReplaceBehaviorOverride(target.Kind.ToString(), "", target.DefName, target.Child,
                    key, values, () => true, out string detail)) return Rejected(detail);
        }
        return PublishEdit();
    }

    private A.SettingsResult PublishEdit()
    {
        persistence.Queue();
        persistence.PublishQueuedSettings();
        return Queued;
    }

    private A.SettingsResult ChangeSource(A.SetSource change)
    {
        var current = Behavior(change.Target);
        if (!current.CanChangeSource || change.SourceId != null && !current.Sources.Any(x => x.Key == change.SourceId))
            return Rejected("InvalidBehaviorSource");
        if (change.SourceId != null && current.SourceId == change.SourceId) return Unchanged;
        var domain = Domain(change.Target);
        if (change.SourceId == null && BehaviorSourceState.FromXml(settings.behaviorSourcesXml).Read(domain).Intent == BehaviorSourceIntent.Inherit)
            return Unchanged;
        return persistence.TryCommitBehaviorSource(domain, change.SourceId, out string detail) ? Committed(detail) : Rejected(detail);
    }

    private static bool Applicable(UsBehaviorPresetDef preset, A.SettingsTarget target)
    {
        try
        {
            var entries = BehaviorPresetImporter.ValuesFor(preset, target.DefName, target.Child);
            return entries.Count != 0 && entries.All(x => SqueakerRuntime.Definitions.FindAction(x.Key) is { } action
                && BehaviorContract.InvalidParameters(action, x.Value) == "");
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { return false; }
    }

    private A.SettingsResult Import(A.ImportPreset command)
    {
        var target = command.Target;
        if (target.DefName == "" || target.Kind != A.SettingsKind.Pawn || !HasTarget(target)
            || string.IsNullOrEmpty(command.PresetId)
            || DefDatabase<UsBehaviorPresetDef>.GetNamedSilentFail(command.PresetId) is not { } preset
            || !ContributionAccess.Allows(preset) || !Applicable(preset, target)) return Rejected("InvalidPlayerTemplate");
        var selected = new BehaviorPresetImporter.Selection();
        if (target.Child == "") selected.RaceDefNames.Add(target.DefName);
        else selected.XenotypeDomainKeys.Add(BehaviorPresetImporter.XenotypeDomainKey(target.DefName, target.Child));
        try
        {
            if (BehaviorPresetImporter.Import(preset, selected, settings).ActionsImported == 0) return Unchanged;
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { return Rejected("InvalidPlayerTemplate"); }
        return PublishEdit();
    }
}
