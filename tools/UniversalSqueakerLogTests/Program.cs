using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UniversalSqueaker;
using Verse;

namespace UniversalSqueaker.LogCharacterization;

/// <summary>
/// Consumer-facing logging contract for active fmt=1/fmt=2 events and fmt=3 SqueakProductionProtocol
/// (failure visibility, capture short-circuiting, sanitization, rolling 1024-key once-budget, and sink fault isolation).
/// </summary>
internal static class Program
{
#if US_RELEASE
    private const string Build = "release";
#else
    private const string Build = "dev";
#endif
    private const string BuildId = "0.0.0+char";
    private const string Prefix = "[UniversalSqueaker.Kernel] ";
#if US_DEV
    private static bool AutoEnablesDevLogging => true;
#else
    private static bool AutoEnablesDevLogging => false;
#endif

    private static int failures;

    private static int Main()
    {
        VerifyActiveLegacyEvents();
        VerifyOnceSemanticsAndLimit();
        VerifyDisabledModeGate();
        VerifySilentFailureBoundary();
        VerifyEncodingAndSanitization();
        VerifyInvalidLoggingModeFallsBackToAuto();
        VerifyFmt3KernelResponseContract();
        VerifyFmt3ProductionFailuresAndRollingBudget();
        VerifyResponseTraceThrottle();

        if (failures == 0)
        {
            Console.WriteLine($"SqueakLog characterization passed (build={Build}, autoDev={AutoEnablesDevLogging}, active fmt=1/2 + fmt=3 production protocol).");
            return 0;
        }

        Console.Error.WriteLine($"SqueakLog characterization failed: {failures} assertion(s).");
        return 1;
    }

    private static void VerifyActiveLegacyEvents()
    {
        Reset(SqueakDevLoggingMode.Enabled);
        SqueakLog.StartupIdentity();
        SqueakLog.StartupReady(32);
        SqueakLog.LoggingModeChanged(SqueakDevLoggingMode.Enabled, true);
        SqueakLog.LoggingModeChanged(SqueakDevLoggingMode.Disabled, false);
        SqueakLog.LoggingModeChanged(SqueakDevLoggingMode.Auto, true);
        SqueakLog.LoggingModeChanged(SqueakDevLoggingMode.Auto, false);
        SqueakLog.CatalogRefreshFailed(new Exception("catalog failed"));
        SqueakLog.PackRejected("coahuilite.universalsqueaker:US_Example", 2);
        SqueakLog.SettingsOrigin(SqueakSettingsOrigin.FreshCreated);
        SqueakLog.CompAutoAttached("RaceA");
        SqueakLog.CompAttachSkipped("RaceMissing", "race_not_found");
        SqueakLog.CompAttachFailed(new Exception("attach failed"));

        AssertLines(nameof(VerifyActiveLegacyEvents),
            D("info", "daily", "mod.start.identity", $"Universal Squeaker started with {Build} build {BuildId}."),
            D("info", "daily", "mod.start.ready", "Universal Squeaker startup completed.", trailing: " count=32"),
            D("info", "daily", "logging.mode.enabled", "Detailed diagnostic logging is enabled.", trailing: " enabled=true"),
            D("info", "daily", "logging.mode.disabled", "Detailed diagnostic logging is disabled.", trailing: " enabled=false"),
            D("info", "daily", "logging.mode.auto_enabled", "Detailed diagnostic logging is enabled by Auto mode.", trailing: " enabled=true"),
            D("info", "daily", "logging.mode.auto_disabled", "Detailed diagnostic logging is disabled by Auto mode.", trailing: " enabled=false"),
            D("error", "daily", "voicepack.catalog.refresh_failed", "VoicePack catalog refresh failed. error=System.Exception: catalog failed", trailing: " ex_type=System.Exception ex_msg=catalog%20failed"),
            D("warning", "daily", "voicepack.pack.rejected", "A VoicePack was rejected. pack=coahuilite.universalsqueaker:US_Example reason=duplicate_key count=2", pack: "coahuilite.universalsqueaker:US_Example", trailing: " reason=duplicate_key count=2"),
            V2("info", "daily", "settings.origin", "Mod settings origin: FreshCreated.", trailing: " settings_origin=FreshCreated"),
            V2("info", "daily", "voicepack.comp.auto_attached", "VoicePack comp auto-attached to race RaceA.", race: "RaceA"),
            V2("warning", "daily", "voicepack.comp.attach_skipped", "VoicePack comp auto-attach skipped for race RaceMissing (race_not_found).", race: "RaceMissing", trailing: " reason=race_not_found"),
            V2("warning", "daily", "voicepack.comp.attach_failed", "VoicePack comp auto-attach failed. error=System.Exception: attach failed", trailing: " ex_type=System.Exception ex_msg=attach%20failed"));
    }

