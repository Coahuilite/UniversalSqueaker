using System;
using System.Collections.Generic;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

// Adapts the existing entry without imposing preview or Tools prerequisites on normal settings.
internal sealed class UsSettingsBehaviorPageSource : IUsBehaviorPageSource, IUsBehaviorDisplayObservationSource, IUsBehaviorActionExpansion
{
    private readonly IUsKernelSettingsSource source;
    private VoicePacksViewState? observed;
    private UsBehaviorPageView? view;
    internal UsSettingsBehaviorPageSource(IUsKernelSettingsSource source)
    {
        this.source = source;
        Fields = source as IUsBehaviorFieldSource;
    }
    public VoicePacksPageState ViewState => source.ViewState;
    public IUsBehaviorFieldSource? Fields { get; }
    public UsBehaviorPageView ReadView()
    {
        var current = source.BuildView();
        if (!ReferenceEquals(current, observed))
        {
            view = new UsBehaviorPageView(current.ActionScopes, current.Roster);
            observed = current;
        }
        return view!;
    }
    public void SetTuningLayer(int layer) => source.SetTuningLayer(layer);
    public void SetTuningDomain(string race, string child) => source.SetTuningDomain(race, child);
    public void SetTuningSelectedAction(string action) => source.SetTuningSelectedAction(action);
    public UsBehaviorDisplayCapture? CreateDisplayCapture(Func<long> sheetRevision, IUiTranslation translation,
        Func<IReadOnlyList<string>> keys)
        => (source as IUsBehaviorDisplayObservationSource)?.CreateDisplayCapture(sheetRevision, translation, keys);
    public void SetActionExpansion(string action, Action invalidate)
    {
        if (source is IUsBehaviorActionExpansion expansion) expansion.SetActionExpansion(action, invalidate);
        else { source.SetTuningSelectedAction(action); invalidate(); }
    }
    public void SetActionScope(string action, BehaviorScope? scope) => source.SetActionScope(action, scope);
    public bool CanResetTuningArea() => source.CanResetTuningArea();
    public SqueakResetOutcome ResetActionTuningRow(string action) => source.ResetActionTuningRow(action);
    public SqueakResetOutcome ResetActionTuningArea() => source.ResetActionTuningArea();
    public void ResetActionToPreset(string action) => source.ResetActionToPreset(action);
    public void EndAffectedEdit(Func<string, bool> affected) => source.EndAffectedEdit(affected);
    public bool CanConfirmAreaReset => true;
    public void ConfirmAreaReset(string title, string message, string confirm, Action apply)
        => UsConfirmWindow.Open(title, message, confirm, apply);
    public void OpenOutput() => UsKernelSettingsHost.NavigateBehaviorOutput(ViewState);
    public bool CanOpenOutput => true;

}
