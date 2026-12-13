using System;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;

using Verse;
using RimWorld;

using FerriteLib.UiKit.Kernel;

using UniversalSqueaker;
using UniversalSqueaker.UI;
using UniversalSqueaker.KernelHostTests;

namespace UniversalSqueaker.DefinitionDirectoryTests;

/// <summary>
/// OVT-005 (WO-US-OVERVIEW-THEMES-20261015): the isolated definition-directory harness.
/// Job A runs the PRODUCTION collector (product DLL: VerseDefinitionCollector +
/// RaceDefinitionCatalog) over rawDef fixtures on the EXTENDED stub runtime (frozen renderer
/// stubs unchanged + this task's definition model). Job B runs the REAL production pair -
/// UsKernelSettingsSource + UsKernelSettingsHost + UiHost over the shipped Schema2 manifest -
/// consuming exactly what the collector published: the no-pack HAR arrival, the four xenotype
/// states, current scope and exact row identity, parent/child fold geometry, and zero persisted writes.
/// The fixtures are MODELS of the HAR shape (CO TEST-BOUNDARY), not a user's loaded mod list.
/// </summary>
internal static class Program
{
    private static int failures;

    private static int Main()
    {
        // Same seam the frozen host harness uses: the product's compile-time 0Harmony
        // reference resolves to the stub assembly that carries the HarmonyLib.Harmony type token.
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            args.Name.StartsWith("0Harmony", StringComparison.Ordinal)
                ? typeof(SqueakerMod).BaseType!.Assembly
                : null;

        try
        {
            // The production settings writer publishes only on its registered main thread.
            typeof(GameSettings).Assembly.GetType("UniversalSqueaker.GameRuntime", true)!
                .GetMethod("InitializeMainThread", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, null);
            CollectorRawDefTests.RunAll();
            DirectoryHostSmokeTests.RunAll();
            NarrowXenoGeometryTests.RunAll();
        }
        catch (Exception ex)
        {
            Console.WriteLine("UNCAUGHT: " + ex);
            return 2;
        }
        finally
        {
            Fl08PublicObservation.DisposeExecutions();
            Event.current = null;
        }

        if (failures > 0)
        {
            Console.Error.WriteLine("UniversalSqueakerDefinitionDirectoryTests FAILED (" + failures + ").");
            return 1;
        }

        Console.WriteLine("UniversalSqueakerDefinitionDirectoryTests ALL PASS");
        return 0;
    }

    internal static void Check(bool condition, string message)
    {
        if (condition)
        {
            Console.WriteLine("  ok: " + message);
            return;
        }

        failures++;
        Console.WriteLine("  FAIL: " + message);
    }
}

/// <summary>Fixture def shapes (compiled against the extended stubs; the product IL binds the
/// same names at runtime).</summary>
internal class RatkinDef : AlienRace.ThingDef_AlienRace
{
}

internal sealed class RatkinWarriorDef : RatkinDef
{
}

internal sealed class ScytherMechDef : AlienRace.ThingDef_AlienRace
{
}

internal static class Fixtures
{
    internal const string CorePackId = "Ludeon.RimWorld";
    internal const string BiotechPackId = "Ludeon.RimWorld.Biotech";

    internal static ModContentPack CorePack() => new ModContentPack(CorePackId, "Core", isCore: true);
    internal static ModContentPack BiotechPack() => new ModContentPack(BiotechPackId, "Biotech");
    internal static ModContentPack RatkinPack() => new ModContentPack("coahuilite.ratkin", "Ratkin Race Pack");
    internal static ModContentPack FolkPack() => new ModContentPack("someone.else.folk", "Other Folk Mod");

    internal static RaceProperties Humanlike() => new RaceProperties { Humanlike = true };
    internal static RaceProperties Animal() => new RaceProperties { Animal = true };
    internal static RaceProperties Mech() => new RaceProperties { IsMechanoid = true };
    internal static RaceProperties Entity() => new RaceProperties { IsAnomalyEntity = true };

    internal static T Pawn<T>(T def, string defName, string label, ThingCategory category,
        Type thingClass, RaceProperties? race, ModContentPack? pack) where T : ThingDef, new()
    {
        def.defName = defName;
        def.label = label;
        def.category = category;
        def.thingClass = thingClass;
        def.race = race;
        def.modContentPack = pack;
        return def;
    }

    /// <summary>The full scenario graph the collector must classify. The corpse SHARES the live
    /// pawn's RaceProperties instance - exactly the 1.7-proven generator behaviour
    /// (thingDef.race = pawnDef.race) that made "race != null" admit corpses.</summary>
    internal static void Seed()
    {
        DefDatabase<ThingDef>.Clear();
        DefDatabase<XenotypeDef>.Clear();

        RaceProperties ratkinRace = Humanlike();
        DefDatabase<ThingDef>.Add(Pawn(new RatkinDef(), "Ratkin", "ratkin", ThingCategory.Pawn,
            typeof(Pawn), ratkinRace, RatkinPack()));
        DefDatabase<ThingDef>.Add(Pawn(new RatkinWarriorDef(), "RatkinWarrior", "ratkin warrior",
            ThingCategory.Pawn, typeof(Pawn), Humanlike(), RatkinPack()));
        // THE corpse: shares the live def's race object, Item category, Corpse thingClass.
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "Corpse_Ratkin", "ratkin corpse",
            ThingCategory.Item, typeof(Corpse), ratkinRace, RatkinPack()));
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "Steel", "steel", ThingCategory.Item,
            typeof(object), race: null!, pack: CorePack()));
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "Wall", "wall", ThingCategory.Building,
            typeof(object), race: null!, pack: CorePack()));
        ThingDef human = Pawn(new ThingDef(), "Human", "human", ThingCategory.Pawn,
            typeof(Pawn), Humanlike(), CorePack());
        ThingDefOf.Human = human;
        DefDatabase<ThingDef>.Add(human);
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "thirdfolk", "Third Folk", ThingCategory.Pawn,
            typeof(Pawn), Humanlike(), FolkPack()));
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "Wild_boar", "wild boar", ThingCategory.Pawn,
            typeof(Pawn), Animal(), CorePack()));
        // mech built ON the HAR framework: both axes at once (PM mech-HAR addendum).
        DefDatabase<ThingDef>.Add(Pawn(new ScytherMechDef(), "Scyther", "scyther", ThingCategory.Pawn,
            typeof(Pawn), Mech(), RatkinPack()));
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "Ghoul", "ghoul", ThingCategory.Pawn,
            typeof(Pawn), Entity(), BiotechPack()));
        // same label, different stable identity
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "zoo.a", "Twin", ThingCategory.Pawn,
            typeof(Pawn), Animal(), CorePack()));
        DefDatabase<ThingDef>.Add(Pawn(new ThingDef(), "aqua.b", "Twin", ThingCategory.Pawn,
            typeof(Pawn), Animal(), BiotechPack()));

        DefDatabase<XenotypeDef>.Add(Xeno("x_free", "Ashen", CorePack()));
        DefDatabase<XenotypeDef>.Add(Xeno("x_orphan", "Bone", BiotechPack()));
        DefDatabase<XenotypeDef>.Add(Xeno("x_mod", "Mycel", FolkPack()));
    }

    private static XenotypeDef Xeno(string defName, string label, ModContentPack pack)
    {
        var def = new XenotypeDef { defName = defName, label = label };
        def.modContentPack = pack;
        return def;
    }
}