    private static void VerifyOnceSemanticsAndLimit()
    {
        Reset(SqueakDevLoggingMode.Enabled);
        SqueakLog.PackRejected("p1", 1);
        SqueakLog.PackRejected("p1", 2);
        SqueakLog.PackRejected("p2", 1);
        SqueakLog.SettingsOrigin(SqueakSettingsOrigin.LoadedFromFile);
        SqueakLog.SettingsOrigin(SqueakSettingsOrigin.FreshCreated);
        AssertLines(nameof(VerifyOnceSemanticsAndLimit),
            D("warning", "daily", "voicepack.pack.rejected", "A VoicePack was rejected. pack=p1 reason=duplicate_key count=1", pack: "p1", trailing: " reason=duplicate_key count=1"),
            D("warning", "daily", "voicepack.pack.rejected", "A VoicePack was rejected. pack=p2 reason=duplicate_key count=1", pack: "p2", trailing: " reason=duplicate_key count=1"),
            V2("info", "daily", "settings.origin", "Mod settings origin: LoadedFromFile.", trailing: " settings_origin=LoadedFromFile"));

        SqueakLog.ResetSession();
        Verse.Log.Reset();
        SqueakLog.PackRejected("p1", 1);
        SqueakLog.SettingsOrigin(SqueakSettingsOrigin.FreshCreated);
        AssertLines(nameof(VerifyOnceSemanticsAndLimit) + " reset",
            D("warning", "daily", "voicepack.pack.rejected", "A VoicePack was rejected. pack=p1 reason=duplicate_key count=1", pack: "p1", trailing: " reason=duplicate_key count=1"),
            V2("info", "daily", "settings.origin", "Mod settings origin: FreshCreated.", trailing: " settings_origin=FreshCreated"));

        Reset(SqueakDevLoggingMode.Enabled);
        for (int i = 0; i < 1024; i++) SqueakLog.PackRejected("cap" + i, 1);
        SqueakLog.PackRejected("p1", 1);
        SqueakLog.PackRejected("cap0", 1);
        AssertEqual(1026, Verse.Log.Captured.Count, nameof(VerifyOnceSemanticsAndLimit) + " 1024-cap reclamation count");
    }

    private static void VerifyDisabledModeGate()
    {
        Reset(SqueakDevLoggingMode.Disabled);
        SqueakLog.StartupIdentity();
        SqueakLog.PackRejected("p1", 1);
        SqueakLog.SettingsOrigin(SqueakSettingsOrigin.FreshCreated);

        AssertLines(nameof(VerifyDisabledModeGate),
            Human("info", $"Universal Squeaker started with {Build} build {BuildId}."),
            Human("warning", "A VoicePack was rejected. pack=p1 reason=duplicate_key count=1"),
            Human("info", "Mod settings origin: FreshCreated."));
    }

    private static void VerifySilentFailureBoundary()
    {
        Reset(SqueakDevLoggingMode.Enabled);
        MethodInfo? emit = typeof(SqueakLog).GetMethod("Emit", BindingFlags.NonPublic | BindingFlags.Static);
        if (emit == null)
        {
            Fail(nameof(VerifySilentFailureBoundary) + ": Emit method was not found.");
            return;
        }
        try { emit.Invoke(null, new object[] { (SqueakLogEvent)999, default(SqueakLogData), false }); }
        catch (Exception ex) { Fail(nameof(VerifySilentFailureBoundary) + ": Emit escaped " + ex.GetType().FullName + "."); }
        AssertEqual(0, Verse.Log.Captured.Count, nameof(VerifySilentFailureBoundary) + " unknown enum output");
    }

