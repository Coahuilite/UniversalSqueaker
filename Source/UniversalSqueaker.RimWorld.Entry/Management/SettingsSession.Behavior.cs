using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Sdk;
using Verse;
using A = global::UniversalSqueaker;
using Field = global::UniversalSqueaker.SettingsField;

namespace UniversalSqueaker;

internal sealed partial class SettingsSession
{
    private (A.SettingsTarget Target, ProductCatalog? Product, BehaviorConfiguration? Config, long Generation,
        string? Sources, object? Language) behaviorKey;
    private A.SettingsBehavior? behavior;
    private static readonly A.SettingsBehavior noBehavior = new(Array.Empty<A.SettingsAction>(),
        Array.Empty<A.SettingsOption>(), null, false, Array.Empty<A.SettingsOption>(), "UnavailableTarget");

    private bool HasTarget(A.SettingsTarget target)
        => target.DefName == "" ? target.Child == "" && Enum.IsDefined(target.Kind)
            : Domains().Any(r => r.Target == target && r.Editable);

    private static string Label(string key) => ActionPresentations.IsKnown(key)
        ? ActionPresentations.Get(key).DisplayKey.Translate().ToString() : key;
    private static bool Matches(ActionTuningRecord row, A.SettingsTarget target, string key)
        => row.actionKey == key && row.serviceFamily == target.Kind.ToString() && row.targetNamespace == ""
           && row.xenotypeDefName == target.Child
           && (target.Kind == A.SettingsKind.Pawn ? row.raceDefName == target.DefName && row.objectTarget == ""
               : row.objectTarget == target.DefName && row.raceDefName == "");

    private BehaviorValues Own(A.SettingsTarget target, string key)
        => GameSettings.FoldPlayerActionOverrides(settings.actionTuning.Where(r => Matches(r, target, key)));

    public A.SettingsBehavior Behavior(A.SettingsTarget target)
    {
        if (!HasTarget(target) || settings.RuntimeDomain is not { } runtime) return noBehavior;
        // A source commit can change the saved choice without queuing an edit or
        // publishing successfully. Effective values still follow the published configuration.
        var current = (target, runtime, runtime.Configuration, persistence.Owner.Generation,
            settings.behaviorSourcesXml, LanguageDatabase.activeLanguage);
        if (behavior != null && behaviorKey == current) return behavior;
        // Mappings describe potential supply. A particular age, cooldown or failed
        // draw must never remove a control from the editor.
        var mapped = new HashSet<string>(StringComparer.Ordinal);
        if (target.DefName != "")
        {
            var root = target with { Child = "" };
            foreach (var domain in Domains())
                if (domain.Target == target || domain.Target == root)
                    foreach (var pack in domain.Packs)
                        if (pack.Selected && runtime.FindPack(pack.Key) is { } admitted)
                            mapped.UnionWith(admitted.MappedActions);
        }
        var actions = new List<A.SettingsAction>();
        var explanations = runtime.Explain(target.Kind.ToString(), target.DefName, target.Child);
        foreach (var action in explanations.OrderByDescending(a => a.Action == CoreActions.Select))
        {
            string key = action.Action;
            if (!runtime.OwnsAction(key)) continue;
            try
            {
                var fields = new List<A.ActionField>();
                var own = Own(target, key);
                VisitFields(target, action, own, fields, null);
                bool edited = own.PresentKeys().Any() || own.UnsupportedTiming.Length != 0;
                actions.Add(new(key, Label(key), fields.AsReadOnly(), action.Failure)
                {
                    Parent = action.BaseAction, HasOverride = edited,
                    Relevant = mapped.Contains(key) || action.Paused || action.Origins.Values.Any(x =>
                        x.StartsWith("author:", StringComparison.Ordinal) || x.StartsWith("player:", StringComparison.Ordinal))
                });
            }
            catch (ArgumentException)
            {
                actions.Add(new(key, Label(key), Array.Empty<A.ActionField>(), "InvalidPlayerOverride"));
            }
            catch (JsonException)
            {
                actions.Add(new(key, Label(key), Array.Empty<A.ActionField>(), "InvalidBehaviorExplanation"));
            }
        }

        var sources = new List<A.SettingsOption>();
        string? sourceId = null;
        string status = "";
        bool canBind = false;
        bool unconfigured = false, rejectedTiming = false;
        string[] boundActions = Array.Empty<string>();
        if (target.DefName != "")
        {
            var domain = Domain(target);
            try
            {
                foreach (var source in runtime.BehaviorSources.Candidates(domain))
                    sources.Add(new(source.Id, source.Id) { Actions = source.Contributions.Select(c => c.Action).ToArray() });
                var binding = settings.ReadBinding(runtime, domain);
                unconfigured = binding.Intent == BehaviorSourceIntent.Unconfigured;
                rejectedTiming = binding.RejectedTimingXml.Length != 0;
                if (binding.Intent == BehaviorSourceIntent.Bound)
                {
                    sourceId = binding.SourceId;
                    boundActions = (binding.Snapshot?.Contributions.Select(c => c.Action) ?? Enumerable.Empty<string>())
                        .Concat(binding.RejectedTimingActions).Distinct(StringComparer.Ordinal).ToArray();
                }
                canBind = sourceId != null || sources.Count > 0;
                if (sourceId != null && !sources.Any(x => x.Key == sourceId)) status = "MissingBehaviorSource";
                else if (rejectedTiming) status = "SourceTimingRejected";
            }
            catch (Exception error) when (SqueakLog.IsOrdinary(error)) { status = "UnreadableBehaviorConfig"; }
        }
        var presets = new List<A.SettingsOption>();
        if (target.Kind == A.SettingsKind.Pawn && target.DefName.Length != 0)
            foreach (var preset in DefDatabase<UsBehaviorPresetDef>.AllDefsListForReading)
                if (ContributionAccess.Allows(preset) && Applicable(preset, target))
                    presets.Add(new(preset.defName, string.IsNullOrWhiteSpace(preset.presetLabel) ? preset.defName : preset.presetLabel));

        behavior = new(actions.AsReadOnly(), sources.AsReadOnly(), sourceId, canBind, presets.AsReadOnly(), status)
            { Unconfigured = unconfigured, RejectedTiming = rejectedTiming, BoundActions = boundActions };
        behaviorKey = current;
        return behavior;
    }

