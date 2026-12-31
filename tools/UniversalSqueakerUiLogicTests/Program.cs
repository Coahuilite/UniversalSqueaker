using System;
using System.Collections.Generic;
using UniversalSqueaker;

namespace UniversalSqueaker.UiLogicTests;

/// <summary>
/// Self-contained gate for production ActionPresentations, EN/ZH Keyed localization parity,
/// Source US.* key references, and Icespar layout style integrity.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        try
        {
            VerifyActionPresentations();
            VerifyAssignmentGuidance();
            UiSourceInvariantTests.RunAll();
            Console.WriteLine("ALL GREEN");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
    }

    private static void VerifyAssignmentGuidance()
    {
        var pack = new SettingsPack("voice", "Voice", false, true, HasBoundSounds: true);
        var target = new SettingsTarget(SettingsKind.Pawn, "TestPawn");
        var fresh = new SettingsDomain(target, "Test", "", true, [pack]);
        var chosen = fresh with { HasSelectionRecord = true };
        Assert(fresh.Guide == PackGuide.Assign, "An available, undecided target needs an invitation");
        Assert(chosen.Guide == PackGuide.None, "Explicitly empty stays quiet");
        Assert((fresh with { Editable = false }).Guide == PackGuide.None, "No actionable button on a read-only target");
        Assert((fresh with { Packs = [pack with { HasBoundSounds = false }] }).Guide == PackGuide.None, "No usable sounds");
        var missing = pack with { Key = "gone", Selected = true, Available = false, Missing = true };
        Assert((chosen with { Packs = [missing] }).Guide == PackGuide.None, "No replacement available");
        Assert((chosen with { Packs = [missing, pack] }).Guide == PackGuide.Replace, "Repair a missing selection");
        var assigned = pack with { Selected = true };
        Assert((chosen with { Packs = [missing, assigned, pack] }).Guide == PackGuide.None,
            "A working selection suppresses invitations for alternatives");
        Assert((chosen with { Packs = [missing with { Missing = false }, pack] }).Guide == PackGuide.None,
            "Temporarily unavailable does not imply missing");
    }

    private static void VerifyActionPresentations()
    {
        Assert(ActionPresentations.Count == CoreActions.All.Count && ActionPresentations.Count == 15,
            "ActionPresentations must cover all 15 official actions (got " + ActionPresentations.Count + ")");

        var seenDisplayKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string action in CoreActions.All)
        {
            Assert(ActionPresentations.IsKnown(action), "ActionPresentations.IsKnown true for official action: " + action);
            ActionPresentation presentation = ActionPresentations.Get(action);
            Assert(presentation.Key == action, "ActionPresentation key round-trips: " + action);
            Assert(presentation.DisplayKey.StartsWith("US.Action.", StringComparison.Ordinal),
                "ActionPresentation DisplayKey uses US.Action.* namespace: " + presentation.DisplayKey);
            Assert(seenDisplayKeys.Add(presentation.DisplayKey),
                "ActionPresentation DisplayKey is unique: " + presentation.DisplayKey);
        }

        Assert(!ActionPresentations.IsKnown("us.core/NotARealAction"),
            "ActionPresentations.IsKnown rejects unknown action");
        bool threw = false;
        try { _ = ActionPresentations.Get("us.core/NotARealAction"); }
        catch (ArgumentException) { threw = true; }
        Assert(threw, "ActionPresentations.Get throws ArgumentException for unknown action");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