    private static void VerifyEncodingAndSanitization()
    {
        // Preserved encoding, path-redaction, nested-exception, and 256-char truncation checks on active events.
        Reset(SqueakDevLoggingMode.Enabled);
        SqueakLog.CatalogRefreshFailed(CreateNestedException());
        SqueakLog.CompAttachFailed(new Exception(new string('a', 300)));
        SqueakLog.PackRejected("p a+b?c", 1);
        SqueakLog.CompAttachSkipped("中文", "N/A");

        AssertLines(nameof(VerifyEncodingAndSanitization),
            D("error", "daily", "voicepack.catalog.refresh_failed", "VoicePack catalog refresh failed. error=System.ApplicationException: boom at <path> Mods\\file.c<path> second line", trailing: " ex_type=System.ApplicationException ex_inner=System.InvalidOperationException ex_site=UniversalSqueaker.LogCharacterization.Program.CreateNestedException ex_msg=boom%20at%20%3Cpath%3E%20Mods%5Cfile.c%3Cpath%3E%20second%20line"),
            V2("warning", "daily", "voicepack.comp.attach_failed", "VoicePack comp auto-attach failed. error=System.Exception: " + new string('a', 256), trailing: " ex_type=System.Exception ex_msg=" + new string('a', 256)),
            D("warning", "daily", "voicepack.pack.rejected", "A VoicePack was rejected. pack=p a+b?c reason=duplicate_key count=1", pack: "p%20a+b%3Fc", trailing: " reason=duplicate_key count=1"),
            V2("warning", "daily", "voicepack.comp.attach_skipped", "VoicePack comp auto-attach skipped for race 中文 (N/A).", race: "%E4%B8%AD%E6%96%87", trailing: " reason=-"));

        AssertEqual("-", SqueakLogText.PercentEncode(null), nameof(VerifyEncodingAndSanitization) + " null encoding");
        AssertEqual("-", SqueakLogText.PercentEncode("N/A"), nameof(VerifyEncodingAndSanitization) + " N/A encoding");
        AssertEqual("a+b%3Fc", SqueakLogText.PercentEncode("a+b?c"), nameof(VerifyEncodingAndSanitization) + " reserved encoding");
        AssertEqual(256, SqueakLogText.SanitizeExceptionMessage(new string('a', 300)).Length, nameof(VerifyEncodingAndSanitization) + " exception truncation");
    }

    private static void VerifyInvalidLoggingModeFallsBackToAuto()
    {
        Reset((SqueakDevLoggingMode)999);
        AssertEqual(SqueakDevLoggingMode.Auto, SqueakLog.Mode, nameof(VerifyInvalidLoggingModeFallsBackToAuto) + " mode");
        AssertEqual(AutoEnablesDevLogging, SqueakLog.EffectiveDevLogging, nameof(VerifyInvalidLoggingModeFallsBackToAuto) + " effective mode");
        SqueakLog.StartupReady(1);

        if (AutoEnablesDevLogging)
            AssertLines(nameof(VerifyInvalidLoggingModeFallsBackToAuto), D("info", "daily", "mod.start.ready", "Universal Squeaker startup completed.", trailing: " count=1"));
        else
            AssertLines(nameof(VerifyInvalidLoggingModeFallsBackToAuto), Human("info", "Universal Squeaker startup completed."));
    }

