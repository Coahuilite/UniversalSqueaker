using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Verse;
using Playback = System.Func<string, bool?, (string Status, bool? Enabled, string Detail)>;

namespace UniversalSqueaker;

// The product grants the launcher and an individual editor separate lifetimes.
// An old editor cannot address a later session, even under the same launcher.
internal sealed partial class SettingsWindowOwner
{
    private Manager? manager;
    private Editor? replacement;
    private bool launching;
    internal bool HasManager => manager != null;
    private bool ReplacementOpen
    {
        get
        {
            if (replacement?.IsOpen == true) return true;
            replacement = null;
            return false;
        }
    }
    private bool ActiveProduct => product != null && ReferenceEquals(product, OfficialProduct.Instance);

    internal void RefreshPresentation()
    {
        // Only the launcher may survive a verified language reload. A delegate
        // issued for a previous window must not regain authority.
        replacement = null;
        manager?.RefreshProvider();
    }

    internal (Func<Window, Playback?> Open, Func<bool> Release)? Acquire(Assembly caller, Action show)
    {
        if (!UnityData.IsInMainThread || !ActiveProduct || manager != null || !Idle ||
            show == null || show.GetInvocationList().Length != 1 || show.Method.Module.Assembly != caller ||
            Provider(caller) is not { } provider)
            return null;
        manager = new Manager(this, caller, provider, show);
        return (manager.Open, manager.Release);
    }

    private static ModContentPack? Provider(Assembly caller)
    {
        ModContentPack? provider = null;
        foreach (var mod in LoadedModManager.RunningModsListForReading)
        {
            if (!mod.assemblies.loadedAssemblies.Contains(caller)) continue;
            if (provider != null) return null;
            provider = mod;
        }
        return provider;
    }

    // Also protect an interrupted view: its pending journal or transferred draft
    // may outlive the WindowStack. The next native entry recovers that decision.
    private bool Idle => !IsOpen && Numbers.Draft == null && closeFailure == null && session?.HasPendingEdits != true;

    private bool OpenReplacement()
    {
        if (launching) return true;
        launching = true;
        try { manager!.Show(); }
        catch (Exception error)
        {
            SqueakLog.DiagnosticsUiFailed("PresentationOpen", error);
            // Show can fail after Open has handed out a live editor. Revoke it
            // before asking the window to close. The native view keeps the draft.
            manager = null;
            if (ReplacementOpen)
            {
                try { replacement!.Window.Close(); }
                catch (Exception close) { SqueakLog.DiagnosticsUiFailed("PresentationClose", close); }
                if (ReplacementOpen)
                {
                    try { Messages.Message("US.Basic.ReplacementFailed".Translate(), RimWorld.MessageTypeDefOf.RejectInput, false); }
                    catch (Exception notice) { SqueakLog.DiagnosticsUiFailed("PresentationNotice", notice); }
                    return true;
                }
            }
        }
        finally { launching = false; }
        if (ReplacementOpen) return true;
        manager = null;
        replacement = null;
        return OpenNative("US.Panel.Recovered");
    }

    private sealed class Manager(SettingsWindowOwner owner, Assembly caller, ModContentPack provider, Action show)
    {
        internal void RefreshProvider()
        {
            var active = Provider(caller);
            if (active != null && active.PackageId == provider.PackageId &&
                active.PackageIdPlayerFacing == provider.PackageIdPlayerFacing && active.RootDir == provider.RootDir)
                provider = active;
            else owner.manager = null;
        }

        internal void Show()
        {
            if (Authorized(caller)) show();
        }

        internal bool Authorized(Assembly source)
        {
            if (!UnityData.IsInMainThread || source != caller || !owner.ActiveProduct ||
                !ReferenceEquals(this, owner.manager)) return false;
            if (ReferenceEquals(Provider(caller), provider)) return true;
            // Leave pending edits with the product for recovery in the native editor.
            owner.manager = null;
            owner.replacement = null;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal Playback? Open(Window window)
        {
            if (!Authorized(Assembly.GetCallingAssembly()) || !owner.Idle || window == null ||
                window.GetType().Assembly != caller || Find.WindowStack is not { } stack || !stack.IsOpen(window) ||
                owner.Session is not { } session) return null;
            if (owner.current != null) owner.Closed(owner.current);
            var editor = new Editor(owner, this, stack, window, session);
            owner.replacement = editor;
            return editor.Access;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool Release()
        {
            if (!Authorized(Assembly.GetCallingAssembly()) || !owner.Idle || owner.launching) return false;
            owner.manager = null;
            owner.replacement = null;
            return true;
        }
    }

    private sealed class Editor(SettingsWindowOwner owner, Manager manager, WindowStack stack, Window window, IUsRuntimeSettings session)
    {
        internal Window Window => window;
        internal bool IsOpen => ReferenceEquals(stack, Find.WindowStack) && stack.IsOpen(window);
        private bool busy;

        private static string Detail(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            // File-system errors can carry a path and a system-localized message.
            int separator = reason.IndexOf(':');
            if (separator > 0 && reason.Substring(0, separator) is nameof(System.IO.IOException)
                or nameof(System.IO.FileNotFoundException) or nameof(System.IO.DirectoryNotFoundException)
                or nameof(UnauthorizedAccessException)) return reason.Substring(0, separator);
            return SqueakLogText.SanitizeSaveFailure(reason);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal (string Status, bool? Enabled, string Detail) Access(string command, bool? value)
        {
            if (!manager.Authorized(Assembly.GetCallingAssembly()) ||
                !ReferenceEquals(this, owner.replacement) || !ReferenceEquals(session, owner.session) ||
                !owner.ReplacementOpen) return ("Rejected", null, "PresentationExpired");
            if (busy) return ("Rejected", null, "SettingsWriterBusy");
            if ((command == "set") != value.HasValue) return ("Rejected", null, "InvalidArgument");
            busy = true;
            try
            {
                if (command == "close")
                {
                    var result = session.Close(SettingsClose.Save);
                    if (!result.Closed) return ("Rejected", null, Detail(result.Failure));
                    // Invalidate Access immediately. The stack owns the actual
                    // removal, so another editor must wait until it disappears.
                    owner.session = null;
                    owner.suggestAssignment = false;
                    return ("Closed", null, result.PublicationPending ? "PublicationPending" : "");
                }

                string? status = null;
                switch (command)
                {
                    case "read": break;
                    case "set":
                    case "retry":
                        var receipt = session.Execute(command == "set"
                            ? new SetSwitch(SettingsSwitch.Enabled, value!.Value) : new RetrySave());
                        if (receipt.Outcome == SettingsOutcome.Rejected) return ("Rejected", null, Detail(receipt.Detail));
                        status = receipt.Outcome.ToString();
                        break;
                    case "save":
                    case "discard":
                        bool pending = session.HasPendingEdits;
                        var failure = session.PrepareClose(command == "save" ? SettingsClose.Save : SettingsClose.Discard);
                        if (failure != null) return ("Rejected", null, Detail(failure));
                        status = !pending ? "Unchanged" : command == "save" ? "Committed" : "Discarded";
                        break;
                    default: return ("Rejected", null, "UnsupportedCommand");
                }

                var snapshot = session.Read();
                if (!snapshot.Readable) return ("Rejected", null, "ConfigurationUnreadable");
                return (status ?? snapshot.Save.ToString(), snapshot.Output.Enabled,
                    snapshot.PublicationPending ? "PublicationPending" : Detail(snapshot.Failure));
            }
            finally { busy = false; }
        }
    }
}