    // The projection and the edit traverse exactly the same capabilities. A command updates a
    // single member of the latest sparse row; no resolved parent or author value is copied in.
    private static bool VisitFields(A.SettingsTarget target, UsExplanation action, BehaviorValues own,
        List<A.ActionField>? fields, A.SettingsCommand? command)
    {
        var actual = fields == null ? own : action.Values.Deserialize<BehaviorValues>(UsWire.Format)
            ?? throw new JsonException("Missing effective values");
        bool accepted = false;
        void Visit<T>(Field key, T? saved, T? value, Action<T?> write, T[]? choices = null) where T : struct
        {
            if (fields != null)
            {
                string name = key.ToString();
                action.Origins.TryGetValue(char.ToLowerInvariant(name[0]) + name.Substring(1), out var origin);
                fields.Add(new A.ActionField<T>(key, saved, value, origin ?? "", choices == null ? null : Array.AsReadOnly(choices)));
            }
            if (command is not A.SetAction<T> change || change.Field != key) return;
            if (change.Value.HasValue && choices != null && !choices.Contains(change.Value.Value)) return;
            write(change.Value);
            accepted = true;
        }

        Visit(Field.Enabled, own.Enabled, actual.Enabled, v => own.Enabled = v);
        Visit(Field.Volume, own.Volume, actual.Volume, v => own.Volume = v);
        Visit(Field.Pitch, own.Pitch, actual.Pitch, v => own.Pitch = v);
        if (action.CanEditSeconds)
            Visit(Field.InteractionIntervalSeconds, own.InteractionIntervalSeconds, actual.InteractionIntervalSeconds, v => own.InteractionIntervalSeconds = v);
        if (action.CanEditTicks)
            Visit(Field.SimulationIntervalTicks, own.SimulationIntervalTicks, actual.SimulationIntervalTicks, v => own.SimulationIntervalTicks = v);
        if (target.Kind != A.SettingsKind.Pawn) return accepted;

        var scopes = Enum.GetValues<A.BehaviorScope>().Where(x => action.AllowedScopes?.Contains(x.ToString())
            ?? (!ActionPresentations.IsKnown(action.Action) || BuiltInPawnContracts.NormalizeScope(action.Action, x) == x)).ToArray();
        Visit(Field.Scope, own.Scope, actual.Scope, v => own.Scope = v, scopes);
        Visit(Field.TalkingEnabled, own.TalkingEnabled, actual.TalkingEnabled, v => own.TalkingEnabled = v);
        Visit(Field.AgeEnabled, own.AgeEnabled, actual.AgeEnabled, v => own.AgeEnabled = v);
        Visit(Field.MoodEnabled, own.MoodEnabled, actual.MoodEnabled, v => own.MoodEnabled = v);
        if (action.UsesSelection)
        {
            Visit(Field.SelectRequirePlayerControlled, own.SelectRequirePlayerControlled, actual.SelectRequirePlayerControlled, v => own.SelectRequirePlayerControlled = v);
            Visit(Field.SelectRequireAwake, own.SelectRequireAwake, actual.SelectRequireAwake, v => own.SelectRequireAwake = v);
            Visit(Field.SelectRequireNotDowned, own.SelectRequireNotDowned, actual.SelectRequireNotDowned, v => own.SelectRequireNotDowned = v);
        }
        if (action.UsesEat)
        {
            Visit(Field.Phase, own.Phase, actual.Phase, v => own.Phase = v, Enum.GetValues<A.EatPhase>());
            Visit(Field.NutritionScope, own.NutritionScope, actual.NutritionScope,
                v => own.NutritionScope = v, Enum.GetValues<A.EatNutritionScope>());
            Visit(Field.DrugScope, own.DrugScope, actual.DrugScope,
                v => own.DrugScope = v, Enum.GetValues<A.EatDrugScope>());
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
        if (key == null || !HasTarget(target) || settings.RuntimeDomain is not { } runtime || !runtime.OwnsAction(key)
            || runtime.Explain(target.Kind.ToString(), target.DefName, target.Child)
                .FirstOrDefault(x => x.Action == key) is not { } action) return Rejected("UnavailableAction");
        if (command is A.ResetAction)
        {
            var address = new SettingsJournal.ActionAddress(target.Kind.ToString(), "",
                target.Kind == A.SettingsKind.Pawn ? "" : target.DefName,
                target.Kind == A.SettingsKind.Pawn ? target.DefName : "", target.Child, key);
            if (!persistence.CanReplace(k => k == address)) return Rejected("ProtectedOverrideContent");
            if (settings.actionTuning.RemoveAll(r => Matches(r, target, key)) == 0) return Unchanged;
        }
        else
        {
            BehaviorValues values;
            try { values = Own(target, key); }
            catch (ArgumentException) { return Rejected("InvalidPlayerOverride"); }
            var before = values.Copy();
            if (!VisitFields(target, action, values, null, command)) return Rejected("UnsupportedField");
            if (values.SameDisplayInputs(before)) return Unchanged;
            if (!settings.TryReplaceBehaviorOverride(target.Kind.ToString(), "", target.DefName, target.Child,
                    key, values, () => true, out string detail)) return Rejected(detail);
        }
        return PublishEdit((command as IFieldEdit)?.Field);
    }

    private A.SettingsResult PublishEdit(SettingsField? field = null)
    {
        persistence.QueueEdit(field);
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
        if (change.SourceId == null && settings.RuntimeDomain is { } runtime &&
            settings.ReadBinding(runtime, domain).Intent == BehaviorSourceIntent.Inherit)
            return Unchanged;
        return persistence.TryCommitBehaviorSource(domain, change.SourceId, out string detail) ? Committed(detail) : Rejected(detail);
    }

    private bool Applicable(UsBehaviorPresetDef preset, A.SettingsTarget target)
    {
        try
        {
            if (settings.RuntimeDomain is not { } runtime) return false;
            string id = UsPackageIdentity.Of(preset.modContentPack);
            // A template-only XML pack may have no audio or actions to register.
            if (runtime.OtherProduct(id)) return false;
            var entries = BehaviorPresetImporter.ValuesFor(preset, target.DefName, target.Child);
            return entries.Count != 0 && entries.Keys.All(runtime.OwnsAction);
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
            var keys = BehaviorPresetImporter.ValuesFor(preset, target.DefName, target.Child);
            if (!persistence.CanReplace(k => k.Family == "Pawn" && k.Namespace == "" && k.Object == "" &&
                k.Race == target.DefName && k.Child == target.Child && keys.ContainsKey(k.Action)))
                return Rejected("ProtectedOverrideContent");
            if (BehaviorPresetImporter.Import(preset, selected, settings).ActionsImported == 0) return Unchanged;
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { return Rejected("InvalidPlayerTemplate"); }
        return PublishEdit();
    }
}