    private static void VerifyFmt3KernelResponseContract()
    {
        // 1. Disabled mode short-circuits BEFORE invoking the capture lambda (zero allocation/work when off).
        Reset(SqueakDevLoggingMode.Disabled);
        bool captureInvoked = false;
        SqueakDiagnosticLogResult offResult = SqueakLog.TryKernelResponse(() => { captureInvoked = true; return SampleResponse(); }, false);
        AssertEqual(SqueakDiagnosticLogResult.ModeOff, offResult, "fmt=3 ModeOff when detailed logging disabled");
        AssertEqual(false, captureInvoked, "fmt=3 ModeOff must not invoke capture delegate");
        AssertEqual(0, Verse.Log.Captured.Count, "fmt=3 ModeOff emits no log lines");

        // 2. Enabled mode emits structured fmt=3 kernel.response with budget markers.
        Reset(SqueakDevLoggingMode.Enabled);
        SqueakDiagnosticLogResult okResult = SqueakLog.TryKernelResponse(SampleResponse, exhausted: false);
        AssertEqual(SqueakDiagnosticLogResult.SinkReturned, okResult, "fmt=3 normal response returns SinkReturned");
        AssertEqual(1, Verse.Log.Captured.Count, "fmt=3 emits one response line");
        string line = Verse.Log.Captured[0].Text;
        AssertEqual("3", LogField(line, "fmt"), "fmt=3 header version");
        AssertEqual("info", LogField(line, "lvl"), "fmt=3 response level");
        AssertEqual("dev_only", LogField(line, "vis"), "fmt=3 response visibility");
        AssertEqual("kernel.response", LogField(line, "evt"), "fmt=3 response event id");
        AssertEqual("Pawn/7", LogField(line, "subject"), "fmt=3 subject token");
        AssertEqual("us.core/Work", LogField(line, "requested_action"), "fmt=3 requested_action distinct from action");
        AssertEqual("us.core/Select", LogField(line, "action"), "fmt=3 action token independently verified");
        AssertEqual("Dispatched", LogField(line, "receipt"), "fmt=3 receipt token");
        AssertEqual("runtimeDomain=coahuilite.universalsqueaker", LogField(line, "details"), "fmt=3 details preserves escaped domain");
        AssertEqual(true, line.Contains("details=runtimeDomain%3Dcoahuilite.universalsqueaker", StringComparison.Ordinal),
            "fmt=3 details percent-encodes '=' on the wire");
        AssertEqual<string?>(null, LogField(line, "diagnostic_budget"), "fmt=3 normal response omits diagnostic_budget");

        Verse.Log.Reset();
        SqueakLog.TryKernelResponse(SampleResponse, exhausted: true);
        AssertEqual("exhausted", LogField(Verse.Log.Captured[0].Text, "diagnostic_budget"),
            "fmt=3 exhausted without renewal window marks diagnostic_budget=exhausted");

        Verse.Log.Reset();
        SqueakLog.TryKernelResponse(() =>
        {
            var data = SampleResponse();
            data.RateWindowUntil = 42.5;
            data.RateSuppressed = 9;
            return data;
        }, exhausted: true);
        string rateLine = Verse.Log.Captured[0].Text;
        AssertEqual("rate_limited_until_window_renewal", LogField(rateLine, "diagnostic_budget"),
            "fmt=3 rate-limited response reports renewal window budget");
        AssertEqual("42.5", LogField(rateLine, "rate_window_until_seconds"), "fmt=3 renewal window seconds");
        AssertEqual("9", LogField(rateLine, "previous_window_suppressed"), "fmt=3 previous window suppressed count");

        // 3. Fault isolation: capture exception -> FormatFailed; sink exception -> SinkFailed (never escapes).
        Verse.Log.Reset();
        AssertEqual(SqueakDiagnosticLogResult.FormatFailed,
            SqueakLog.TryKernelResponse(() => throw new InvalidOperationException("capture boom"), false),
            "fmt=3 capture failure returns FormatFailed without escaping");

        Verse.Log.Reset();
        Verse.Log.ThrowOnEmit = true;
        AssertEqual(SqueakDiagnosticLogResult.SinkFailed,
            SqueakLog.TryKernelResponse(SampleResponse, false),
            "fmt=3 sink failure returns SinkFailed without escaping");
        Verse.Log.ThrowOnEmit = false;
    }

