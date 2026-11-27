using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

public sealed partial class UsKernelSettingsSource
{
    private UiRegionAttachment? behaviorDisplayAttachment;
    private bool capturingBehaviorDisplay;
    private VoicePacksViewState? capturedBehaviorView;

    UsBehaviorDisplayCapture? IUsBehaviorDisplayObservationSource.CreateDisplayCapture(Func<long> sheetRevision,
        IUiTranslation translation, Func<IReadOnlyList<string>> keys)
        => new UsBehaviorDisplayCapture(() => {
            int language = translation.TranslationRevision;
            return new UsBehaviorDisplayCapture.Stamp(ObserveBehaviorDisplayInputs(language), BehaviorActionRevision,
                BehaviorRowResultRevision, sheetRevision(), language, state.TuningSelectedAction,
                state.SourceChangeDiagnostic, CultureInfo.CurrentCulture.Name);
        }, ActionDisplayRevision, keys, () => state.Page == "Behavior");

    // The FL capture callback is a synchronous, read-only boundary. Its first BuildView still
    // performs the original native checks and normalization; the remaining item cells borrow that
    // exact view. Every ordinary binding, edit and command outside capture performs its own reads.
    internal UiRegionSnapshot? CaptureBehaviorDisplay(UsBehaviorDisplayCapture display)
    {
        if (capturingBehaviorDisplay) throw new InvalidOperationException("Behavior display capture cannot reenter.");
        capturingBehaviorDisplay = true;
        try { return display.CaptureCurrent(); }
        finally { capturedBehaviorView = null; capturingBehaviorDisplay = false; }
    }

    internal void SetBehaviorDisplayAttachment(UiRegionAttachment attachment)
    {
        behaviorDisplayAttachment = attachment;
        host!.CreateContext(1).State("us/behavior-display", () => attachment, value => value.Dispose());
    }

    private ActionTuningRecord[] displayRows = Array.Empty<ActionTuningRecord>();
    private object? displayDefinitions, displayPolicy, displayCatalog, displayRoster, displayDirectory;
    private int displayLanguage = -1;
    private string displayCulture = "", displayDecimal = "", displayNegative = "", displayPositive = "";
    private BehaviorConfiguration? displayConfiguration;
    private long displayAudio = -1, displayInputsRevision, rowResultRevision, displayActionRevision;
    private readonly Dictionary<string, long> displayActionRevisions = new(StringComparer.Ordinal);
    private string? displayPublishedAction;
    internal long BehaviorActionRevision => displayActionRevision;
    internal long ActionDisplayRevision(string action) => displayActionRevisions.TryGetValue(action, out long revision) ? revision : 0;
    private void NoteActionPublication(string action) => displayPublishedAction = action;
    private bool SameRawRowsOutsideAction(string action)
    {
        using var previous = displayRows.Where(row => row.actionKey != action).GetEnumerator();
        using var current = settings.actionTuning.Where(row => row.actionKey != action).GetEnumerator();
        while (previous.MoveNext())
            if (!current.MoveNext() || !previous.Current.SameDisplayInputs(current.Current)) return false;
        return !current.MoveNext();
    }
    private string displayPolicyStatus = "";
    private string displaySourceXml = "", displayRace = "", displayChild = "";
    private int displayLayer = -1;
    private string[] displayFactKeys = Array.Empty<string>();
    private bool[] displayFacts = Array.Empty<bool>();

