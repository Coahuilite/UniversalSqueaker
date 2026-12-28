using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UniversalSqueaker.Kernel;
using Verse;
using A = global::UniversalSqueaker;

namespace UniversalSqueaker;

// One lifetime across both presentations. Commands are always checked against the latest
// native catalog. The UI never supplies a replacement document or a live settings reference.
internal sealed partial class SettingsSession : A.IUsRuntimeSettings
{
    private readonly Guid token;
    private readonly GameSettings settings;
    private readonly GameSettingsPersistence persistence;
    private bool closed;

    internal SettingsSession(Guid token, GameSettings settings, GameSettingsPersistence persistence)
    {
        this.token = token;
        this.settings = settings;
        this.persistence = persistence;
    }

    private static A.SettingsResult Rejected(string reason) => new(A.SettingsOutcome.Rejected, reason);
    private static readonly A.SettingsResult Unchanged = new(A.SettingsOutcome.Unchanged);
    private static readonly A.SettingsResult Queued = new(A.SettingsOutcome.Queued);
    private A.SettingsResult Committed(string detail = "") => new(persistence.Owner.PublicationPending
        ? A.SettingsOutcome.CommittedPending : A.SettingsOutcome.Committed, detail);

    public A.SettingsSnapshot Read()
    {
        var owner = persistence.Owner;
        var save = owner.Writing ? A.SettingsSave.Saving : owner.State == SettingsSaveState.Failed ? A.SettingsSave.Failed
            : owner.Dirty ? A.SettingsSave.Dirty : owner.State == SettingsSaveState.Saved ? A.SettingsSave.Saved : A.SettingsSave.Idle;
        var output = new A.SettingsOutput(settings.globalVolumeFactor, settings.enabled,
            settings.activity, (A.SettingsDistance)settings.distancePreset, settings.distanceRange.min,
            settings.distanceRange.max, settings.scaleFrequencyWithTalking, settings.allowEasterEggSounds,
            settings.showMainMenuEntry, settings.showOptionsEntry, (A.SettingsLogging)settings.devLoggingMode)
            { MoveWholeWindow = settings.moveWholeWindow };
        return new A.SettingsSnapshot(!closed && persistence.WindowWritable, output, Domains(), save,
            owner.PublicationPending, save == A.SettingsSave.Failed ? owner.Failure : "")
        {
            PawnDefinitions = PawnDefinitions(), HasPendingEdits = HasPendingEdits
        };
    }

    public A.SettingsResult Execute(A.SettingsCommand command)
    {
        if (closed || !GameRuntime.IsOwnerThread || persistence.Owner.Writing) return Rejected("SettingsWriterBusy");
        if (!persistence.WindowWritable) return Rejected("ConfigurationUnreadable");
        if (command is A.RetrySave)
        {
            if (!persistence.Owner.Dirty && !persistence.Owner.PublicationPending) return Unchanged;
            persistence.Retry();
            if (persistence.Owner.State == SettingsSaveState.Failed) return Rejected(persistence.Owner.Failure);
            return persistence.Owner.Dirty ? Queued : Committed();
        }

        // Only the basic projection still agrees with the file after carrying
        // an external subtree. Do not publish a draft the writer cannot save.
        if (persistence.AdvancedEditsNeedReload && command is not (A.SetVolume or A.SetPack
            or A.RemoveMissingPack or A.ForgetUnloadedAssignment or A.SetSwitch { Key: A.SettingsSwitch.Enabled }))
            return Rejected("ConfigDocumentChangedSinceLoad");

        // Persist-first changes never enter the debounce journal.
        if (command is A.SetSource source) return ChangeSource(source);
        var before = persistence.Owner.Generation;
        var result = Unchanged;
        persistence.EditFromWindow(token, () => result = Edit(command));
        return persistence.Owner.Generation != before ? Queued : result;
    }

