using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>These two hooks implement one capability. Never install a half observer.</summary>
internal static class UsSelectObservation
{
    internal const string FactKey = "us.core/SelectEvent";
    internal static readonly MethodInfo? Selection = AccessTools.Method(typeof(Selector), "SelectInternal",
        new[] { typeof(object), typeof(bool), typeof(bool) });
    internal static readonly MethodInfo? Feedback = AccessTools.Method(typeof(Selector), "PlaySelectionSoundFor", new[] { typeof(object) });
    internal static bool Ready => Selection != null && Feedback != null;
    internal static string FailureReason => "SelectObservationUnavailable:MissingTarget:"
        + (Selection == null ? "RimWorld.Selector.SelectInternal(object,bool,bool)" : "")
        + (Selection == null && Feedback == null ? ";" : "")
        + (Feedback == null ? "RimWorld.Selector.PlaySelectionSoundFor(object)" : "");
    private static bool reported;

    internal static bool Prepare()
    {
        if (Ready) return true;
        if (!reported)
        {
            reported = true;
            SqueakLog.CapabilityUnavailableKnown("SelectObservation", FactKey, FailureReason);
        }
        return false;
    }

    internal static IEnumerable<FactDiagnostic> Diagnostics
    {
        get
        {
            if (!Ready) yield return new FactDiagnostic(FactKey, "SelectObservation", FailureReason);
        }
    }
}

/// <summary>Observe the resolved feedback recipient, then verify the selector's committed membership.
/// SelectInternal/PlaySelectionSoundFor: installed 1.6.4871 and the 1.7.5028 rev893 reference.
/// No independent duplicate-selection policy: only actual upstream feedback is consumed.</summary>
[HarmonyPatch]
public static class Patch_Selector_Select
{
    internal sealed class Attempt
    {
        internal readonly Selector Selector;
        internal readonly bool FeedbackRequested;
        internal readonly long Root;
        internal object? FeedbackSubject;
        internal Attempt(Selector selector, bool feedback, long root) { Selector = selector; FeedbackRequested = feedback; Root = root; }
    }
    [ThreadStatic] private static Stack<Attempt>? attempts;

    private static bool Prepare() => UsSelectObservation.Prepare();
    private static MethodBase TargetMethod() => UsSelectObservation.Selection!;

    private static void Prefix(Selector __instance, bool __1, out Attempt __state)
    {
        __state = new Attempt(__instance, __1, attempts?.Count > 0 ? attempts.Peek().Root : UsInteractionObservation.NewRoot());
        (attempts ??= new Stack<Attempt>()).Push(__state);
    }

    internal static void ObserveFeedback(Selector selector, object subject)
    {
        if (attempts?.Count > 0 && ReferenceEquals(attempts.Peek().Selector, selector))
            attempts.Peek().FeedbackSubject = subject;
    }

    private static void Postfix(Selector __instance, bool __runOriginal, Attempt? __state)
    {
        if (!__runOriginal) return;
        // The actual feedback call resolves proxies. Membership alone is not feedback evidence.
        if (__state?.FeedbackRequested == true && __state.FeedbackSubject is Pawn pawn && __instance.IsSelected(pawn))
            CompSqueaker.For(pawn)?.Notify_Select(UsInteractionObservation.Accepted(UsSelectObservation.FactKey, __state.Root));
#if US_SPLIT_KERNEL
        else if (__state?.FeedbackRequested == true && __state.FeedbackSubject is Thing thing and not Pawn
            && __instance.IsSelected(thing))
            SqueakerRuntime.Selected(new NativeSubject(thing), __state.Root);
#endif
    }

    private static Exception? Finalizer(Exception? __exception, Attempt? __state)
    {
        if (attempts?.Count > 0 && ReferenceEquals(attempts.Peek(), __state)) attempts.Pop();
        return __exception;
    }
}

[HarmonyPatch]
public static class Patch_Selector_Feedback
{
    private static bool Prepare() => UsSelectObservation.Prepare();
    private static MethodBase TargetMethod() => UsSelectObservation.Feedback!;
    private static void Postfix(Selector __instance, object __0, bool __runOriginal)
    {
        if (__runOriginal) Patch_Selector_Select.ObserveFeedback(__instance, __0);
    }
}