internal static class CollectorRawDefTests
{
    internal static void RunAll()
    {
        Console.WriteLine("[collector] rawDef fixtures over the PRODUCTION collector");
        Fixtures.Seed();
        UsDefinitionSnapshot snap = VerseDefinitionCollector.Collect();

        UsRaceIdentity? Find(string defName)
        {
            foreach (UsRaceIdentity r in snap.Races)
            {
                if (r.DefName == defName) return r;
            }

            return null;
        }

        Program.Check(Find("Ratkin") is { IsHar: true, IsHumanlike: true } ratkin
                && ratkin.Source == UsRaceSourceKind.ThirdParty
                && ratkin.SourcePackageId == "coahuilite.ratkin"
                && ratkin.SourcePackageName == "Ratkin Race Pack",
            "HAR humanlike recognised through the ThingDef type chain, source ID AND NAME kept");
        Program.Check(Find("RatkinWarrior") is { IsHar: true },
            "DERIVED HAR type (RatkinWarrior : Ratkin : ThingDef_AlienRace) recognised");
        Program.Check(Find("Scyther") is { IsHar: true, IsMechanoid: true },
            "mech HAR keeps BOTH axes (framework + mechanoid)");
        Program.Check(Find("Corpse_Ratkin") == null && Find("Steel") == null && Find("Wall") == null,
            "corpse sharing the live race object, items and buildings are EXCLUDED by real facts");
        Program.Check(Find("Human") is { Source: UsRaceSourceKind.Core } && Find("Ghoul") is { IsAnomalyEntity: true },
            "vanilla humanlike + Anomaly entity flags read from the real properties");
        Program.Check(Find("zoo.a") != null && Find("aqua.b") != null,
            "same-label different-ID rows both survive");
        Program.Check(Find("thirdfolk") is { IsHar: false, Source: UsRaceSourceKind.ThirdParty },
            "non-HAR third-party humanlike stays visible without a HAR mark");

        int xenos = 0;
        bool xenoSource = false;
        foreach (UsXenotypeIdentity x in snap.Xenotypes)
        {
            xenos++;
            if (x.DefName == "x_mod" && x.Source == UsRaceSourceKind.ThirdParty
                && x.SourcePackageName == "Other Folk Mod") xenoSource = true;
        }

        Program.Check(xenos == 3 && xenoSource,
            "the FULL xenotype directory (3 loaded defs) with real per-def source ID + NAME");

        // Snapshot ownership: mutating the collector's working list cannot move a published copy.
        var mutable = new List<UsRaceIdentity> { Find("Human")!.Value };
        var owned = new UsDefinitionSnapshot(mutable, Array.Empty<UsXenotypeIdentity>());
        mutable.Clear();
        Program.Check(owned.Races.Count == 1, "the snapshot COPIES its input (mutating the caller's list cannot edit a published directory)");

        // Publish-once / reuse-on-reopen: the catalog is a volatile slot over the immutable snapshot.
        RaceDefinitionCatalog.Publish(owned);
        UsDefinitionSnapshot first = RaceDefinitionCatalog.Current;
        Program.Check(ReferenceEquals(first, RaceDefinitionCatalog.Current),
            "window reopen reuses the SAME snapshot instance (no per-GUI rebuild)");
        RaceDefinitionCatalog.Publish(snap);
        Program.Check(ReferenceEquals(RaceDefinitionCatalog.Current, snap), "publication swaps atomically");
    }
}

internal static class DirectoryHostSmokeTests
{
    private static readonly UiLayoutPoint Page = new(1280f, 720f);

