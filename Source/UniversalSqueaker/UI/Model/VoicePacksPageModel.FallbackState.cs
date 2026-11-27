namespace UniversalSqueaker.UI;

public static partial class VoicePacksPageModel
{
    /// <summary>VF1 selection/query writes (page state only; they move the layout clock through the
    /// Host funnel like every other display write).</summary>
    public static void SetFallbackSelection(VoicePacksPageState state, string? race, string? entryAction)
    {
        if (state == null) return;
        state.TuningContextActive = true;
        if (race != null)
        {
            state.FallbackSelectedRace = race;
            // US-ESC1: naming a table again IS the selection; the cancelled mark only survives until one.
            state.FallbackTableCanceled = false;
        }
        if (entryAction != null) state.FallbackSelectedEntryAction = entryAction;
        state.FallbackStatusKey = "";
    }

    /// <summary>UIR-004: the fallback editor's OWN return layer on the Packs page (CancelBind on its
    /// Section). It carries the two visible-branch steps the tuning tree used to own for area 2, in the
    /// same order: one press answers the selected ENTRY, the next releases the selected TABLE; a
    /// cancelled table stays cancelled (the projection must not answer the Esc a second time by
    /// re-picking a race), and a table state the filter masked is retained, never an invisible press.
    /// Declining climbs to the page root like any other layer.</summary>
    public static bool CanCancelFallbackTable(VoicePacksPageState state, VoicePacksViewState view)
    {
        if (state == null || view == null) return false;
        if (!string.IsNullOrEmpty(state.FallbackSelectedEntryAction)) return true;
        return !state.FallbackTableCanceled && !string.IsNullOrEmpty(view.FallbackSelectedRace);
    }

    /// <summary>Close only the selected entry, keeping its table and all business values.</summary>
    public static void CloseFallbackEntry(VoicePacksPageState state)
    {
        if (state == null) return;
        state.FallbackSelectedEntryAction = "";
    }

    /// <summary>Release the named, currently selected table without reselecting its first row.
    /// A retained entry hidden by a compact/lens change belongs to the released table.</summary>
    public static void ReleaseFallbackTable(VoicePacksPageState state, VoicePacksViewState view)
    {
        if (state == null || view == null || state.FallbackTableCanceled || string.IsNullOrEmpty(view.FallbackSelectedRace)) return;
        CloseFallbackEntry(state);
        state.FallbackTableCanceled = true;
        state.FallbackSelectedRace = "";
    }

    /// <summary>One press, one step; state only. Retain the original entry point for older callers.</summary>
    public static void CancelFallbackTable(VoicePacksPageState state, VoicePacksViewState view)
    {
        if (state == null || view == null) return;
        if (!string.IsNullOrEmpty(state.FallbackSelectedEntryAction))
            CloseFallbackEntry(state);
        else
            ReleaseFallbackTable(state, view);
    }
}