    private static void VerifyFmt3ProductionFailuresAndRollingBudget()
    {
        // 1. Production failures are ALWAYS visible (vis=daily) even when detailed dev logging is Disabled.
        Reset(SqueakDevLoggingMode.Disabled);
        SqueakLog.ConfigurationUnsupported(99);
        SqueakLog.SettingsSaveFailed(7, "ScribeBusyAtClose:RetryDeferredToNextSafeFrame");
        string fakePath = "C" + ":" + "\\Secret\\Settings.xml";
        SqueakLog.SettingsSaveFailed(8, "IOException:locked at " + fakePath);
        SqueakLog.AuthoringRejected("raw issue at " + fakePath, "PackA", "BadSound", "src", "us.core/Work");
        SqueakLog.AuthoringRejectedKnown("known issue", "PackB", "MissingSound", "author.mod", "us.core/Call", "claim-1");
        SqueakLog.CapabilityUnavailableKnown("us.core/Select", "SelectEvent", "MissingTarget:RimWorld.Selector.SelectInternal");
        SqueakLog.NativeEntryUnavailable("SettingsPageFailed:InvalidOperationException");

        AssertEqual(7, Verse.Log.Captured.Count, "fmt=3 production failures emit under Disabled dev logging");
        AssertEqual(true, Verse.Log.Captured[0].Text.Contains("usdiag fmt=3 lvl=warning vis=daily evt=settings.configuration.unsupported", StringComparison.Ordinal)
            && Verse.Log.Captured[0].Text.Contains("count=99", StringComparison.Ordinal),
            "fmt=3 ConfigurationUnsupported emits count=99");
        AssertEqual(true, Verse.Log.Captured[1].Text.Contains("evt=settings.save.failed", StringComparison.Ordinal)
            && Verse.Log.Captured[1].Text.Contains("reason=ScribeBusyAtClose:RetryDeferredToNextSafeFrame", StringComparison.Ordinal),
            "fmt=3 SettingsSaveFailed preserves known ScribeBusyAtClose token");
        AssertEqual(true, !Verse.Log.Captured[2].Text.Contains("Secret", StringComparison.Ordinal)
            && Verse.Log.Captured[2].Text.Contains("reason=IOException", StringComparison.Ordinal),
            "fmt=3 SettingsSaveFailed redacts personal path via SanitizeSaveFailure");
        AssertEqual(true, Verse.Log.Captured[3].Text.Contains("target=AuthoringInput", StringComparison.Ordinal)
            && Verse.Log.Captured[3].Text.Contains("reason=UnstructuredIssue", StringComparison.Ordinal)
            && !Verse.Log.Captured[3].Text.Contains("Secret", StringComparison.Ordinal),
            "fmt=3 free AuthoringRejected isolates untrusted fields and redacts paths");
        AssertEqual(true, Verse.Log.Captured[4].Text.Contains("target=PackB", StringComparison.Ordinal)
            && Verse.Log.Captured[4].Text.Contains("reason=MissingSound", StringComparison.Ordinal)
            && Verse.Log.Captured[4].Text.Contains("source=author.mod", StringComparison.Ordinal),
            "fmt=3 AuthoringRejectedKnown preserves trusted structured identity");
        AssertEqual(true, Verse.Log.Captured[5].Text.Contains("evt=game.capability.unavailable", StringComparison.Ordinal)
            && Verse.Log.Captured[5].Text.Contains("reason=MissingTarget:RimWorld.Selector.SelectInternal", StringComparison.Ordinal),
            "fmt=3 CapabilityUnavailableKnown preserves colon-delimited target reason");
        AssertEqual(true, Verse.Log.Captured[6].Text.Contains("evt=ui.native_entry.unavailable", StringComparison.Ordinal),
            "fmt=3 NativeEntryUnavailable emits daily warning");

        // 2. Sink failure on a production failure never throws to business callers.
        Verse.Log.ThrowOnEmit = true;
        try { SqueakLog.BehaviorRefreshPaused("InvalidUpdate"); }
        catch (Exception ex) { Fail("fmt=3 production failure escaped sink exception: " + ex.Message); }
        Verse.Log.ThrowOnEmit = false;

        // 3. Rolling 1024-key FIFO once-ledger: duplicates suppressed, 1025th evicts oldest (Sound_0) while keeping Sound_1!
        Reset(SqueakDevLoggingMode.Disabled);
        for (int i = 0; i < 1024; i++) SqueakLog.AudioBindingRejected("Sound_" + i, "UnsafePool");
        SqueakLog.AudioBindingRejected("Sound_0", "UnsafePool"); // duplicate -> suppressed
        SqueakLog.AudioBindingRejected("Sound_1024", "UnsafePool"); // evicts Sound_0 -> reports rolling counters
        AssertEqual(1025, Verse.Log.Captured.Count, "fmt=3 rolling 1024-key ledger suppresses duplicate and admits 1025th fault");
        string evictedLine = Verse.Log.Captured[^1].Text;
        AssertEqual("rolling_recent", LogField(evictedLine, "once_budget"), "fmt=3 eviction reports rolling_recent");
        AssertEqual("1", LogField(evictedLine, "once_keys_evicted"), "fmt=3 eviction reports evicted count=1");
        AssertEqual("1", LogField(evictedLine, "once_repeats_suppressed"), "fmt=3 eviction reports suppressed count=1");
        SqueakLog.AudioBindingRejected("Sound_1", "UnsafePool"); // still inside 1024-window -> must stay suppressed!
        AssertEqual(1025, Verse.Log.Captured.Count, "fmt=3 FIFO retains second-oldest key (Sound_1) rather than clearing ledger");
        SqueakLog.AudioBindingRejected("Sound_0", "UnsafePool"); // evicted oldest key -> must be admitted again!
        AssertEqual(1026, Verse.Log.Captured.Count, "fmt=3 FIFO evicted oldest key (Sound_0) so it can report again");
    }