    // Called once at the region boundary, not once for every prepared field. Public mutable
    // settings remain legal: compare their complete raw rows (including nested members) without
    // folding, formatting, getter dispatch or allocating when unchanged.
    private long ObserveBehaviorDisplayInputs(int language)
    {
        var definitions = SqueakerRuntime.Definitions;
        var culture = CultureInfo.CurrentCulture;
        var numbers = culture.NumberFormat;
        var configuration = settings.CaptureBehaviorConfiguration();
        bool configurationChanged = !ReferenceEquals(displayConfiguration, configuration);
        bool definitionsChanged = !ReferenceEquals(displayDefinitions, definitions);
        bool changed = definitionsChanged
            || displayLanguage != language || displayCulture != culture.Name
            || displayDecimal != numbers.NumberDecimalSeparator || displayNegative != numbers.NegativeSign
            || displayPositive != numbers.PositiveSign
            || !ReferenceEquals(displayPolicy, SqueakerRuntime.CurrentPolicy)
            || !ReferenceEquals(displayCatalog, SqueakXenotypeCatalog.Current)
            || !ReferenceEquals(displayRoster, RaceDefinitionCatalog.Current)
            || !ReferenceEquals(displayDirectory, SqueakerRuntime.BehaviorSources)
            || displayAudio != SqueakerRuntime.AudioSnapshot || displayPolicyStatus != SqueakerRuntime.PolicyStatus
            || displaySourceXml != settings.behaviorSourcesXml
            || displayLayer != state.TuningLayer || displayRace != state.TuningRaceDefName
            || displayChild != state.TuningXenotypeDefName;
        bool rowsChanged = displayRows.Length != settings.actionTuning.Count;
        if (!rowsChanged)
            for (int i = 0; i < displayRows.Length; i++)
                if (!settings.actionTuning[i].SameDisplayInputs(displayRows[i])) { rowsChanged = true; break; }
        string[] factKeys = definitionsChanged ? definitions.FactKeys.ToArray() : displayFactKeys;
        for (int i = 0; i < factKeys.Length; i++)
            if (definitionsChanged || displayFacts[i] != SqueakerRuntime.ImplementationAvailable(factKeys[i])) changed = true;
        if (!changed && !rowsChanged && !configurationChanged) { displayPublishedAction = null; return displayInputsRevision; }
        string? action = displayPublishedAction;
        bool local = !changed && configurationChanged && action != null && displayConfiguration != null
            && configuration.SameDisplayOutsideAction(displayConfiguration, action) && SameRawRowsOutsideAction(action);
        // Keep the original projection/normalization owner and all legacy invalidations.
        cachedView = null; effectiveFieldsView = null; effectiveFields.Clear();
        BuildView();
        local = local && displayLayer == state.TuningLayer && displayRace == state.TuningRaceDefName
            && displayChild == state.TuningXenotypeDefName && ReferenceEquals(configuration, settings.CaptureBehaviorConfiguration());
        // Publish observation evidence only after all reads succeeded. A failed capture may retry.
        var facts = new bool[factKeys.Length];
        for (int i = 0; i < facts.Length; i++) facts[i] = SqueakerRuntime.ImplementationAvailable(factKeys[i]);
        var rows = settings.actionTuning.Select(ActionTuningRecord.Clone).ToArray();
        displayFactKeys = factKeys; displayFacts = facts;
        displayLanguage = language; displayCulture = culture.Name;
        displayDecimal = numbers.NumberDecimalSeparator; displayNegative = numbers.NegativeSign; displayPositive = numbers.PositiveSign;
        displayRows = rows;
        displayDefinitions = definitions; displayPolicy = SqueakerRuntime.CurrentPolicy;
        displayCatalog = SqueakXenotypeCatalog.Current; displayRoster = RaceDefinitionCatalog.Current;
        displayDirectory = SqueakerRuntime.BehaviorSources; displayAudio = SqueakerRuntime.AudioSnapshot;
        displayPolicyStatus = SqueakerRuntime.PolicyStatus;
        displayConfiguration = settings.CaptureBehaviorConfiguration();
        displaySourceXml = settings.behaviorSourcesXml;
        displayLayer = state.TuningLayer; displayRace = state.TuningRaceDefName; displayChild = state.TuningXenotypeDefName;
        displayPublishedAction = null;
        if (local) displayActionRevisions[action!] = ++displayActionRevision;
        else displayInputsRevision++;
        return displayInputsRevision;
    }

    internal long BehaviorRowResultRevision => rowResultRevision;
    private void SetRowResult(string action, string race, string child, string value)
    {
        string key = RowIdentity(action, race, child);
        if (rowResults.TryGetValue(key, out var prior) && prior == value) return;
        rowResults[key] = value;
        rowResultRevision++;
        // Includes a failed public parse before any Bump or configuration publication.
        // No Host is required by the business caller.
        // The source-owned result clock is sampled at every original legal sync, including
        // Repaint. Do not manufacture a business-view Bump for this independent display fact.
    }
}