    internal static void RunAll()
    {
        Console.WriteLine("[host] real UsKernelSettingsSource + UsKernelSettingsHost on the published directory");
        Fixtures.Seed();
        ModsConfig.BiotechActive = true;
        RaceDefinitionCatalog.CollectAndPublish(); // the PRODUCTION startup entry, once
        Full = RaceDefinitionCatalog.Current;

        var settings = new GameSettings();
        // Startup publishes canonical loaded xenotypes independently of the pack directory.
        // The raw-def fixture must do both publications before reading an orphan domain.
        SqueakXenotypeCatalog.Refresh(settings);
        var source = new UsKernelSettingsSource(settings);
        using UiHost host = UsKernelSettingsHost.Create(source, new Metrics());

        host.Bindings.Invoke("browse-definitions");
        var rows = DefinitionDirectoryFrame.RosterRows(host, source, Arrange(host));
        string[] visibleRaces = DefinitionDirectoryFrame.RaceNames(rows);

        Program.Check(visibleRaces.SequenceEqual(new[] { "Ratkin", "RatkinWarrior", "Human", "thirdfolk" })
                && rows.All(row => row.Race != "Scyther"),
            "default Player races: precise humanlike scope with HAR first; mech-HAR remains outside the default (actual "
                + string.Join(",", visibleRaces) + ")");
        Program.Check(Full.Races.Count == 9 && visibleRaces.Length == 4,
            "default scope matches 4 of 9 loaded race identities (actual "
                + visibleRaces.Length + "/" + Full.Races.Count + ")");

        // All includes exactly the loaded race identities and the loose, unparented xenos.
        host.Bindings.Set("b-range", "All");
        rows = DefinitionDirectoryFrame.RosterRows(host, source, Arrange(host));
        visibleRaces = DefinitionDirectoryFrame.RaceNames(rows);
        UsRosterTarget? scyther = rows.SingleOrDefault(row => row.Key == "Scyther");
        Program.Check(visibleRaces.Length == 9 && visibleRaces.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(Full.Races.Select(r => r.DefName).OrderBy(x => x, StringComparer.Ordinal))
                && scyther != null && scyther.RaceIdentity is { IsHar: true, IsMechanoid: true, Source: UsRaceSourceKind.ThirdParty }
                && scyther.SourceId == "coahuilite.ratkin" && scyther.SourceName == "Ratkin Race Pack",
            "All shows the whole directory including Scyther's exact HAR/mech and source identities (actual " + visibleRaces.Length + "/" + Full.Races.Count
                + ": " + string.Join(",", visibleRaces) + ")");
        var loose = rows.Where(row => row.Xeno != "").ToArray();
        Program.Check(loose.Select(row => row.Xeno).OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(new[] { "x_free", "x_mod", "x_orphan" })
                && loose.All(row => row.Loose && row.Race == "" && !row.Editable),
            "the actual roster shows every loaded xenotype without inventing a parent domain");
        // PM's measure/draw obligation now uses a real parent fold in the existing narrow
        // fixture, where the exact legal child is available. No historical board is instantiated.

        // No-pack HAR arrival through the REAL action chain: identity survives, zero writes.
        int selectionsBefore = settings.voicePackSelections.Count;
        SqueakVoicePackMode modeBefore = settings.voicePackMode;
        string swatchBefore = settings.uiSwatchId;
        float volumeBefore = settings.globalVolumeFactor;

        bool opened = DefinitionDirectoryFrame.Press(host, Page, "b-roster-hit#" + DefinitionDirectoryFrame.RowKey("Ratkin"));
        VoicePacksPageState st = source.ViewState;
        Program.Check(opened && st.HighlightedTarget == "Ratkin" && st.DetailOpen && st.SelectedScope == SqueakVoicePackScope.Race
                && st.SelectedRaceDefName == "Ratkin",
            "real roster hit opens the exact no-pack HAR race and selects its own domain");
        VoicePackDomainView? selected = host.Bindings.Get<VoicePackDomainView?>("selected-domain");
        Program.Check(selected != null && selected.Value.RaceDefName == "Ratkin"
                && selected.Value.CandidateCount == 0 && selected.Value.State == SqueakVoicePackDomainState.Available
                && host.Bindings.Get<bool>("b-target-no-packs"),
            "ResolveSelectedDomain answers the REAL empty state for the arrived race - no first-domain fallback");
        Arrange(host);
        selected = host.Bindings.Get<VoicePackDomainView?>("selected-domain");
        Program.Check(selected != null && selected.Value.RaceDefName == "Ratkin" && st.HighlightedTarget == "Ratkin",
            "identity does not drift across a second BuildView/arrange");
        Program.Check(settings.voicePackSelections.Count == selectionsBefore
                && settings.voicePackMode == modeBefore && settings.uiSwatchId == swatchBefore
                && Math.Abs(settings.globalVolumeFactor - volumeBefore) < 0.0001f,
            "navigation wrote NOTHING persisted: no selection, mode, swatch or volume change");

        // The FOUR xenotype states on the production chain.
        XenoArrival(source, settings, host, "x_free", null, SqueakVoicePackDomainState.Available, "loaded, no packs, no saved keys");
        XenoArrival(source, settings, host, "x_orphan", new[] { "us.gone" }, SqueakVoicePackDomainState.Orphan,
            "loaded, no packs, SAVED keys -> saved-choice-missing (old meaning kept)");
        XenoArrival(source, settings, host, "x_gone", new[] { "us.z" }, SqueakVoicePackDomainState.TargetUnavailable,
            "NOT loaded -> target not loaded (never rewritten to a lie)");
        ModsConfig.BiotechActive = false;
        XenoArrival(source, settings, host, "x_free", null, SqueakVoicePackDomainState.Dormant,
            "Biotech off -> dormant (the settings layer's own first answer)");
        ModsConfig.BiotechActive = true;

        // Chips + search through the host writes (display only). PM test-invariants item 3: the
        // browse section now CARRIES a real non-empty selection and proves its full content
        // survives every browse write - not an empty Count==0.
        settings.voicePackSelections.Add(new VoicePackSelectionRecord
        {
            scope = SqueakVoicePackScope.Race,
            raceDefName = "Human",
            xenotypeDefName = "",
            enabledPackKeys = new List<string> { "us.kiiro:call", "us.kiiro:idle" },
        });
        string selectionsBeforeBrowse = SelectionsSnapshot(settings);
        SqueakVoicePackMode modeBeforeBrowse = settings.voicePackMode;
        host.Bindings.Set("b-range", "HarHumanlike");
        var har = DefinitionDirectoryFrame.RosterRows(host, source, Arrange(host));
        Program.Check(DefinitionDirectoryFrame.RaceNames(har).SequenceEqual(new[] { "Ratkin", "RatkinWarrior" })
                && har.All(row => row.RaceIdentity is { IsHar: true, IsHumanlike: true, IsHuman: false }),
            "the real HAR-humanlike scope preserves framework identity without admitting other life kinds");
        host.Bindings.Set("b-range", "All");
        host.Bindings.Set("b-query", "coahuilite");
        var searched = DefinitionDirectoryFrame.RosterRows(host, source, Arrange(host));
        Program.Check(DefinitionDirectoryFrame.RaceNames(searched).SequenceEqual(new[] { "Ratkin", "RatkinWarrior", "Scyther" }),
            "All plus source search by package id finds the exact HAR family including Scyther");
        host.Bindings.Set("b-query", "");
        Program.Check(SelectionsSnapshot(settings) == selectionsBeforeBrowse
                && settings.voicePackMode == modeBeforeBrowse,
            "browse controls wrote nothing persisted: the SEEDED selection's identity and full key list survive");

        // A loose xeno's actual click retains its own target identity without inventing Human.
        string snapXenoOpen = SelectionsSnapshot(settings);
        var xeno = DefinitionDirectoryFrame.RosterRows(host, source, Arrange(host)).Single(row => row.Xeno == "x_mod" && row.Loose);
        bool xenoOpened = DefinitionDirectoryFrame.Press(host, Page, "b-roster-hit#" + DefinitionDirectoryFrame.RowKey(xeno.Key));
        Program.Check(xenoOpened && st.HighlightedTarget == xeno.Key && st.DetailOpen && xeno.Loose && !xeno.Editable
                && xeno.Domain.TargetDefName == "x_mod" && xeno.Domain.RaceDefName == "" && xeno.Domain.CandidateCount == 0
                && host.Bindings.Get<bool>("b-target-no-packs"),
            "a no-pack mod xenotype arrives with its exact target identity and a real empty state");
        Program.Check(SelectionsSnapshot(settings) == snapXenoOpen,
            "the xeno arrival wrote nothing persisted (content-identical selection set)");

        // CO review item 8: a REAL window lifecycle, not two getter reads. Dispose this host (the
        // window closed), build a NEW source + host over the same settings (the window reopened),
        // arrange AND draw it, and prove the lifecycle consumed the SAME published snapshot - the
        // directory was not re-collected, the facts did not drift, and the reopen drew the page.
        host.Dispose();
        var source2 = new UsKernelSettingsSource(settings);
        using UiHost host2 = UsKernelSettingsHost.Create(source2, new Metrics());
        host2.Bindings.Invoke("browse-definitions");
        host2.Bindings.Set("b-range", "All");
        Program.Check(ReferenceEquals(RaceDefinitionCatalog.Current, Full),
            "reopen reuses the SAME published snapshot instance (no re-collection on window lifecycle)");
        var reopened = DefinitionDirectoryFrame.RosterRows(host2, source2, DefinitionDirectoryFrame.Arrange(host2, Page));
        string[] reopenedRaces = DefinitionDirectoryFrame.RaceNames(reopened);
        Program.Check(Full.Races.Count == 9 && reopenedRaces.Length == 9 && reopenedRaces[0] == "Ratkin"
                && reopenedRaces.SequenceEqual(visibleRaces),
            "the reopened host projects the identical directory through the real pipeline");
        bool reopenedDrew = DefinitionDirectoryFrame.DrawSourceDetails(host2, source2, Page, "Ratkin", "Ratkin Race Pack");
        Program.Check(reopenedDrew, "the REBUILT host actually drew the reused directory's source details (real draw, not a getter)");
    }