    private static void VerifyResponseTraceThrottle()
    {
        var throttle = new ResponseTraceThrottle();

        // 1. Identical silent state polls fold inside a 60s window after emitting once.
        AssertEqual(true, throttle.TryBeginEmit(10.0, false, false, "Human", "", "", "NoEligibleAction", "", null, 1, out long prev, out double until, out bool exhausted),
            "first silent state poll emits");
        AssertEqual(0L, prev, "first window reports previousSuppressed=0");
        AssertEqual(70.0, until, "window expires 60s after start");
        AssertEqual(false, exhausted, "first emit does not exhaust 64-entry window");

        for (int i = 0; i < 50; i++)
        {
            AssertEqual(false, throttle.TryBeginEmit(11.0 + i * 0.5, false, false, "Human", "", "", "NoEligibleAction", "", null, 1, out _, out _, out bool foldExhausted),
                "identical silent state poll #" + (i + 2) + " folds without emitting");
            AssertEqual(false, foldExhausted, "folded silent poll does not report exhaustion");
        }

        // 2. Changing race/child domain, action/reason, gate, diagnostics, or configuration breaks folding immediately
        //    and surfaces the accumulated suppressed count (50) on that next emitted line.
        AssertEqual(true, throttle.TryBeginEmit(38.0, false, false, "Human", "Baseliner", "", "NoEligibleAction", "", null, 1, out long afterFoldPrev, out _, out _),
            "changed xenotype child domain breaks folding");
        AssertEqual(50L, afterFoldPrev, "next emitted line carries exact folded silent poll count (50)");
        AssertEqual(true, throttle.TryBeginEmit(39.0, false, false, "Human", "Baseliner", "us.core/Work", "UnknownFacts", "", "us.core/Job|Missing|Native", 1, out _, out _, out _),
            "first UnknownFacts diagnostic emits");
        AssertEqual(false, throttle.TryBeginEmit(39.5, false, false, "Human", "Baseliner", "us.core/Work", "UnknownFacts", "", "us.core/Job|Missing|Native", 1, out _, out _, out _),
            "identical UnknownFacts diagnostic folds");
        AssertEqual(true, throttle.TryBeginEmit(39.8, false, false, "Human", "Baseliner", "us.core/Work", "UnknownFacts", "", "us.core/Mood|Fault|Author", 1, out long diagPrev, out _, out _),
            "different UnknownFacts diagnostic identity breaks folding");
        AssertEqual(1L, diagPrev, "changed diagnostic line carries prior single folded repeat");
        AssertEqual(true, throttle.TryBeginEmit(40.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "SharedGameTickInterval", null, 1, out _, out _, out _),
            "changed action/reason emits immediately");
        AssertEqual(false, throttle.TryBeginEmit(41.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "SharedGameTickInterval", null, 1, out _, out _, out _),
            "identical HardDeadline+SharedGameTickInterval folds");
        AssertEqual(true, throttle.TryBeginEmit(42.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "OwnGameTickInterval", null, 1, out _, out _, out _),
            "changed HardDeadline gate breaks folding");
        AssertEqual(true, throttle.TryBeginEmit(43.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "OwnGameTickInterval", null, 2, out _, out _, out _),
            "changed configuration revision breaks folding");

        // 3. Explicit events and playback receipts always emit and reset the silent baseline.
        AssertEqual(true, throttle.TryBeginEmit(44.0, true, false, "Human", "Baseliner", "us.core/Select", "NoBoundAudio", "", null, 2, out _, out _, out _),
            "explicit silent event emits");
        AssertEqual(true, throttle.TryBeginEmit(45.0, false, true, "Human", "Baseliner", "us.core/Move", "Accepted", "", null, 2, out _, out _, out _),
            "state poll with playback receipt emits");
        AssertEqual(true, throttle.TryBeginEmit(46.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "OwnGameTickInterval", null, 2, out _, out _, out _),
            "returning to silent state after event/receipt emits once");

        // 4. Window rollover does NOT emit empty heartbeats for continuing identical silent polls;
        //    suppressed repeats accumulate cleanly across windows until a real event or state change occurs.
        AssertEqual(false, throttle.TryBeginEmit(70.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "OwnGameTickInterval", null, 2, out _, out double rolledUntil, out _),
            "60s rollover keeps identical silent state folded (no empty heartbeat)");
        AssertEqual(130.0, rolledUntil, "rolled window still advances windowUntil cleanly");
        AssertEqual(false, throttle.TryBeginEmit(135.0, false, false, "Human", "Baseliner", "us.core/Move", "HardDeadline", "OwnGameTickInterval", null, 2, out _, out _, out _),
            "second 60s rollover still suppresses identical silent state");
        AssertEqual(true, throttle.TryBeginEmit(140.0, true, true, "Human", "Baseliner", "us.core/Select", "Accepted", "", null, 2, out long crossWindowPrev, out _, out _),
            "real event after quiet windows emits immediately");
        AssertEqual(2L, crossWindowPrev, "real event carries suppressed count accumulated across quiet windows");

        // 5. Hard 64-emit ceiling (pinned independently of production constant) still caps storms.
        const int expectedContractLimit = 64;
        throttle.Reset();
        for (int i = 1; i <= expectedContractLimit; i++)
        {
            AssertEqual(true, throttle.TryBeginEmit(200.0 + i * 0.1, true, true, "Human", "", "us.core/Select", "Accepted", "", null, 2, out _, out _, out bool capExhausted),
                "event #" + i + " within 64-limit emits");
            AssertEqual(i == expectedContractLimit, capExhausted, "exhausted flags exactly on emit #64");
        }
        AssertEqual(false, throttle.CanEmit(210.0), "CanEmit reports false once 64-limit reached");
        AssertEqual(false, throttle.TryBeginEmit(210.0, true, true, "Human", "", "us.core/Select", "Accepted", "", null, 2, out _, out _, out _),
            "event #65 in same window is rate-limited");
        AssertEqual(true, throttle.CanEmit(260.1), "CanEmit reopens after 60s rollover");
        AssertEqual(true, throttle.TryBeginEmit(260.1, false, false, "Human", "", "", "NoEligibleAction", "", null, 2, out long capPrev, out _, out _),
            "post-cap rollover emits");
        AssertEqual(1L, capPrev, "post-cap rollover reports rate-limited count=1");

        // 6. Abnormal clocks (negative, NaN, rollback) never stick the window or emit non-positive windowUntil.
        throttle.Reset();
        AssertEqual(true, throttle.TryBeginEmit(-120.0, false, false, "Human", "", "", "NoEligibleAction", "", null, 2, out _, out double negUntil, out _),
            "negative clock normalizes to 0 and emits");
        AssertEqual(60.0, negUntil, "negative clock still produces positive 60s windowUntil");
        AssertEqual(false, throttle.TryBeginEmit(double.NaN, false, false, "Human", "", "", "NoEligibleAction", "", null, 2, out _, out double nanUntil, out _),
            "NaN clock stays on active window and folds identical silent poll");
        AssertEqual(60.0, nanUntil, "NaN clock preserves positive windowUntil");
        throttle.Reset();
        AssertEqual(true, throttle.TryBeginEmit(500.0, true, true, "Human", "", "us.core/Select", "Accepted", "", null, 2, out _, out _, out _),
            "window starts at 500s");
        AssertEqual(true, throttle.CanEmit(100.0), "clock rollback reopens window immediately");
        AssertEqual(true, throttle.TryBeginEmit(100.0, false, false, "Human", "", "", "NoEligibleAction", "", null, 2, out _, out double rollbackUntil, out _),
            "clock rollback resets window cleanly");
        AssertEqual(160.0, rollbackUntil, "clock rollback sets new 60s window from rolled-back time");
    }

