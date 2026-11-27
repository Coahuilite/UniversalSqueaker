#if US_FULL_PREVIEW
using System;
using System.Collections.Generic;
using System.Linq;
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>Complete page author state. Local settings and the production Core behavior fold only;
/// Sample pack selection and fallback deltas are instance-local; no persistence or runtime publication.</summary>
public sealed class UsSettingsPreviewSource : IUsKernelSettingsSource, IUsSettingsHostServices, IUsActivitySettingsSource
{
    public const string Identity = "us/settings-author-v2; memory-only; sample us.sang on human and human/sanguophage; sample fallback inventory; no runtime publication";
    private readonly UsOfflineBehaviorSource behavior;
    private const string SamplePack = "us.sang";
    private static readonly UsRaceIdentity Human = new("human", "Human", UsRaceSourceKind.Core,
        "core", "Core", false, UsRaceLifeKind.Humanlike, isHuman: true);
    private static readonly UsRaceIdentity OtherRace = new("author.preview.pawn", "Workbench Pawn", UsRaceSourceKind.ThirdParty,
        "us.offline.sample", "US author sample", false, UsRaceLifeKind.Humanlike);
    private readonly HashSet<string> selected = new(StringComparer.Ordinal) { "sanguophage" };
    private static readonly string[] RegularMappings = { CoreActions.Select, CoreActions.Work };
    private static readonly string[] PackFallbackMappings = { CoreActions.Call };
    // These are explicitly offline sample sound keys, not a claim about the loaded Core inventory.
    private static readonly UsBrowseItem[] SampleSounds = {
        new("AuthorPreview_ToneA", "Sample tone A", "core", "Core (sample)"),
        new("AuthorPreview_ToneB", "Sample tone B", "core", "Core (sample)")
    };
    private static readonly FallbackProfile HumanDefault = new(new RaceKey(Human.DefName), 1,
        new Dictionary<string, string>(StringComparer.Ordinal) {
            [CoreActions.Select] = SampleSounds[0].Value,
            [CoreActions.Work] = SampleSounds[1].Value
        });
    // Key presence is a player table (even when its delta is empty). A nullable entry answer means
    // remove the key; an empty string is the explicit silence marker, exactly as the Core fold.
    private readonly Dictionary<string, FallbackDelta> playerTables = new(StringComparer.Ordinal);
    private static FallbackProfile? MaintainerFor(string race) => race == Human.DefName ? HumanDefault : null;
    private bool HasTable(string race) => MaintainerFor(race) != null || playerTables.ContainsKey(race);
    private FallbackProfile ResolvedTable(string race)
    {
        var source = MaintainerFor(race) ?? new FallbackProfile(new RaceKey(race), 1,
            new Dictionary<string, string>(StringComparer.Ordinal));
        return playerTables.TryGetValue(race, out var delta) ? FallbackProfileOperations.Merge(source, delta) : source;
    }

    private UsRosterTarget[] Targets()
    {
        UsRosterTarget Target(SqueakVoicePackScope scope, string child, string label)
        {
            bool enabled = selected.Contains(child);
            var pack = new VoicePackRowView(SamplePack, "Sanguophage Voice Pack", "TestMod", "AuthorA", "def.sang", "full", "sang", enabled);
            var domain = new VoicePackDomainView(scope, Human.DefName, child, label, "Core", SqueakVoicePackDomainState.Available,
                false, false, false, enabled ? 1 : 0, 1, 0, enabled ? new[] { SamplePack } : Array.Empty<string>(), new[] { pack }, Human.Label);
            string rosterLabel = child == "" ? label : label + " (" + Human.Label + ")";
            return new UsRosterTarget(Human.DefName, child, rosterLabel, "core", "Core", Human, domain);
        }
        var emptyDomain = new VoicePackDomainView(SqueakVoicePackScope.Race, OtherRace.DefName, "", OtherRace.Label,
            OtherRace.SourcePackageName, SqueakVoicePackDomainState.Available, false, false, false, 0, 0, 0,
            Array.Empty<string>(), Array.Empty<VoicePackRowView>(), OtherRace.Label);
        return new[] { Target(SqueakVoicePackScope.Race, "", "Human"), Target(SqueakVoicePackScope.Xenotype, "sanguophage", "Sanguophage"),
            new UsRosterTarget(OtherRace.DefName, "", OtherRace.Label, OtherRace.SourcePackageId, OtherRace.SourcePackageName, OtherRace, emptyDomain) };
    }