    private A.SettingsResult Edit(A.SettingsCommand command)
    {
        switch (command)
        {
            case A.SetPack change: return Assign(change);
            case A.RemoveMissingPack remove: return RemoveMissing(remove);
            case A.ForgetUnloadedAssignment forget: return ForgetUnloaded(forget);
            case A.SetVolume volume when float.IsFinite(volume.Value): settings.SetGlobalVolume(volume.Value); break;
            case A.SetActivity activity when double.IsFinite(activity.Value) && activity.Value > 0:
                settings.SetActivity(activity.Value); break;
            case A.SetDistancePreset preset when Enum.IsDefined(preset.Value) && preset.Value != A.SettingsDistance.Custom:
                settings.SetDistancePreset((SqueakDistancePreset)preset.Value); break;
            case A.SetDistanceRange range when float.IsFinite(range.Start) && float.IsFinite(range.End):
                settings.SetDistanceRange(range.Start, range.End); break;
            case A.SetSwitch { Key: A.SettingsSwitch.Talking } s: settings.SetTalkingScaling(s.Value); break;
            case A.SetSwitch { Key: A.SettingsSwitch.EasterEggs } s: settings.SetAllowEasterEggSounds(s.Value); break;
            case A.SetSwitch { Key: A.SettingsSwitch.Enabled } s: settings.SetEnabled(s.Value); break;
            case A.SetSwitch { Key: A.SettingsSwitch.MainMenu } s: settings.SetMainMenuEntry(s.Value); break;
            case A.SetSwitch { Key: A.SettingsSwitch.Options } s: settings.SetOptionsEntry(s.Value); break;
            case A.SetSwitch { Key: A.SettingsSwitch.MoveWholeWindow } s: settings.SetMoveWholeWindow(s.Value); break;
            case A.SetLogging logging when Enum.IsDefined(logging.Value):
                settings.SetDevLoggingMode((SqueakDevLoggingMode)logging.Value); break;
            case A.ResetSettings reset when Enum.IsDefined(reset.Area):
                if (reset.Area == A.SettingsReset.All)
                {
                    if (!persistence.CanReplace()) return Rejected("ProtectedSettingsContent");
                    settings.ResetAllSettings();
                }
                else settings.ResetNormalArea((SqueakNormalResetArea)reset.Area);
                break;
            case A.ImportPreset import: return Import(import);
            default: return Tune(command);
        }
        return Unchanged;
    }

    public bool HasPendingEdits => !closed && persistence.HasPendingEdits(token);

    // Flush only this window's outstanding decision. A host may still refuse
    // removal after the flush, so the editor stays live until actual Closed.
    public string? PrepareClose(A.SettingsClose intent)
    {
        if (closed || !GameRuntime.IsOwnerThread || !Enum.IsDefined(intent)) return "InvalidSettingsClose";
        if (!HasPendingEdits) return null;
        bool ready = intent == A.SettingsClose.Discard
            ? persistence.TryDiscardWindow(token, out var detail)
            : persistence.TryCommitForClose(token, intent == A.SettingsClose.Retry, out detail);
        return ready ? null : detail;
    }

    public A.SettingsCloseResult Close(A.SettingsClose intent)
    {
        string? failure = closed ? null : PrepareClose(intent);
        closed = failure == null;
        return new(closed, persistence.Owner.PublicationPending, failure ?? "");
    }

    private (object? Definitions, object? Language, bool Biotech) definitionKey;
    private IReadOnlyList<A.SettingsDefinition> definitions = Array.Empty<A.SettingsDefinition>();

    // Keep the definition index out of Domains(): its membership is used to authorize
    // edits. Re-read localized labels after a language change, not on every repaint.
    private IReadOnlyList<A.SettingsDefinition> PawnDefinitions()
    {
        var directory = RaceDefinitionCatalog.Current;
        var key = (directory, LanguageDatabase.activeLanguage, ModsConfig.BiotechActive);
        if (definitionKey == key) return definitions;

        static string Label(Def? def, string fallback) =>
            string.IsNullOrWhiteSpace(def?.label) ? fallback : def.LabelCap.ToString();

        var rows = new List<A.SettingsDefinition>();
        foreach (var race in directory.Races)
        {
            if (!race.IsHumanlike && !race.IsHuman) continue;
            rows.Add(new(race.DefName, Label(DefDatabase<ThingDef>.GetNamedSilentFail(race.DefName), race.DefName),
                race.SourcePackageName, race.SourcePackageId, false, race.IsHuman, race.IsHar));
        }
        if (ModsConfig.BiotechActive)
            foreach (var xeno in directory.Xenotypes)
            {
                var def = DefDatabase<XenotypeDef>.GetNamedSilentFail(xeno.DefName);
                directory.XenotypeGroups.TryGetValue(xeno.DefName, out var group);
                rows.Add(new(xeno.DefName, Label(def, xeno.DefName), xeno.SourcePackageName, xeno.SourcePackageId,
                    true, RaceGroup: group, IsBaseliner: def != null && ReferenceEquals(def, XenotypeDefOf.Baseliner)));
            }
        definitions = rows.AsReadOnly();
        definitionKey = key;
        return definitions;
    }

    private (ProductCatalog? Product, object? Directory, object? Catalog, object? Language, long Generation,
        bool Biotech, bool Writable) projected;
    private IReadOnlyList<A.SettingsDomain> domains = Array.Empty<A.SettingsDomain>();

    private static A.SettingsTarget Target(VoicePackInfo pack) => pack.scope switch
    {
        SqueakVoicePackScope.Thing => new(A.SettingsKind.Thing, pack.targetDefName),
        SqueakVoicePackScope.WorldObject => new(A.SettingsKind.WorldObject, pack.targetDefName),
        _ => new(A.SettingsKind.Pawn, pack.raceDefName, pack.targetDefName)
    };