    private static string? LogField(string line, string field)
    {
        int start = line.IndexOf("usdiag fmt=", StringComparison.Ordinal);
        if (start < 0) return null;
        string prefix = field + "=";
        string? token = line.Substring(start).Split(' ').SingleOrDefault(part => part.StartsWith(prefix, StringComparison.Ordinal));
        return token == null ? null : Uri.UnescapeDataString(token.Substring(prefix.Length));
    }

    private static SqueakResponseLogData SampleResponse() => new()
    {
        Subject = "Pawn/7",
        RequestedAction = "us.core/Work",
        Action = "us.core/Select",
        Opportunity = "AcceptedInteraction",
        EventFact = "us.core/SelectEvent",
        Operation = 12,
        Tick = 1000,
        Reason = "Accepted",
        Receipt = "Dispatched",
        Role = "SelectedSubject",
        Domain = "Human",
        SourceDomain = "Human",
        Tier = "RacePack",
        Pack = "coahuilite.universalsqueaker:US_Example",
        Entry = "coahuilite.universalsqueaker/US_Example/Select",
        Audio = "US_Chirp",
        Details = "runtimeDomain=coahuilite.universalsqueaker"
    };

    private static Exception CreateNestedException()
    {
        try { throw new InvalidOperationException("inner"); }
        catch (Exception inner)
        {
            try
            {
                string fakePath = "C" + ":" + "\\My Mods\\file.cs:42";
                throw new ApplicationException("boom at " + fakePath + "\nsecond line", inner);
            }
            catch (Exception outer) { return outer; }
        }
    }