    private void RequireTarget(SqueakVoicePackScope scope, string race, string child)
    {
        if (!Targets().Any(target => target.Domain.Scope == scope && target.Race == race && target.Xeno == child))
            throw new ArgumentException("Unknown sample target.");
    }
    private readonly IUiTranslation translation;
    private readonly Action<string, string, string, Action>? confirm;
    private readonly bool requireNativeConfirmation;
    private UiHost? host;
    private UiTheme? chrome;
    private VoicePacksViewState? view;
    private int revision = -1;
    private UsBehaviorPageView? behaviorView;
    private SqueakVoicePackMode mode = SqueakVoicePackMode.Fallback;
    private SqueakDistancePreset distancePreset = SqueakDistancePreset.Balanced;
    private float volume = 1, start = 15, end = 50;
    private bool talking = true, indicator = true, eggs = true, localize = true;
    private SqueakDevLoggingMode logging = SqueakDevLoggingMode.Auto;
    private EatPhase eatPhase = EatPhase.WholeProcess;
    private EatNutritionScope nutrition = EatNutritionScope.Any;
    private EatDrugScope drug = EatDrugScope.Any;
    private bool? controlled, awake, notDowned;
    private string swatch = UsSwatches.DefaultId;
    public UsSettingsPreviewSource(IUiTranslation translation, Action<string, string, string, Action>? confirm = null,
        bool requireNativeConfirmation = false)
    {
        this.translation = translation ?? throw new ArgumentNullException(nameof(translation));
        this.confirm = confirm;
        this.requireNativeConfirmation = requireNativeConfirmation;
        var definitions = new DefinitionCatalog(720, 216, fullDevCandidate: true);
        definitions.Publish();
        behavior = new UsOfflineBehaviorSource(definitions, translation, Targets(), confirm: confirm,
            openOutput: () => UsKernelSettingsHost.NavigateBehaviorOutput(ViewState));
        ViewState.Page = "Voices"; ViewState.ActiveTab = "Packs"; ViewState.ActiveSectionKey = "packs-results";
    }
    public VoicePacksPageState ViewState => behavior.ViewState;
    public void Attach(UiHost value)
    {
        if (host != null) throw new InvalidOperationException("Use one author source per Host.");
        host = value; behavior.Attach(value);
    }
    internal void AttachChromeTheme(UiTheme value) => chrome = value;
    internal void SetContentLayout(bool wide)
    {
        if (ViewState.WideLayout == wide) return;
        ViewState.WideLayout = wide;
        Changed();
    }
    private void Changed() { view = null; }
    public VoicePacksViewState BuildView()
    {
        var current = behavior.ReadView();
        int clock = host?.Session.ContentRevision ?? 0;
        if (view != null && clock == revision && ReferenceEquals(current, behaviorView)) return view;
        revision = clock; behaviorView = current;
        var roster = Targets();
        var pairs = roster.SelectMany(target => target.Domain.Packs.Select(pack =>
            new PackCardSourceRow(pack.Key, pack.Label, pack.DefName, pack.ModName, pack.Author,
                pack.Coverage, target.Domain.Scope, target.Race, target.Xeno, target.Label, pack.IsSelected,
                false, false, false, false))).ToArray();
        var cards = PackCardProjection.Build(pairs, "", default, "", "", default, ViewState.PackCardsExpanded);
        ViewState.PackTotal = 1;
        ViewState.PackSelected = selected.Count == 0 ? 0 : 1;
        var selectedDomain = ViewState.DomainSelectionCanceled ? null : roster.FirstOrDefault(target =>
            target.Domain.Scope == ViewState.SelectedScope && target.Race == ViewState.SelectedRaceDefName
            && target.Xeno == ViewState.SelectedTargetName);
        // Same presentation split as the real fallback projection: all tables/candidates; entry
        // facts only for the explicitly selected live table. Never silently reselect after cancel.
        var races = Directory.Races.Where(race => HasTable(race.DefName))
            .Select(race => new FallbackRaceView(race.DefName, race.Label, MaintainerFor(race.DefName) == null,
                ResolvedTable(race.DefName).SoundKeys.Count)).OrderBy(race => race.Label, StringComparer.Ordinal).ToArray();
        string wanted = ViewState.FallbackSelectedRace;
        string table = !ViewState.FallbackTableCanceled && HasTable(wanted) ? wanted : "";
        var entries = new List<FallbackEntryView>();
        if (table != "")
        {
            var resolved = ResolvedTable(table);
            playerTables.TryGetValue(table, out var delta);
            foreach (string action in BuiltInActionKeys.All)
            {
                string sound = resolved.SoundKeys.TryGetValue(action, out var value) ? value : "";
                var item = SampleSounds.FirstOrDefault(x => x.Value == sound);
                int state = sound == "" ? FallbackEntryView.Unset
                    : item.Value == null ? FallbackEntryView.NoSound
                    : delta != null && delta.Overrides.ContainsKey(action) ? FallbackEntryView.PlayerOverride
                    : FallbackEntryView.Maintainer;
                entries.Add(new FallbackEntryView(action, translation.Translate(ActionPresentations.Get(action).DisplayKey),
                    sound, item.Label ?? sound, state));
            }
        }
        UsBrowseItem RaceItem(UsRaceIdentity race) => new(race.DefName, race.Label, race.SourcePackageId, race.SourcePackageName, race);
        ViewState.TableList = UsBrowseListView.Project(Directory.Races.Where(race => HasTable(race.DefName)).Select(RaceItem), ViewState.TableBrowse, true);
        ViewState.CandidateList = UsBrowseListView.Project(Directory.Races.Where(race => !HasTable(race.DefName)).Select(RaceItem), ViewState.CandidateBrowse, true);
        ViewState.SoundList = UsBrowseListView.Project(SampleSounds, ViewState.SoundBrowse, false);
        return view = new VoicePacksViewState(mode, eggs, distancePreset, talking, indicator, logging, localize,
            volume, start, end, true, Identity, Array.Empty<RaceLayerRowView>(), roster.Select(target => target.Domain).ToArray(),
            selectedDomain?.Domain, current.ActionScopes, ViewState.TuningLayer, ViewState.TuningRaceDefName, ViewState.TuningXenotypeDefName,
            Array.Empty<TuningDomainOptionView>(), Array.Empty<BaselinePresetView>(), Identity, "Unknown", false,
            Array.Empty<string>(), ViewState.RaceFilter, ViewState.XenotypeFilter,
            Array.Empty<FilterOptionView>(), Array.Empty<FilterOptionView>(), eatPhase, nutrition, drug,
            packCards: cards, packNoPacks: false, tuningArea: ViewState.TuningArea,
            fallbackRaces: races, fallbackSelectedRace: table, fallbackEntries: entries,
            fallbackSoundOptions: ViewState.SoundList.Rows.Select(x => new FilterOptionView(x.Label + "  " + x.Value, x.Value)).ToArray(),
            fallbackCandidateOptions: ViewState.CandidateList.Rows.Select(x => new FilterOptionView(x.Label + "  " + x.Value, x.Value)).ToArray(),
            fallbackStatusKey: ViewState.FallbackStatusKey, selectRequirePlayerControlled: controlled, selectRequireAwake: awake,
            selectRequireNotDowned: notDowned) { Roster = roster, AllPackCards = cards };
    }
    public string SectionHelpRef(string section) => "us/" + section;
    public string BuildIdentity => Identity;
    public string SaveStatus => "Unknown";
    public bool SaveStatusVisible => false;
    public bool IsDirty => false;
    public string LayoutDiagnosisStatus => "Unsupported";
    public string LayoutReportStatus => "Unsupported";
    public bool LayoutCaptureOn => false;
    public bool LayoutOutlineOn => false;
    public void SetLayoutCapture(bool value) => throw new NotSupportedException(LayoutDiagnosisStatus);
    public void SetLayoutOutline(bool value) => throw new NotSupportedException(LayoutDiagnosisStatus);
    public void RequestLayoutReport() => throw new NotSupportedException(LayoutReportStatus);
    public void OpenDeveloperPanel() => throw new NotSupportedException("Native developer panel unavailable.");
    public string ResponseExplanation => Identity;
    public bool CanEnterRemix => !requireNativeConfirmation;
    public void SetMode(SqueakVoicePackMode value)
    {
        if (value == SqueakVoicePackMode.Remix && !CanEnterRemix)
            throw new NotSupportedException("Entering Remix requires the real window's two-step confirmation flow.");
        mode = value; Changed();
    }
    public void SetGlobalVolume(float value) { volume = Math.Clamp(value, 0, 1); Changed(); }
    public double Activity { get; private set; } = 1;
    public void SetActivity(double value) { Activity = value; Changed(); }
    public void SetDistancePreset(SqueakDistancePreset value)
    {
        if (value == SqueakDistancePreset.Custom || !Enum.IsDefined(value)) return;
        distancePreset = value; start = 15;
        end = value == SqueakDistancePreset.Conservative ? 65 : value == SqueakDistancePreset.Strong ? 40 : 50;
        Changed();
    }
    public void SetDistanceRange(float min, float max)
    { AttenuationMath.SanitizeRange(ref min, ref max); start = min; end = max; distancePreset = SqueakDistancePreset.Custom; Changed(); }
    public void SetTalkingScaling(bool value) { talking = value; Changed(); }
    public void SetCameraIndicator(bool value) { indicator = value; Changed(); }
    public void SetEasterEggs(bool value) { eggs = value; Changed(); }
    public void SetDevLoggingMode(SqueakDevLoggingMode value) { logging = value; Changed(); }
    public void SetLocalizeDebugActions(bool value) { localize = value; Changed(); }
    public void SetEatParameter(string key, string value)
    {
        if (key == "phase") eatPhase = value == "" ? EatPhase.WholeProcess : Enum.Parse<EatPhase>(value);
        else if (key == "nutritionScope") nutrition = value == "" ? EatNutritionScope.Any : Enum.Parse<EatNutritionScope>(value);
        else if (key == "drugScope") drug = value == "" ? EatDrugScope.Any : Enum.Parse<EatDrugScope>(value);
        else throw new ArgumentException("Unknown Eat field.", nameof(key));
        Changed();
    }
    public void SetSelectParameter(string key, string value)
    {
        bool? flag = value == "" ? null : bool.Parse(value);
        if (key == "playerControlled") controlled = flag;
        else if (key == "awake") awake = flag;
        else if (key == "notDowned") notDowned = flag;
        else throw new ArgumentException("Unknown Select field.", nameof(key));
        Changed();
    }
    public void SetActiveTab(string tab) { ViewState.ActiveTab = tab; }
    public void ScrollToSection(string section) { ViewState.ActiveSectionKey = section; }
    public void SetHelpPanelOpen(bool open) { ViewState.HelpPanelOpen = open; }
    public bool CanCancelDomainSelection() => ViewState.SelectedRaceDefName != "";
    public void CancelDomainSelection() { ViewState.SelectedRaceDefName = ViewState.SelectedTargetName = ""; ViewState.DomainSelectionCanceled = true; Changed(); }
    public void TogglePackCard(string key) { if (!ViewState.PackCardsExpanded.Remove(key)) ViewState.PackCardsExpanded.Add(key); }
    public bool CanCancelPackResults() => ViewState.PackCardsExpanded.Count != 0;
    public void CancelPackResults() => ViewState.PackCardsExpanded.Clear();
    public bool CanCancelTuningTarget() => ViewState.TuningSelectedAction != "";
    public void CancelTuningTarget() => behavior.SetTuningSelectedAction("");
    public void SetTuningLayer(int layer) => behavior.SetTuningLayer(layer);
    public void SetTuningDomain(string race, string child) => behavior.SetTuningDomain(race, child);
    public void SelectDomain(SqueakVoicePackScope scope, string race, string child)
    {
        RequireTarget(scope, race, child);
        ViewState.SelectedScope = scope; ViewState.SelectedRaceDefName = race; ViewState.SelectedTargetName = child;
        ViewState.DomainSelectionCanceled = false; Changed();
    }
    public void SetDomainFilter(SqueakDomainFilterKind kind, bool flag)
        => ViewState.DomainFilter = new UiDomainFilter(kind == SqueakDomainFilterKind.EnabledOnly ? flag : ViewState.DomainFilter.EnabledOnly,
            kind == SqueakDomainFilterKind.ConflictOnly ? flag : ViewState.DomainFilter.ConflictOnly,
            kind == SqueakDomainFilterKind.OrphanOnly ? flag : ViewState.DomainFilter.OrphanOnly);
    public void SetPackFilter(string author) => ViewState.PackFilter = new UiPackFilter(author);
    public void SetRaceFilter(string value) => ViewState.RaceFilter = value;
    public void SetXenotypeFilter(string value) => ViewState.XenotypeFilter = value;
    public void SetSearchText(string value) => ViewState.SearchText = value;
    public SqueakResetOutcome ResetAllSettings() => throw new NotSupportedException("No persisted settings to restore in this author sample.");
    public SqueakResetOutcome ResetDistanceDefaults() => throw new NotSupportedException("No persisted settings to restore in this author sample.");
    public SqueakResetOutcome ResetNormalArea(SqueakNormalResetArea area) => throw new NotSupportedException("No persisted settings to restore in this author sample.");
    public SqueakResetOutcome ResetActionTuningRow(string action) => behavior.ResetActionTuningRow(action);
    public bool CanResetTuningArea() => behavior.CanResetTuningArea();
    public SqueakResetOutcome ResetActionTuningArea() => behavior.ResetActionTuningArea();
    public void EndAffectedEdit(Func<string, bool> affected) => behavior.EndAffectedEdit(affected);
    public void SetActionScope(string action, BehaviorScope? scope) => behavior.SetActionScope(action, scope);
    public void ResetActionToPreset(string action) => behavior.ResetActionToPreset(action);
    public void SetTuningArea(int area) => ViewState.TuningArea = area;
    public void SetTuningSelectedAction(string action) => behavior.SetTuningSelectedAction(action);
    public void SetFallbackSelection(string? race, string? action)
    { VoicePacksPageModel.SetFallbackSelection(ViewState, race, action); Changed(); }
    public void SetFallbackQueries(string? sound, string? race)
    {
        if (sound != null) ViewState.FallbackSoundQuery = sound;
        if (race != null) ViewState.FallbackNewRaceQuery = race;
        ViewState.TuningContextActive = true; Changed();
    }
    public void SetFallbackEntry(string action, string? sound)
    {
        string race = ViewState.FallbackSelectedRace;
        if (ViewState.FallbackTableCanceled || !HasTable(race) || !BuiltInActionKeys.Contains(action)
            || sound != null && sound != "" && !SampleSounds.Any(item => item.Value == sound)) return;
        var overrides = playerTables.TryGetValue(race, out var delta)
            ? new Dictionary<string, string>(delta.Overrides, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        if (sound == null) overrides.Remove(action); else overrides[action] = sound;
        playerTables[race] = new FallbackDelta(overrides);
        ViewState.TuningContextActive = true;
        // Never report a persisted save or a runtime adoption for the author sample.
        ViewState.FallbackStatusKey = ""; Changed();
    }
    public void CreateFallbackTable(string race)
    {
        if (HasTable(race) || !Directory.Races.Any(x => x.DefName == race)) return;
        playerTables.Add(race, new FallbackDelta(new Dictionary<string, string>(StringComparer.Ordinal)));
        ViewState.PendingFallbackRace = "";
        SetFallbackSelection(race, "");
    }
    public void RestoreFallbackDefault()
    {
        string race = ViewState.FallbackSelectedRace;
        if (!HasTable(race) || ViewState.FallbackTableCanceled) return;
        if (MaintainerFor(race) != null)
        {
            playerTables.Remove(race);
            ViewState.FallbackStatusKey = "";
        }
        else ViewState.FallbackStatusKey = "US.VF1.Status.NoMaintainerData";
        Changed();
    }
    public void DeleteFallbackTable(string race)
    {
        if (MaintainerFor(race) != null) ViewState.FallbackStatusKey = "US.VF1.Status.DeleteRefusedMaintainer";
        else if (playerTables.Remove(race)) ViewState.FallbackStatusKey = "";
        Changed();
    }
    public void ToggleBaselinePreset(string preset) => throw NoCatalog();
    public void ToggleBaselineRace(string preset, string race, bool selected) => throw NoCatalog();
    public void ToggleBaselineXenotype(string preset, string race, string child, bool selected) => throw NoCatalog();
    public void ImportBaselinePreset(string preset) => throw NoCatalog();
    public void ToggleVoicePack(SqueakVoicePackScope scope, string race, string child, string pack, bool enabled)
    {
        RequireTarget(scope, race, child);
        if (race != Human.DefName || pack != SamplePack) throw new ArgumentException("Unknown sample pack target.", nameof(pack));
        if (enabled) selected.Add(child); else selected.Remove(child);
        Changed();
    }
    public void ForgetUnavailable(SqueakVoicePackScope scope, string race, string child) => throw NoCatalog();
    public void SetIntroOpen(bool open) => ViewState.IntroOpen = open;
    public void ToggleIntro() => ViewState.IntroOpen = !ViewState.IntroOpen;
    public string OpenRaceTarget(string race) => throw NoCatalog();
    public string OpenXenotypeTarget(string child) => throw NoCatalog();
    public void QuickEnableRacePack(SqueakVoicePackScope scope, string race, string child, string pack)
        => ToggleVoicePack(scope, race, child, pack, true);
    public string UiSwatchId => swatch;
    public void SetUiSwatch(string id)
    {
        swatch = UsSwatches.Resolve(id).Id;
        if (host != null) UsTheme.ApplyToLive(host.StyleResolver.Baseline, swatch);
        if (chrome != null) UsTheme.ApplyToLive(chrome, swatch);
    }
    public UsDefinitionSnapshot Directory { get; } = new(new[] { Human, OtherRace }, new[] {
        new UsXenotypeIdentity("sanguophage", "Sanguophage", UsRaceSourceKind.Core, "core", "Core") });
    public string PolicyStatus => "AuthorPreview";
    public IUsBehaviorPageSource Behavior => behavior;
    public string RowDiagnostic => "";
    public bool PublicationPending => false;
    public bool CanRestoreSettings => false;
    public UsConfiguredSupply? ConfiguredSupply(UsRosterTarget? target)
    {
        if (target == null || target.Loose) return null;
        var rows = BuildView().Roster.Where(row => row.Race == target.Race).ToArray();
        var exact = rows.Where(row => row.Xeno == target.Xeno);
        var race = rows.Where(row => row.Xeno == "");
        IEnumerable<UsConfiguredSupplyPack> Supply(IEnumerable<UsRosterTarget> domains, string[] mappings)
            => domains.SelectMany(row => row.Domain.Packs.Select(pack => new UsConfiguredSupplyPack(pack.Key, pack.IsSelected, mappings)));
        var table = BuildView().FallbackRaces.Where(row => row.DefName == target.Race).ToArray();
        return new UsConfiguredSupply(Supply(exact, RegularMappings), Supply(race, RegularMappings),
            Supply(exact, PackFallbackMappings), mode, table.Length != 0, table.Length != 0 ? table[0].SoundCount : 0);
    }
    public string ConfiguredPath(UsRosterTarget? target, IUiTranslation t)
    {
        if (target == null) return "";
        string T(string key) => t.Translate("US.B." + key);
        if (target.Loose) return T("Loose");
        var supply = ConfiguredSupply(target)!;
        string Describe(IEnumerable<UsConfiguredSupplyPack> packs)
        {
            string value = string.Join(", ", packs.Where(x => x.Selected).Select(x => x.Key + " [" + string.Join(", ", x.Mappings) + "]"));
            return value == "" ? T("NoneDeclared") : value;
        }
        var slots = new List<string>();
        if (target.Xeno != "") slots.Add(T("Exact") + ": " + Describe(supply.ExactRegular));
        slots.Add(T("RaceRegular") + ": " + Describe(supply.RaceRegular));
        slots.Add(T("PackFallback") + ": " + Describe(supply.ExactFallback));
        slots.Add(T("FinalTable") + ": " + (supply.HasTable ? supply.TableMappings + " " + T("Mapped") : T("NoTable")));
        string route = supply.Mode == SqueakVoicePackMode.Disabled ? T("DisabledPath")
            : supply.Mode == SqueakVoicePackMode.Vanilla ? T("VanillaPath") : T("ConfiguredOnly");
        return t.Translate("US.Tuning.Mode." + supply.Mode) + " · " + route + "\n"
            + string.Join((supply.Mode == SqueakVoicePackMode.Remix ? " + " : " → ") + "\n", slots)
            + (target.Xeno == "" ? "" : "\n" + T("RaceRegularOnly"));
    }
    public void Confirm(string title, string message, string label, Action apply)
    { if (confirm == null) throw new NotSupportedException("This page-only host has no confirmation shell."); confirm(title, message, label, apply); }
    public void RetrySave() => throw new NotSupportedException("No persistence in this author sample.");
    public bool CanOpenResponseDiagnostics => false;
    public string ResponseDiagnosticsEntryStatus => translation.Translate("US.Diagnostics.Capture.Unavailable");
    public void OpenResponseDiagnostics() => throw new NotSupportedException("Native diagnostics require the real game.");
    private static NotSupportedException NoCatalog() => new("The sample supplies only the declared in-memory pack targets.");
}
#endif
