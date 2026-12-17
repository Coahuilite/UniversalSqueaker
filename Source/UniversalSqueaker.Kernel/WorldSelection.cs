using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace UniversalSqueaker;

// In 1.7 the world selector invokes feedback *before* it commits membership. A request,
// a suppressed click, or a selection made silently by another mod must not produce a voice.
[HarmonyPatch]
internal static class WorldSelection
{
    private static readonly MethodInfo? Selection = AccessTools.Method(typeof(WorldSelector), nameof(WorldSelector.Select),
        new[] { typeof(WorldObject), typeof(bool) });
    internal static readonly MethodInfo? Feedback = AccessTools.Method(typeof(WorldSelector), "PlaySelectionSoundFor",
        new[] { typeof(WorldObject) });
    internal static bool Ready => Selection != null && Feedback != null;
    private static bool Prepare() => Ready;
    private static MethodBase TargetMethod() => Selection!;

    private sealed class Attempt
    {
        internal readonly WorldSelector Selector;
        internal readonly WorldObject Requested;
        internal readonly long Operation;
        internal readonly bool FeedbackRequested;
        internal bool Confirmed;
        internal Attempt(WorldSelector selector, WorldObject requested, bool feedbackRequested, long operation)
        { Selector = selector; Requested = requested; FeedbackRequested = feedbackRequested; Operation = operation; }
    }

    [ThreadStatic] private static Stack<Attempt>? attempts;
    internal static void Reset() => attempts?.Clear();

    private static void Prefix(WorldSelector __instance, WorldObject __0, bool __1, out Attempt __state)
    {
        long operation = attempts?.Count > 0 ? attempts.Peek().Operation : UsInteractionObservation.NewRoot();
        __state = new Attempt(__instance, __0, __1, operation);
        (attempts ??= new Stack<Attempt>()).Push(__state);
    }

    internal static void Observe(WorldSelector selector, WorldObject subject)
    {
        if (attempts?.Count > 0 && ReferenceEquals(attempts.Peek().Selector, selector)
            && ReferenceEquals(attempts.Peek().Requested, subject)) attempts.Peek().Confirmed = true;
    }

    private static void Postfix(WorldSelector __instance, bool __runOriginal, Attempt? __state)
    {
        if (__runOriginal && __state is { Confirmed: true, FeedbackRequested: true }
            && attempts?.Count > 0 && ReferenceEquals(attempts.Peek(), __state) && __instance.IsSelected(__state.Requested))
            SqueakerRuntime.Selected(new NativeSubject(__state.Requested), __state.Operation);
    }

    private static void Finalizer(Attempt? __state)
    {
        if (attempts?.Count > 0 && ReferenceEquals(attempts.Peek(), __state)) attempts.Pop();
    }
}

[HarmonyPatch]
internal static class WorldSelectionFeedback
{
    private static bool Prepare() => WorldSelection.Ready;
    private static MethodBase TargetMethod() => WorldSelection.Feedback!;
    private static void Postfix(WorldSelector __instance, WorldObject __0, bool __runOriginal)
    {
        if (__runOriginal) WorldSelection.Observe(__instance, __0);
    }
}

[HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.Remove), typeof(WorldObject))]
internal static class WorldObjectRemoval
{
    private static void Postfix(WorldObject __0, bool __runOriginal)
    {
        if (__runOriginal && __0 != null) SqueakerRuntime.Departed(new NativeSubject(__0));
    }
}