    private static void XenoArrival(UsKernelSettingsSource source, GameSettings settings, UiHost host, string target,
        string[]? savedKeys, SqueakVoicePackDomainState want, string why)
    {
        if (savedKeys != null)
        {
            settings.voicePackSelections.Add(new VoicePackSelectionRecord
            {
                scope = SqueakVoicePackScope.Xenotype,
                raceDefName = "Human",
                xenotypeDefName = target,
                enabledPackKeys = new List<string>(savedKeys),
            });
        }

        string snap0 = SelectionsSnapshot(settings); // AFTER fixture seeding: the ARRIVAL must move nothing
        VoicePacksPageState st = source.ViewState;
        st.SelectedScope = SqueakVoicePackScope.Xenotype;
        st.SelectedRaceDefName = savedKeys != null ? "Human" : "";
        st.SelectedTargetName = target;
        st.DomainSelectionCanceled = false;
        // Domain state is deliberately separate from the visible roster: read the exact
        // selection contract with an explicit revision invalidation, not a retired board toggle.
        host.Invalidate();
        VoicePackDomainView? selected = host.Bindings.Get<VoicePackDomainView?>("selected-domain");
        Program.Check(selected != null && selected.Value.TargetDefName == target
                && selected.Value.State == want,
            "xeno state " + want + ": " + why + " (got " + (selected?.State.ToString() ?? "null") + ")");
        Program.Check(selected == null || string.Equals(selected.Value.RaceDefName, st.SelectedRaceDefName,
                StringComparison.Ordinal),
            "xeno state " + want + ": the race context is not rewritten");
        // PM test-invariants item 2: content BEFORE cleanup. The seeded record must still carry its
        // exact domain identity and its FULL key list, and the whole selection set must be
        // byte-identical to the pre-arrival snapshot (a rewrite of keys would pass a Count check
        // and would survive a later Clear - so Clear only happens AFTER the content is proven).
        if (savedKeys != null)
        {
            VoicePackSelectionRecord? rec = settings.voicePackSelections.FirstOrDefault(r =>
                r.scope == SqueakVoicePackScope.Xenotype && r.raceDefName == "Human"
                && r.xenotypeDefName == target);
            Program.Check(rec != null && rec.enabledPackKeys.Count == savedKeys.Length
                    && rec.enabledPackKeys.Zip(savedKeys, (a, b) => a == b).All(x => x),
                "xeno state " + want + ": the saved record kept its EXACT identity and full key list");
        }

        Program.Check(SelectionsSnapshot(settings) == snap0,
            "xeno state " + want + ": zero writes - the whole selection set is content-identical");
        if (savedKeys != null)
        {
            settings.voicePackSelections.Clear(); // fixture cleanup AFTER the content was proven
        }
    }

    private static string SelectionsSnapshot(GameSettings settings)
    {
        return string.Join(";", settings.voicePackSelections.Select(r =>
            r.scope + "|" + r.raceDefName + "|" + r.xenotypeDefName + "|" + string.Join(",", r.enabledPackKeys)));
    }

    private static UsDefinitionSnapshot Full = UsDefinitionSnapshot.Empty;

    private static UiLayoutSnapshot Arrange(UiHost host)
    {
        DefinitionDirectoryFrame.Arrange(host, Page);
        return DefinitionDirectoryFrame.Arrange(host, Page);
    }

}

// Use the production preparation path and the fixed carrier's public native execution owner.
// The existing checked-frame helper still rejects every unexpected recovery.
internal static class DefinitionDirectoryFrame
{
    internal static string RowKey(string identity)
        => BitConverter.ToString(System.Text.Encoding.UTF8.GetBytes(identity)).Replace("-", "");

    // The production Repeat owns what is laid out; join its bound payloads to the business
    // identities only after verifying that the exact corresponding row is arranged.
    internal static UsRosterTarget[] RosterRows(UiHost host, UsKernelSettingsSource source, UiLayoutSnapshot layout)
    {
        var rows = source.BuildView().Roster;
        return host.Bindings.Get<IReadOnlyList<string>>("b-roster-keys")
            .Select(key => {
                if (!layout.RectById.ContainsKey("b-roster-row#" + key))
                    throw new InvalidOperationException("Missing arranged roster row " + key);
                string identity = host.Bindings.Get<string>(UsWriteBindings.ItemKey("b-roster-keys", key, "payload"));
                return rows.Single(row => row.Key == identity);
            }).ToArray();
    }

    internal static string[] RaceNames(IEnumerable<UsRosterTarget> rows)
        => rows.Where(row => !row.Loose && row.Xeno == "").Select(row => row.Race).ToArray();

    internal static UiLayoutSnapshot Arrange(UiHost host, UiLayoutPoint size)
    {
        UsKernelSettingsHost.PreparePage(host, size);
        return host.MeasureAndArrange(size);
    }

    internal static void Draw(UiHost host, UiLayoutPoint size, EventType phase = EventType.Repaint,
        UiLayoutPoint? pointer = null)
    {
        Event? previous = Event.current;
        try
        {
            Event.current = new Event { type = phase, button = 0,
                mousePosition = VerseUiExecution.Point(pointer ?? new UiLayoutPoint(-1000, -1000)) };
            UsKernelSettingsHost.PreparePage(host, size);
            host.DrawChecked(new Rect(0f, 0f, size.X, size.Y));
        }
        finally { Event.current = previous; }
    }