    private static void Reset(SqueakDevLoggingMode mode)
    {
        SqueakLog.Configure(mode);
        SqueakLog.ResetSession();
        Verse.Log.Reset();
    }

    private static string D(string level, string visibility, string eventId, string human, string action = "-", string target = "-", string pack = "-", string trailing = "")
        => level + "|" + Prefix + human + " || usdiag fmt=1 lvl=" + level + " vis=" + visibility + " evt=" + eventId + " action=" + action + " target=" + target + " pack=" + pack + " build=" + Build + " build_id=" + BuildId + trailing;

    private static string Human(string level, string text) => level + "|" + Prefix + text;
    private static string Format(Verse.Log.Entry entry) => entry.Level + "|" + entry.Text;

    private static string V2(string level, string visibility, string eventId, string human, string action = "-", string target = "-", string pack = "-", string race = "-", string? xenotype = null, string trailing = "")
        => level + "|" + Prefix + human + " || usdiag fmt=2 lvl=" + level + " vis=" + visibility + " evt=" + eventId + " action=" + action + " target=" + target + " pack=" + pack + " race=" + race + (xenotype == null ? "" : " xenotype=" + xenotype) + " build=" + Build + " build_id=" + BuildId + trailing;

    private static void AssertLines(string name, params string[] expected)
    {
        if (Verse.Log.Captured.Count != expected.Length)
        {
            Fail(name + ": expected " + expected.Length + " lines, got " + Verse.Log.Captured.Count + ".");
            return;
        }
        for (int i = 0; i < expected.Length; i++)
            AssertEqual(expected[i], Format(Verse.Log.Captured[i]), name + " line " + i);
    }

    private static void AssertEqual<T>(T expected, T actual, string name)
    {
        if (!Equals(expected, actual))
            Fail(name + ": expected '" + expected + "', got '" + actual + "'.");
    }

    private static void Fail(string message)
    {
        failures++;
        Console.Error.WriteLine(message);
    }
}
