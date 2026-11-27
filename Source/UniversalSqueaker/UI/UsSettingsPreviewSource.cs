#if US_FULL_PREVIEW
using System;
using System.Collections.Generic;
using System.Linq;
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.Authoring;

namespace UniversalSqueaker.UI;

/// <summary>Complete page author state. Local settings and the production Core behavior fold only;
/// The sample pack and both target definitions belong to this instance; no persistence or runtime publication.</summary>
public sealed class UsSettingsPreviewSource : IUsKernelSettingsSource, IUsSettingsHostServices, IUsActivitySettingsSource
{
    public const string Identity = "us/settings-author-v1; memory-only; sample us.sang on human and human/sanguophage; no runtime publication";
    private readonly UsOfflineBehaviorSource behavior;
    private const string SamplePack = "us.sang";
    private static readonly UsRaceIdentity Human = new("human", "Human", UsRaceSourceKind.Core,
        "core", "Core", false, UsRaceLifeKind.Humanlike, isHuman: true);
    private readonly HashSet<string> selected = new(StringComparer.Ordinal) { "sanguophage" };

    private UsRosterTarget[] Targets()
    {
        UsRosterTarget Target(SqueakVoicePackScope scope, string child, string label)
        {
            bool enabled = selected.Contains(child);
            var pack = new VoicePackRowView(SamplePack, "Sanguophage Voice Pack", "TestMod", "AuthorA", "def.sang", "full", "sang", enabled);
            var domain = new VoicePackDomainView(scope, Human.DefName, child, label, "Core", SqueakVoicePackDomainState.Available,
                false, false, false, enabled ? 1 : 0, 1, 0, enabled ? new[] { SamplePack } : Array.Empty<string>(), new[] { pack });
            return new UsRosterTarget(Human.DefName, child, label, "core", "Core", Human, domain);
        }
        return new[] { Target(SqueakVoicePackScope.Race, "", "Human"), Target(SqueakVoicePackScope.Xenotype, "sanguophage", "Sanguophage") };
    }

    private void RequireTarget(SqueakVoicePackScope scope, string race, string child)
    {
        if (race != Human.DefName || !(scope == SqueakVoicePackScope.Race && child == "" || scope == SqueakVoicePackScope.Xenotype && child == "sanguophage"))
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
        var pairs = roster.Select(target =>
        {
            var pack = target.Domain.Packs[0];
            return new PackCardSourceRow(pack.Key, pack.Label, pack.DefName, pack.ModName, pack.Author,
                pack.Coverage, target.Domain.Scope, target.Race, target.Xeno, target.Label, pack.IsSelected,
                false, false, false, false);
        }).ToArray();
        var cards = PackCardProjection.Build(pairs, "", default, "", "", default, ViewState.PackCardsExpanded);
        ViewState.PackTotal = 1;
        ViewState.PackSelected = selected.Count == 0 ? 0 : 1;
        return view = new VoicePacksViewState(mode, eggs, distancePreset, talking, indicator, logging, localize,
            volume, start, end, true, Identity, Array.Empty<RaceLayerRowView>(), roster.Select(target => target.Domain).ToArray(),
            null, current.ActionScopes, ViewState.TuningLayer, ViewState.TuningRaceDefName, ViewState.TuningXenotypeDefName,
            Array.Empty<TuningDomainOptionView>(), Array.Empty<BaselinePresetView>(), Identity, "Unknown", false,
            Array.Empty<string>(), ViewState.RaceFilter, ViewState.XenotypeFilter,
            Array.Empty<FilterOptionView>(), Array.Empty<FilterOptionView>(), eatPhase, nutrition, drug,
            packCards: cards, packNoPacks: false, selectRequirePlayerControlled: controlled, selectRequireAwake: awake,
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
    public void CancelDomainSelection() { ViewState.SelectedRaceDefName = ViewState.SelectedTargetName = ""; ViewState.DomainSelectionCanceled = true; }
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
        ViewState.SelectedRaceDefName = race; ViewState.SelectedTargetName = child; Changed();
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
    public void SetFallbackSelection(string? race, string? action) => VoicePacksPageModel.SetFallbackSelection(ViewState, race, action);
    public void SetFallbackQueries(string? sound, string? race)
    { if (sound != null) ViewState.FallbackSoundQuery = sound; if (race != null) ViewState.FallbackNewRaceQuery = race; }
    public void SetFallbackEntry(string action, string? sound) => throw NoCatalog();
    public void CreateFallbackTable(string race) => throw NoCatalog();
    public void RestoreFallbackDefault() => throw NoCatalog();
    public void DeleteFallbackTable(string race) => throw NoCatalog();
    public void ToggleBaselinePreset(string preset) => throw NoCatalog();
    public void ToggleBaselineRace(string preset, string race, bool selected) => throw NoCatalog();
    public void ToggleBaselineXenotype(string preset, string race, string child, bool selected) => throw NoCatalog();
    public void ImportBaselinePreset(string preset) => throw NoCatalog();
    public void ToggleVoicePack(SqueakVoicePackScope scope, string race, string child, string pack, bool enabled)
    {
        RequireTarget(scope, race, child);
        if (pack != SamplePack) throw new ArgumentException("Unknown sample pack.", nameof(pack));
        if (enabled) selected.Add(child); else selected.Remove(child);
        Changed();
    }
    public void ForgetUnavailable(SqueakVoicePackScope scope, string race, string child) => throw NoCatalog();
    public void SetIntroOpen(bool open) => ViewState.IntroOpen = open;
    public void ToggleIntro() => ViewState.IntroOpen = !ViewState.IntroOpen;
    public string OpenRaceTarget(string race) => throw NoCatalog();
    public string OpenXenotypeTarget(string child) => throw NoCatalog();
    public void QuickEnableRacePack(SqueakVoicePackScope scope, string race, string child, string pack) => throw NoCatalog();
    public string UiSwatchId => swatch;
    public void SetUiSwatch(string id)
    {
        swatch = UsSwatches.Resolve(id).Id;
        if (host != null) UsTheme.ApplyToLive(host.StyleResolver.Baseline, swatch);
        if (chrome != null) UsTheme.ApplyToLive(chrome, swatch);
    }
    public UsDefinitionSnapshot Directory { get; } = new(new[] { Human }, new[] {
        new UsXenotypeIdentity("sanguophage", "Sanguophage", UsRaceSourceKind.Core, "core", "Core") });
    public string PolicyStatus => "AuthorPreview";
    public IUsBehaviorPageSource Behavior => behavior;
    public string RowDiagnostic => "";
    public bool PublicationPending => false;
    public bool CanRestoreSettings => false;
    public UsConfiguredSupply? ConfiguredSupply(UsRosterTarget? target) => null;
    public string ConfiguredPath(UsRosterTarget? target, IUiTranslation t) => Identity;
    public void Confirm(string title, string message, string label, Action apply)
    { if (confirm == null) throw new NotSupportedException("This page-only host has no confirmation shell."); confirm(title, message, label, apply); }
    public void RetrySave() => throw new NotSupportedException("No persistence in this author sample.");
    public bool CanOpenResponseDiagnostics => false;
    public string ResponseDiagnosticsEntryStatus => translation.Translate("US.Diagnostics.Capture.Unavailable");
    public void OpenResponseDiagnostics() => throw new NotSupportedException("Native diagnostics require the real game.");
    private static NotSupportedException NoCatalog() => new("The sample supplies only the declared in-memory pack targets.");
}
#endif