    private static A.SettingsTarget Target(AudioDomain domain) => new(domain.Family switch
    {
        AudioDomainFamily.Thing => A.SettingsKind.Thing,
        AudioDomainFamily.WorldObject => A.SettingsKind.WorldObject,
        _ => A.SettingsKind.Pawn
    }, domain.ResponseTarget, domain.Xenotype?.DefName ?? "");

    private static BehaviorDomain Domain(A.SettingsTarget target)
        => new(target.Kind.ToString(), "", target.DefName, target.Child);

    private IReadOnlyList<A.SettingsDomain> Domains()
    {
        if (settings.RuntimeDomain is not { } runtime) return Array.Empty<A.SettingsDomain>();
        var catalog = SqueakXenotypeCatalog.Current;
        // Selection checkmarks belong to the editor's generation, not the last successful
        // publication. During a repair a second click must edit the actual pending selection.
        var key = (runtime, VoicePackDirectory.Directory, catalog, LanguageDatabase.activeLanguage,
            persistence.Owner.Generation, ModsConfig.BiotechActive, persistence.WindowWritable);
        if (projected == key) return domains;
        var packs = VoicePackDirectory.ForAssignments(catalog)
            .Where(p => p.TryGetPackKey(out var id) && runtime.OwnsPack(id)).ToLookup(Target);
        var selections = new Dictionary<A.SettingsTarget, List<string>>();
        foreach (var row in settings.voicePackSelections)
            if (row.TryDomain(out var id))
                selections[Target(id)] = row.enabledPackKeys.Where(k => HostPackSelection.Visible(runtime, k)).ToList();
        var targets = new HashSet<A.SettingsTarget>(packs.Select(g => g.Key));
        // An empty preference survives a missing mod but cannot create an orphan assignment.
        targets.UnionWith(selections.Where(x => x.Value.Count != 0).Select(x => x.Key));
        // Removing the last child pack leaves its tuning in force for race audio.
        // Keep that exact address reachable without promoting browse-only definitions.
        if (ModsConfig.BiotechActive)
        {
            foreach (var domain in settings.CaptureBehaviorConfiguration().ConfiguredXenotypes)
            {
                var child = Target(domain);
                if (targets.Contains(child) || !catalog.XenotypeByDefName.ContainsKey(child.Child)) continue;
                if (runtime.OwnsTarget("Pawn", "", child.DefName, child.Child)) targets.Add(child);
            }
        }
        foreach (var child in targets.Where(x => x.Child.Length != 0).ToArray()) targets.Add(child with { Child = "" });

        var rows = new List<A.SettingsDomain>(targets.Count);
        foreach (var target in targets.OrderBy(t => t.Kind).ThenBy(t => t.DefName, StringComparer.Ordinal)
                     .ThenBy(t => t.Child, StringComparer.Ordinal))
        {
            selections.TryGetValue(target, out var selected);
            rows.Add(Project(target, packs[target], selected));
        }
        domains = rows.AsReadOnly();
        projected = key;
        return domains;
    }