    internal static bool TryWindowRect(UiHost host, UiLayoutPoint size, string id, out UiLayoutRect rect)
    {
        var layout = Arrange(host, size);
        UiNode? node = host.Session.GetNodeByElementId(id);
        if (layout.RectById.ContainsKey(id) && node != null && node.Rect.HasValue)
        {
            rect = Fl08PublicObservation.NodeWindowRect(host, node);
            return true;
        }
        rect = default;
        return false;
    }

    internal static bool Press(UiHost host, UiLayoutPoint size, string id)
    {
        Draw(host, size);
        UiNode? node = host.Session.GetNodeByElementId(id);
        if (node == null) return false;
        UiNode? parent = node.Parent;
        while (parent != null && parent.Kind != "Scroll") parent = parent.Parent;
        if (parent != null) host.Session.SetScrollTarget(id);
        else host.Session.ClearScrollTarget();
        Draw(host, size);
        if (!TryWindowRect(host, size, id, out UiLayoutRect rect)) return false;
        Draw(host, size, EventType.MouseDown, rect.Center);
        bool captured = host.Session.Interactions.CaptureOwner?.Node == node.Id.Key;
        Draw(host, size, EventType.MouseUp, rect.Center);
        return captured && !host.Session.Interactions.CaptureOwner.HasValue;
    }

    // UI-02 deliberately puts unambiguous source identity in target details, not in every list
    // row. Prove the same visible fact through the actual input and paint path of that target.
    internal static bool DrawSourceDetails(UiHost host, UsKernelSettingsSource source, UiLayoutPoint size,
        string identity, string expectedSource)
    {
        if (!Press(host, size, "b-roster-hit#" + RowKey(identity))
            || source.ViewState.HighlightedTarget != identity) return false;
        if (!host.Bindings.Get<bool>("b-details-open") && !Press(host, size, "b-details-toggle")) return false;
        host.Session.SetScrollTarget("b-path");
        Verse.Widgets.LabelTexts.Clear();
        Draw(host, size);
        return TryWindowRect(host, size, "b-path", out _)
            && Verse.Widgets.LabelTexts.Any(text => text.IndexOf(expectedSource, StringComparison.Ordinal) >= 0);
    }
}

