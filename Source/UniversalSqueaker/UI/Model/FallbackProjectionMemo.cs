#if US_RW17
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

/// <summary>
/// One successful pure Fallback projection in one attached window epoch. No native editor,
/// geometry, business publication or file content is retained here. Unknown lifetimes do not enroll.
/// </summary>
internal sealed class FallbackProjectionMemo
{
    internal readonly record struct Browse(string Query, string Source, string SourceQuery,
        UsBoardBrowsePolicy.BoardGroup Group, int Page, int SourcePage, bool SourcesOpen)
    {
        internal static Browse Read(UsBrowseListState s) => new(s.Query, s.SourcePackageId,
            s.SourceQuery, s.Group, s.Page, s.SourcePage, s.SourcesOpen);
    }

    internal readonly record struct Inputs(object? Table, object? Source, object Definitions,
        object? Language, string Locale, long Availability, string Selected, bool Canceled,
        int Area, Browse Tables, Browse Candidates, Browse Sounds)
    {
        internal static Inputs Read(VoicePacksPageState s) => new(SqueakFallbackProfileStore.Current,
            SqueakFallbackProfileStore.ProjectionSource, RaceDefinitionCatalog.Current,
            LanguageDatabase.activeLanguage, Prefs.LangFolderName, SqueakSoundAvailabilityCache.ProjectionRevision,
            s.FallbackSelectedRace, s.FallbackTableCanceled, s.TuningArea,
            Browse.Read(s.TableBrowse), Browse.Read(s.CandidateBrowse), Browse.Read(s.SoundBrowse));

        internal bool Same(Inputs b) => ReferenceEquals(Table, b.Table) && ReferenceEquals(Source, b.Source)
            && ReferenceEquals(Definitions, b.Definitions) && ReferenceEquals(Language, b.Language)
            && Locale == b.Locale && Availability == b.Availability && Selected == b.Selected
            && Canceled == b.Canceled && Area == b.Area && Tables == b.Tables
            && Candidates == b.Candidates && Sounds == b.Sounds;
    }

    internal sealed record Payload(int Area, List<FallbackRaceView> Races, string Selected,
        List<FallbackEntryView> Entries, List<FilterOptionView> Sounds, List<FilterOptionView> Candidates,
        UsBrowseListView TableView, UsBrowseListView CandidateView, UsBrowseListView SoundView,
        object? SoundDefinitions, IReadOnlyList<UsBrowseItem> CoreSounds)
    {
        internal Payload Copy() => new(Area, new(Races), Selected, new(Entries), new(Sounds), new(Candidates),
            TableView.CopyPresentation(), CandidateView.CopyPresentation(), SoundView.CopyPresentation(),
            SoundDefinitions, CoreSounds);
    }

    internal sealed record Entry(Inputs Inputs, Payload Payload, SqueakSoundAvailabilityState[] Availability);
    internal readonly record struct Attempt(FallbackProjectionMemo? Owner, long Epoch, Inputs Inputs,
        Entry? Cached, bool Eligible);

    private Entry? entry;
    private Inputs observed;
    private bool hasObserved, active = true;
    private long epoch;

    internal void Invalidate()
    {
        epoch++;
        entry = null;
        hasObserved = false;
    }

    internal void Retire() { Invalidate(); active = false; }

    // The source's outer whole-view cache must also notice a real dependency change without a Bump.
    // Selected-table reads keep the original outer cache conditions and original live projection body.
    internal bool Current(VoicePacksPageState s) => active && hasObserved
        && observed.Same(Inputs.Read(s)) && (entry == null || FactsCurrent(entry));

    internal Attempt Begin(VoicePacksPageState s)
    {
        if (!active) return default;
        Inputs inputs = Inputs.Read(s);
        bool eligible = inputs.Canceled || string.IsNullOrEmpty(inputs.Selected);
        Entry? cached = entry;
        // Consume the old credential before any work that can fail. Only Complete/Replay can renew it.
        entry = null;
        hasObserved = false;
        if (!eligible || cached == null || !cached.Inputs.Same(inputs)
            || !ReferenceEquals(s.SoundDefinitions, cached.Payload.SoundDefinitions)
            || !ReferenceEquals(s.CoreSounds, cached.Payload.CoreSounds) || !FactsCurrent(cached)) cached = null;
        return new(this, epoch, inputs, cached, eligible);
    }

    private static bool FactsCurrent(Entry e)
    {
        // Table labels are read from mutable native Defs by the original body, not the immutable catalog.
        foreach (FallbackRaceView race in e.Payload.Races)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(race.DefName);
            string label = def != null && !string.IsNullOrEmpty(def.LabelCap) ? def.LabelCap : race.DefName;
            if (label != race.Label) return false;
        }
        for (int i = 0; i < e.Payload.SoundView.Rows.Count; i++)
            if (SqueakSoundAvailabilityCache.PeekState(DefDatabase<SoundDef>.GetNamedSilentFail(
                e.Payload.SoundView.Rows[i].Value)) != e.Availability[i]) return false;
        return true;
    }

    private bool StillCurrent(VoicePacksPageState s, Attempt a) => active
        && ReferenceEquals(s.FallbackMemo, this) && ReferenceEquals(a.Owner, this)
        && epoch == a.Epoch && a.Inputs.Same(Inputs.Read(s));

    internal static void Replay(VoicePacksPageState s, Attempt a, out int area,
        out List<FallbackRaceView> races, out string selected, out List<FallbackEntryView> entries,
        out List<FilterOptionView> sounds, out List<FilterOptionView> candidates)
    {
        Payload p = a.Cached!.Payload.Copy();
        FallbackProjectionMemo owner = a.Owner!;
        if (!owner.StillCurrent(s, a) || !FactsCurrent(a.Cached) || !owner.StillCurrent(s, a))
            throw new InvalidOperationException("Fallback projection invalidated before presentation adoption.");
        area = p.Area; races = p.Races; selected = p.Selected; entries = p.Entries;
        sounds = p.Sounds; candidates = p.Candidates;
        // Match the successful original write order; presentation wrappers never alias the private copy.
        s.TableList = p.TableView;
        s.CandidateList = p.CandidateView;
        s.CoreSounds = p.CoreSounds;
        s.SoundDefinitions = p.SoundDefinitions;
        s.SoundList = p.SoundView;
        owner.entry = a.Cached;
        owner.observed = a.Inputs;
        owner.hasObserved = true;
    }

    internal bool Complete(VoicePacksPageState s, Attempt a, int area, List<FallbackRaceView> races,
        string selected, List<FallbackEntryView> entries, List<FilterOptionView> sounds,
        List<FilterOptionView> candidates)
    {
        if (!StillCurrent(s, a)) return false;
        if (a.Eligible)
        {
            Payload copy = new Payload(area, races, selected, entries, sounds, candidates,
                s.TableList, s.CandidateList, s.SoundList, s.SoundDefinitions, s.CoreSounds).Copy();
            var availability = copy.SoundView.Rows.Select(row => SqueakSoundAvailabilityCache.PeekState(
                DefDatabase<SoundDef>.GetNamedSilentFail(row.Value))).ToArray();
            Entry candidate = new(a.Inputs, copy, availability);
            // No candidate spanning Reset, detachment or a real publication becomes current.
            if (!StillCurrent(s, a) || !FactsCurrent(candidate) || !StillCurrent(s, a)) return false;
            entry = candidate;
        }
        observed = a.Inputs;
        hasObserved = true;
        return true;
    }
}
#endif