    private static Def? DefinitionFor(A.SettingsTarget target) => target.Kind == A.SettingsKind.WorldObject
        ? DefDatabase<WorldObjectDef>.GetNamedSilentFail(target.DefName)
        : DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName);

    // A catalog refresh can hide an otherwise loaded pack or xenotype. Only
    // the definition databases establish that the saved target is absent.
    private static bool Unloaded(A.SettingsTarget target, Def? definition) =>
        target.Child.Length == 0 ? definition == null : ModsConfig.BiotechActive &&
            (definition == null || DefDatabase<XenotypeDef>.GetNamedSilentFail(target.Child) == null);

    private A.SettingsDomain Project(A.SettingsTarget target, IEnumerable<VoicePackInfo> candidates, List<string>? keys)
    {
        Def? definition = DefinitionFor(target);
        bool loaded = definition?.defName == target.DefName && definition switch
        {
            ThingDef pawn when target.Kind == A.SettingsKind.Pawn => IsRace(pawn),
            ThingDef thing => thing.category != ThingCategory.Pawn && thing.thingClass != null &&
                typeof(Thing).IsAssignableFrom(thing.thingClass) && !typeof(Pawn).IsAssignableFrom(thing.thingClass),
            WorldObjectDef world => world.worldObjectClass != null && typeof(WorldObject).IsAssignableFrom(world.worldObjectClass),
            _ => false
        };
        string label = definition?.LabelCap.ToString() ?? target.DefName;
        bool dormant = target.Child.Length != 0 && !ModsConfig.BiotechActive;
        if (target.Child.Length != 0)
        {
            loaded &= SqueakXenotypeCatalog.Current.XenotypeByDefName.TryGetValue(target.Child, out var child);
            loaded &= !dormant;
            label += " / " + (child?.LabelCap.ToString() ?? target.Child);
        }
        bool available = loaded && (target.Kind == A.SettingsKind.Pawn || candidates.Any())
            && settings.RuntimeDomain?.OwnsTarget(target.Kind.ToString(), "", target.DefName, target.Child) == true;
        var packs = new List<A.SettingsPack>();
        var missing = new HashSet<string>(keys ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        foreach (var pack in candidates)
        {
            if (!pack.TryGetPackKey(out var id)) continue;
            var source = pack.modContentPack;
            packs.Add(new(id, string.IsNullOrWhiteSpace(pack.LabelCap) ? pack.defName : pack.LabelCap,
                missing.Remove(id), available, source?.ModMetaData?.AuthorsString ?? "", source?.Name ?? "",
                pack.HasBoundSounds) { Recommendation = settings.RuntimeDomain?.FindPack(id)?.RecommendedBehaviorSource });
        }
        // A dormant or absent target cannot establish that its selection is stale.
        // Also retain admitted packs hidden by a duplicate key or a failed catalog refresh.
        foreach (string id in missing)
        {
            bool absent = loaded && !VoicePackDirectory.Directory.Any(p =>
                Target(p) == target && p.TryGetPackKey(out var key) && key == id);
            packs.Add(new(id, id, true, false, Missing: absent));
        }
        string status = (dormant ? "US.B.Dormant" : !loaded ? "US.B.Unavailable"
            : packs.Any(p => p.Missing) ? "US.B.Orphan" : missing.Count != 0 ? "US.Basic.Missing"
            : packs.Count > 0 && packs.All(p => !p.HasBoundSounds)
                ? "US.Panel.NoBoundEntries" : "US.Basic.Available").Translate().ToString();
        if (keys == null || keys.Count == 0) status += " · " + "US.Basic.NoSelection".Translate();
        status += " · " + (settings.enabled ? "US.B.SwitchOn" : "US.B.SwitchOff").Translate();
        return new(target, label, status, available && persistence.WindowWritable, packs.AsReadOnly())
        {
            TargetUnloaded = !loaded && Unloaded(target, definition),
            Dormant = dormant
        };
    }

    private static bool IsRace(ThingDef def) => def.category == ThingCategory.Pawn && def.race != null && def.thingClass != null
        && typeof(Pawn).IsAssignableFrom(def.thingClass);

    private A.SettingsResult Assign(A.SetPack change)
    {
        var row = Domains().FirstOrDefault(r => r.Target == change.Target && r.Editable);
        var pack = row?.Packs.FirstOrDefault(p => p.Key == change.Key && p.Available);
        if (pack == null || settings.RuntimeDomain?.OwnsPack(pack.Key) != true) return Rejected("UnavailablePack");
        if (pack.Selected == change.Enabled) return Unchanged;
        return Select(change.Target, pack.Key, change.Enabled);
    }

    private A.SettingsResult RemoveMissing(A.RemoveMissingPack remove)
    {
        var row = Domains().FirstOrDefault(r => r.Target == remove.Target);
        if (row == null || !row.Packs.Any(p => p.Key == remove.Key && p.Selected && p.Missing))
            return Rejected("NotMissingPack");
        return Select(remove.Target, remove.Key, false, forgetIfEmpty: true);
    }

    private A.SettingsResult ForgetUnloaded(A.ForgetUnloadedAssignment forget)
    {
        var row = Domains().FirstOrDefault(r => r.Target == forget.Target);
        if (row is not { TargetUnloaded: true } || !row.Packs.Any(p => p.Key == forget.Key && p.Selected)
            || !Unloaded(row.Target, DefinitionFor(row.Target)))
            return Rejected("NotUnloadedAssignment");
        // Select also checks that the exact key still belongs to this saved domain.
        return Select(row.Target, forget.Key, false, forgetIfEmpty: true);
    }

    private A.SettingsResult Select(A.SettingsTarget target, string key, bool enabled, bool forgetIfEmpty = false)
    {
        var domain = Domain(target).Identity;
        var rows = settings.voicePackSelections.Where(r => r.TryDomain(out var id) && id == domain).ToArray();
        var keys = rows.LastOrDefault()?.enabledPackKeys.ToList() ?? new List<string>();
        if (enabled) keys.Add(key);
        else if (keys.RemoveAll(id => id == key) == 0) return Unchanged;
        bool forget = forgetIfEmpty && keys.Count == 0;
        if ((forget || rows.Length > 1) && rows.Any(r => !persistence.CanReplace(selection: r)))
            return Rejected("ProtectedSelectionContent");
        settings.SetSelection(domain, forget ? null : keys);
        return Unchanged;
    }
}