/// <summary>
/// PM narrow/source addendum on the REAL production pair: a xenotype row with ONE quick-enable
/// candidate, a long display name, at the 760x524 policy viewport. The title and the chips must
/// share the action column's boundary (no intrusion into the enable switch), the enable press
/// must fire through the carrier's native input and write EXACTLY the (Xenotype, race, target,
/// pack-key) identity, and target details must SHOW the real package name in the recorded draw.
/// The normalized audio declaration and the native Def identities are fixture inputs to the
/// production catalog refresh and write funnel. This lane does not resolve or play game audio.
/// </summary>
internal static class NarrowXenoGeometryTests
{
    internal static void RunAll()
    {
        Console.WriteLine("[narrow] long xeno name + unique quick-enable at 760x524 on the real pair");
        // Directory: one HAR race (real package name), Human, one creature, the long xeno.
        // Keep the same three identities and one xenotype, now on the real loaded Def graph.
        // The current roster derives canonical Human and legal xenotype domains independently.
        DefDatabase<ThingDef>.Clear();
        DefDatabase<XenotypeDef>.Clear();
        DefDatabase<ThingDef>.Add(Fixtures.Pawn(new RatkinDef(), "Ratkin", "ratkin", ThingCategory.Pawn,
            typeof(Pawn), Fixtures.Humanlike(), Fixtures.RatkinPack()));
        ThingDef human = Fixtures.Pawn(new ThingDef(), "Human", "human", ThingCategory.Pawn,
            typeof(Pawn), Fixtures.Humanlike(), Fixtures.CorePack());
        ThingDefOf.Human = human;
        DefDatabase<ThingDef>.Add(human);
        DefDatabase<ThingDef>.Add(Fixtures.Pawn(new ThingDef(), "Wild_boar", "wild boar", ThingCategory.Pawn,
            typeof(Pawn), Fixtures.Animal(), Fixtures.CorePack()));
        var longXeno = new XenotypeDef { defName = "x_long",
            label = "Extremely Long Xenotype Designation For Narrow Geometry", modContentPack = Fixtures.BiotechPack() };
        DefDatabase<XenotypeDef>.Add(longXeno);
        ModsConfig.BiotechActive = true;
        RaceDefinitionCatalog.CollectAndPublish();

        // ONE valid production pack naming x_long (real validator + catalog refresh).
        DefDatabase<UsVoicePackDef>.Clear();
        var pack = new UsVoicePackDef { declaration = new UniversalSqueaker.Authoring.VoicePackDeclaration { Subject="Human", Child="x_long" } };
        pack.defName = "US_longpack";
        pack.label = "Long Pack";
        var packer = new ModContentPack("coahuilite.longpack", "Long Pack Maker");
        packer.ModMetaData = new ModMetaData("coahuilite.longpack");
        pack.modContentPack = packer;
        var sound = new SoundDef { context = Verse.Sound.SoundContext.MapOnly };
        sound.defName = "US_longsound";
        sound.subSounds = new List<Verse.Sound.SubSoundDef> { new Verse.Sound.SubSoundDef { onCamera = false, grains = new List<Verse.Sound.AudioGrain> { new Verse.Sound.AudioGrain() } } };
        pack.declaration.Entries.Add(new UniversalSqueaker.Authoring.VoiceEntry { Key="call", Action=CoreActions.Call, Sound="US_longsound" });
        DefDatabase<UsVoicePackDef>.Add(pack);
        ModsConfig.BiotechActive = true;
        var settings = new GameSettings();
        var builder=new UniversalSqueaker.Authoring.AudioInputBuilder(new UniversalSqueaker.Authoring.DefinitionCatalog(120,120,true));
        builder.AddPack(packer.PackageId,pack.defName,pack.declaration,new("Pawn", "", "Human", "x_long"),key=>packer.PackageId+"/"+key,packer.PackageId+":"+pack.defName);
        Program.Check(builder.Entries.Length==1,"current canonical audio normalization retains the exact fixture pack/domain");
        typeof(GameSettings).Assembly.GetType("UniversalSqueaker.VoicePackDirectory",true)!
            .GetMethod("Refresh",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.Invoke(null,new object[]{builder.Entries});
        // The roster's eligibility reads the runtime's exact domain, not just the browse pack
        // directory. Feed the same normalized entries into the existing runtime publisher.
        const System.Reflection.BindingFlags runtimeFlags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        typeof(SqueakerRuntime).GetField("audioInputs", runtimeFlags)!.SetValue(null, builder);
        typeof(SqueakerRuntime).GetMethod("RefreshAudio", runtimeFlags)!.Invoke(null, null);
        SqueakXenotypeCatalog.Refresh(settings);
        Console.WriteLine("  [catalog] xenotypePacks=" + SqueakXenotypeCatalog.Current.XenotypePacksByDefName.Count
            + " raceDefNames=" + SqueakXenotypeCatalog.Current.RaceDefNames.Count);
        Program.Check(SqueakXenotypeCatalog.Current.XenotypePacksByDefName.ContainsKey("x_long"),
            "the normalized fixture pack appears in the production read-side catalog");

        // PM evidence clarification A: the dormant leg must prove CONTENT PRESERVATION, not an
        // empty-set equality. Seed a non-empty OLD saved selection on an unrelated domain (the
        // Human RACE domain, two full keys - no pack supplies it, so it is the honest
        // saved-choice-missing shape) BEFORE any browse/press. x_long stays a live quick
        // candidate (its own Xenotype domain has no saved keys yet).
        settings.voicePackSelections.Add(new VoicePackSelectionRecord
        {
            scope = SqueakVoicePackScope.Race,
            raceDefName = "Human",
            xenotypeDefName = "",
            enabledPackKeys = new List<string> { "us.old:call", "us.old:idle" },
        });
        string oldSelectionsContent = "Race|Human||us.old:call,us.old:idle";

        var source = new UsKernelSettingsSource(settings);
        using UiHost host = UsKernelSettingsHost.Create(source, new Metrics());
        var narrow = new UiLayoutPoint(760f, 524f);
        host.Bindings.Invoke("browse-definitions");
        host.Bindings.Set("b-range", "All");
        // Preserve the old A/B geometry and paint obligation on the actual legal parent/child
        // domain. A taller viewport keeps both states free of the scrollbar's width change;
        // the actual 760x524 narrow case below still exercises scrolling and native input.
        // The adopted roster renders a localized domain kind and the raw fixture identity.
        // Keep the independent fixture expectation for the model as well as the complete drawn title.
        string childLabel = longXeno.label + " (" + human.label + ")";
        string childTitle = "　" + (string)"US.B.XenoKind".Translate() + " · " + childLabel;
        VerifyFoldGeometry(host, source, settings, new UiLayoutPoint(narrow.X, 960f), childLabel, childTitle);
        // The geometry obligation ends collapsed. Open through the real fold again for the
        // existing 760x524 title/enable and dormant round trip.
        if (!DefinitionDirectoryFrame.Press(host, narrow, "b-roster-fold#" + DefinitionDirectoryFrame.RowKey("Human"))
            || !source.ViewState.RosterExpanded.Contains("Human"))
            throw new InvalidOperationException("Human's real fold did not expand for the narrow input lane.");
        DefinitionDirectoryFrame.Arrange(host, narrow);

        // Locate the actual materialized control for this domain, never another equally wide
        // button or a retired private UiNative override.
        string key = DefinitionDirectoryFrame.RowKey("Human|x_long");
        string rowId = "b-roster-row#" + key;
        string titleId = "b-roster-name#" + key;
        string metaId = "b-roster-meta#" + key;
        string enableId = "b-roster-switch#" + key;
        string stateId = "b-roster-switch-state#" + key;
        host.Session.SetScrollTarget(rowId);

        // Record actual text paint; resolve the switch and its text from the arranged node IDs.
        var labelRects = Verse.Widgets.LabelRects;
        var labelTexts = Verse.Widgets.LabelTexts;
        var labelColors = Verse.Widgets.LabelColors;
        labelRects.Clear(); labelTexts.Clear(); labelColors.Clear();
        DefinitionDirectoryFrame.Draw(host, narrow);

        bool foundTitle = DefinitionDirectoryFrame.TryWindowRect(host, narrow, titleId, out UiLayoutRect title)
            && labelTexts.Contains(childTitle);

        Program.Check(foundTitle, "the long xenotype title is drawn on the narrow page");
        bool foundEnable = DefinitionDirectoryFrame.TryWindowRect(host, narrow, enableId, out UiLayoutRect enable);

        Program.Check(foundEnable, "the unique quick-enable button is drawn for the x_long row");
        // The adopted UI-02 puts the status and switch on the RIGHT. The entire action
        // column starts at the actual status caption, not just the clickable switch.
        bool foundState = DefinitionDirectoryFrame.TryWindowRect(host, narrow, stateId, out UiLayoutRect status);
        bool actionColumn = foundState && foundEnable && status.XMax <= enable.X + 0.5f;
        Program.Check(foundTitle && actionColumn && title.XMax <= status.X + 0.5f,
            "narrow geometry: the whole long title ends before the action column (title xMax " + title.XMax.ToString("F1")
                + " vs status x " + status.X.ToString("F1") + ", switch x " + enable.X.ToString("F1") + ") - no intrusion into the clickable band");

        // CO item 9: the current row's actual text must remain outside the switch column;
        // the source name itself is deliberately shown in the target's technical details.
        bool foundMeta = DefinitionDirectoryFrame.TryWindowRect(host, narrow, metaId, out UiLayoutRect meta);
        string metaText = host.Bindings.Get<string>(UsWriteBindings.ItemKey("b-roster-keys", key, "meta"));
        bool metaClear = foundMeta && labelTexts.Contains(metaText) && actionColumn && meta.XMax <= status.X + 0.5f;
        // Source DISPLAY (PM item 3): the exact target's REAL source must be drawn, not merely searchable.
        bool showsName = DefinitionDirectoryFrame.DrawSourceDetails(host, source, narrow, "Ratkin", "Ratkin Race Pack");
        Program.Check(showsName, "the race target SHOWS the real package name in the recorded details draw (display, not only search)");
        bool back = DefinitionDirectoryFrame.Press(host, narrow, "voice-detail-back");
        bool showsXenoSource = back && DefinitionDirectoryFrame.DrawSourceDetails(host, source, narrow, "Human|x_long", "Biotech [Ludeon.RimWorld.Biotech]");
        Program.Check(showsXenoSource,
            "the xeno target carries its OWN source caption (Biotech) in the recorded details draw - not borrowed from a race row");
        Program.Check(metaClear,
            "narrow geometry: the painted xeno row metadata stays outside the action column (meta xMax "
                + meta.XMax.ToString("F1") + " vs status x " + status.X.ToString("F1") + ")");
        // Return through the real compact detail Back before testing the dormant/enable leg.
        if (source.ViewState.DetailOpen && !DefinitionDirectoryFrame.Press(host, narrow, "voice-detail-back"))
            throw new InvalidOperationException("The target details could not return to the roster.");

        // PM dormant-contract leg: with Biotech OFF the xeno axis offers NO quick-enable exit -
        // the enable button must be GONE from the real draw while the directory row itself, its
        // supply count and every saved fact stay complete (dormant is a display gate on the
        // candidate, never a data loss). Then back ON for the positive press below.
        string selectionsBeforeDormant = string.Join(";", settings.voicePackSelections.Select(r =>
            r.scope + "|" + r.raceDefName + "|" + r.xenotypeDefName + "|" + string.Join(",", r.enabledPackKeys)));
        ModsConfig.BiotechActive = false;
        host.Bindings.Set("b-range", "All");
        DefinitionDirectoryFrame.Draw(host, narrow);
        bool enableGone = DefinitionDirectoryFrame.TryWindowRect(host, narrow, titleId, out _)
            && !DefinitionDirectoryFrame.TryWindowRect(host, narrow, enableId, out _);

        Program.Check(enableGone, "Biotech off: no quick-enable button is drawn on the xeno row (dormant exit gate)");
        string offSnapshot = string.Join(";", settings.voicePackSelections.Select(r =>
            r.scope + "|" + r.raceDefName + "|" + r.xenotypeDefName + "|" + string.Join(",", r.enabledPackKeys)));
        Program.Check(offSnapshot == selectionsBeforeDormant && offSnapshot == oldSelectionsContent,
            "Biotech off: the NON-EMPTY old record (Race|Human + both keys) survives byte-for-byte; "
                + "no quick candidate was collected and no write happened");
        Program.Check(settings.voicePackMode == SqueakVoicePackMode.Fallback,
            "Biotech off kept the sound-source mode (dormant is an environment answer, not a policy change)");
        VoicePackSelectionRecord? offRaceRecord = settings.voicePackSelections.FirstOrDefault(r =>
            r.scope == SqueakVoicePackScope.Race && r.raceDefName == "Human");
        Program.Check(offRaceRecord != null && offRaceRecord.enabledPackKeys.Count == 2
                && offRaceRecord.enabledPackKeys[0] == "us.old:call" && offRaceRecord.enabledPackKeys[1] == "us.old:idle",
            "Biotech off: the old record's FULL enabled keys are intact (field-level, not just a set string)");
        ModsConfig.BiotechActive = true;
        host.Bindings.Set("b-range", "All");
        host.Session.SetScrollTarget(rowId);
        DefinitionDirectoryFrame.Draw(host, narrow);

        // One native down/up through the fixed FL adapter, with the exact control as capture
        // owner and exactly one business revision. An absent switch cannot enable another row.
        bool firedOnce = false;
        if (DefinitionDirectoryFrame.TryWindowRect(host, narrow, enableId, out enable))
        {
            string owner = host.Session.GetNodeByElementId(enableId)!.Id.Key;
            int revision = host.Session.ContentRevision;
            DefinitionDirectoryFrame.Draw(host, narrow, EventType.MouseDown, enable.Center);
            bool captured = host.Session.Interactions.CaptureOwner?.Node == owner;
            DefinitionDirectoryFrame.Draw(host, narrow, EventType.MouseUp, enable.Center);
            firedOnce = captured && !host.Session.Interactions.CaptureOwner.HasValue
                && host.Session.ContentRevision == revision + 1;
        }
        Program.Check(firedOnce, "the enable press fired exactly once through the real native control");
        VoicePackSelectionRecord? record = settings.voicePackSelections.FirstOrDefault(r =>
            r.scope == SqueakVoicePackScope.Xenotype && r.xenotypeDefName == "x_long");
        Program.Check(settings.voicePackSelections.Count == 2 && record != null
                && record.raceDefName == "Human"
                && record.enabledPackKeys.Count == 1
                && record.enabledPackKeys[0] == "coahuilite.longpack:US_longpack",
            "the press wrote EXACTLY the (Xenotype, Human, x_long, pack key) identity - one NEW domain record");
        VoicePackSelectionRecord? oldStill = settings.voicePackSelections.FirstOrDefault(r =>
            r.scope == SqueakVoicePackScope.Race && r.raceDefName == "Human");
        Program.Check(oldStill != null && oldStill.enabledPackKeys.Count == 2
                && oldStill.enabledPackKeys[0] == "us.old:call" && oldStill.enabledPackKeys[1] == "us.old:idle",
            "the ON press added its exact domain WITHOUT touching the old record's identity or keys");
        Program.Check(settings.voicePackMode == SqueakVoicePackMode.Fallback,
            "and the sound-source mode is untouched");
    }

    private sealed class FoldFrame
    {
        internal UsRosterTarget[] Rows = Array.Empty<UsRosterTarget>();
        internal UiLayoutRect Parent, Following, Repeat, ScrollContent;
        internal UiLayoutRect? Child;
        internal UiNode ParentNode = null!, FollowingNode = null!;
        internal bool Expanded, ChildTitleArranged;
        internal int TitlePaints;
    }

    private static void VerifyFoldGeometry(UiHost host, UsKernelSettingsSource source, GameSettings settings,
        UiLayoutPoint size, string expectedLabel, string expectedTitle)
    {
        const string parent = "Human", child = "Human|x_long", following = "Wild_boar";
        string Row(string identity) => "b-roster-row#" + DefinitionDirectoryFrame.RowKey(identity);
        string fold = "b-roster-fold#" + DefinitionDirectoryFrame.RowKey(parent);
        string childKey = DefinitionDirectoryFrame.RowKey(child);
        string[] closedKeys = { "Ratkin", parent, following };
        string[] openKeys = { "Ratkin", parent, child, following };
        bool Close(float a, float b) => Math.Abs(a - b) < 0.01f;
        string Saved() => string.Join(";", settings.voicePackSelections.Select(r =>
            r.scope + "|" + r.raceDefName + "|" + r.xenotypeDefName + "|" + string.Join(",", r.enabledPackKeys)));
        IEnumerable<UiElementSpec> Declarations(UiElementSpec spec)
        {
            yield return spec;
            foreach (var nested in spec.Children)
                foreach (var one in Declarations(nested)) yield return one;
        }
        var repeat = host.Manifest.Roots.SelectMany(Declarations).Single(spec => spec.Id == "b-roster-rows");
        if (!repeat.TryGetNumber("Gap", out float gap))
            throw new InvalidOperationException("The actual roster Repeat has no declared row gap.");

        FoldFrame Capture()
        {
            // Anchor the same list origin for each real repaint. Capture value rectangles
            // now, rather than retain a view over engine-owned layout state across folds.
            DefinitionDirectoryFrame.Arrange(host, size);
            host.Session.ClearScrollTarget();
            host.SetScrollPosition("voice-list-scroll", UiLayoutPoint.Zero);
            Verse.Widgets.LabelTexts.Clear();
            Verse.Widgets.LabelRects.Clear();
            Verse.Widgets.LabelColors.Clear();
            DefinitionDirectoryFrame.Draw(host, size);
            var layout = DefinitionDirectoryFrame.Arrange(host, size);
            bool arrangedChild = layout.RectById.TryGetValue(Row(child), out UiLayoutRect childRect);
            return new FoldFrame {
                Rows = DefinitionDirectoryFrame.RosterRows(host, source, layout),
                Parent = layout.RectById[Row(parent)], Following = layout.RectById[Row(following)],
                Repeat = layout.RectById["b-roster-rows"], ScrollContent = layout.ScrollContents["voice-list-scroll"],
                Child = arrangedChild ? childRect : (UiLayoutRect?)null,
                ParentNode = host.Session.GetNodeByElementId(Row(parent))!,
                FollowingNode = host.Session.GetNodeByElementId(Row(following))!,
                Expanded = source.ViewState.RosterExpanded.Contains(parent),
                ChildTitleArranged = arrangedChild && layout.RectById.ContainsKey("b-roster-name#" + childKey)
                    && host.Bindings.Get<string>(UsWriteBindings.ItemKey("b-roster-keys", childKey, "title")) == expectedTitle,
                TitlePaints = Verse.Widgets.LabelTexts.Count(text => text == expectedTitle)
            };
        }

        string saved = Saved();
        SqueakVoicePackMode mode = settings.voicePackMode;
        string swatch = settings.uiSwatchId;
        float volume = settings.globalVolumeFactor;
        FoldFrame closed = Capture();
        Program.Check(!closed.Expanded && !closed.Child.HasValue && !closed.ChildTitleArranged
                && closed.Rows.Select(row => row.Key).SequenceEqual(closedKeys),
            "collapsed real roster has exactly Ratkin/Human/Wild_boar and no invented child row");

        bool opened = DefinitionDirectoryFrame.Press(host, size, fold);
        FoldFrame expanded = Capture();
        var childRow = expanded.Rows.SingleOrDefault(row => row.Key == child);
        Program.Check(opened && expanded.Expanded && expanded.Child.HasValue && expanded.ChildTitleArranged
                && expanded.Rows.Select(row => row.Key).SequenceEqual(openKeys)
                && childRow != null && childRow.Race == parent && childRow.Xeno == "x_long" && !childRow.Loose && childRow.Editable
                && childRow.Domain.Scope == SqueakVoicePackScope.Xenotype && childRow.Domain.RaceDefName == parent
                && childRow.Domain.TargetDefName == "x_long" && childRow.Label == expectedLabel,
            "one real Human fold inserts exactly its legal named Xenotype row, immediately before the same following race");

        bool shut = DefinitionDirectoryFrame.Press(host, size, fold);
        FoldFrame restored = Capture();
        UiLayoutRect inserted = expanded.Child.GetValueOrDefault();
        float delta = inserted.Height + gap;
        float followingDelta = expanded.Following.Y - closed.Following.Y;
        float repeatDelta = expanded.Repeat.Height - closed.Repeat.Height;
        float contentDelta = expanded.ScrollContent.Height - closed.ScrollContent.Height;
        Program.Check(opened && shut && expanded.Child.HasValue && inserted.Height > 0f
                && Close(closed.Parent.Width, expanded.Parent.Width) && Close(closed.ScrollContent.Width, expanded.ScrollContent.Width)
                && closed.Parent == expanded.Parent && Close(closed.Following.Height, expanded.Following.Height)
                && Close(closed.Following.Y - closed.Parent.YMax, gap)
                && Close(inserted.Y - expanded.Parent.YMax, gap) && Close(expanded.Following.Y - inserted.YMax, gap)
                && Close(followingDelta, delta) && Close(repeatDelta, delta) && Close(contentDelta, delta)
                && !restored.Expanded && !restored.Child.HasValue && restored.Rows.Select(row => row.Key).SequenceEqual(closedKeys)
                && restored.Parent == closed.Parent && restored.Following == closed.Following
                && restored.Repeat == closed.Repeat && restored.ScrollContent == closed.ScrollContent
                && ReferenceEquals(closed.ParentNode, expanded.ParentNode) && ReferenceEquals(closed.ParentNode, restored.ParentNode)
                && ReferenceEquals(closed.FollowingNode, expanded.FollowingNode) && ReferenceEquals(closed.FollowingNode, restored.FollowingNode),
            "exact fold geometry: inserted row height+declared gap = later row/Repeat/scroll height delta; collapse restores all ("
                + "row=" + inserted.Height.ToString("F2") + ", gap=" + gap.ToString("F2") + ", delta=" + delta.ToString("F2")
                + ", following=" + followingDelta.ToString("F2") + ", repeat=" + repeatDelta.ToString("F2")
                + ", scroll=" + contentDelta.ToString("F2") + ", widths=" + closed.ScrollContent.Width + "/" + expanded.ScrollContent.Width + ")");
        Program.Check(opened && shut && expanded.ChildTitleArranged && !restored.ChildTitleArranged
                && closed.TitlePaints == 0 && expanded.TitlePaints == 1 && restored.TitlePaints == 0
                && Saved() == saved && settings.voicePackMode == mode && settings.uiSwatchId == swatch
                && Math.Abs(settings.globalVolumeFactor - volume) < 0.0001f,
            "verified exact child title paints once only while its real Human fold is open, and all saved values remain unchanged ("
                + closed.TitlePaints + "/" + expanded.TitlePaints + "/" + restored.TitlePaints + ")");
    }
}

internal sealed class Metrics : ITextMetrics
{
    public float MeasureText(string text, UiFont font, float width)
    {
        float need = MeasureWidth(text, font);
        if (need <= 0f) return LineHeight(font);
        int lines = (int)Math.Ceiling(need / Math.Max(1f, width));
        return lines * LineHeight(font);
    }

    public float MeasureWidth(string text, UiFont font)
    {
        float em = font switch
        {
            UiFont.Tiny => 12f,
            UiFont.Medium => 18f,
            _ => 16f,
        };

        float units = 0f;
        foreach (char c in text ?? "")
        {
            units += IsWide(c) ? 2f : 1f;
        }

        return units * em * 0.5f;
    }

    private static float LineHeight(UiFont font) => font switch
    {
        UiFont.Tiny => 18f,
        UiFont.Medium => 30f,
        _ => 21.33333f,
    };

    private static bool IsWide(char c)
    {
        return c >= '\u2E80' && (
            c <= '\u303F'
            || (c >= '\u3400' && c <= '\u4DBF')
            || (c >= '\u4E00' && c <= '\u9FFF')
            || (c >= '\uAC00' && c <= '\uD7AF')
            || (c >= '\uF900' && c <= '\uFAFF')
            || (c >= '\uFF00' && c <= '\uFF60')
            || (c >= '\uFFE0' && c <= '\uFFE6'));
    }
}
