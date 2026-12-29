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
