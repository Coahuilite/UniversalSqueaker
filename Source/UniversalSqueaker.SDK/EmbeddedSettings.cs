using System;
using System.IO;
using System.Linq;
using Verse;

namespace UniversalSqueaker.Sdk;

/// <summary>Compile into the product. Call Tick from its normal main-thread update,
/// Flush on close and Retry on explicit request. No SDK patch or ModSettings hook.</summary>
internal sealed class EmbeddedSettings
{
    private readonly UsClient client;
    private ModContentPack content;
    private UsCatalog? catalog;
    private UsConfigFormat.Snapshot? proof;
    private EmbeddedDocument? current;
    private UsSnapshot? pendingPublication;
    private bool busy;
    private long saveAt, publishAt;
    private int saveAttempts, publishAttempts;
    private string path = "";

    internal bool Enabled => current?.Enabled == true && client.CanWrite;
    internal string Logging => current != null && client.CanWrite ? current.Logging : "Auto";
    internal bool Writable => current != null && !busy && client.CanWrite;
    internal long PhysicalSaveCount { get; private set; }
    internal bool SavePending { get; private set; }
    internal bool PublicationPending => pendingPublication != null;
    internal string SaveFailure { get; private set; } = "";
    internal string PublicationFailure { get; private set; } = "";

    internal EmbeddedSettings(UsClient client, ModContentPack content)
    {
        this.client = client;
        this.content = content;
        if (client.Accepted) Subscribe();
    }

    private void Subscribe()
    {
        try { client.OnCatalog(Load); }
        catch (Exception error) when (Recoverable(error)) { SaveFailure = Reason(error); }
    }

    private static string FileFor(ModContentPack product) => Path.Combine(GenFilePaths.ConfigFolderPath,
        GenText.SanitizeFilename("Mod_" + product.FolderName + "_UniversalSqueaker.xml"));

    private void RequireAuthority()
    {
        if (!client.CanWrite || catalog == null || !string.Equals(client.PackageId, content.PackageIdPlayerFacing,
                StringComparison.OrdinalIgnoreCase) || path != FileFor(content))
            throw new InvalidDataException("StaleSettingsAuthority");
        var running = LoadedModManager.RunningModsListForReading;
        if (!running.Contains(content))
        {
            // CanWrite has already authenticated this assembly on the renewed
            // host. Follow only its exact installation and original file.
            var active = running.SingleOrDefault(m => m.PackageId == content.PackageId &&
                m.PackageIdPlayerFacing == content.PackageIdPlayerFacing && m.RootDir == content.RootDir &&
                m.assemblies.loadedAssemblies.Contains(typeof(EmbeddedSettings).Assembly));
            if (active == null || path != FileFor(active)) throw new InvalidDataException("HostInactive");
            content = active;
        }
        foreach (var other in running)
            if (other != content && catalog.OtherProducts.Contains(other.PackageIdPlayerFacing, StringComparer.OrdinalIgnoreCase)
                && string.Equals(path, FileFor(other), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("HostSettingsIdentityConflict");
    }

    private void Load(UsCatalog available)
    {
        if (!client.CanWrite || busy || current != null) return;
        busy = true;
        try
        {
            catalog = available;
            path = FileFor(content);
            RequireAuthority();
            var original = UsConfigFormat.ProveForCommit(path);
            var loaded = new EmbeddedDocument(original, available, client, content.PackageId);
            var snapshot = loaded.Snapshot();
            Validate(snapshot);
            RequireOriginal(original);
            proof = original;
            current = loaded;
            SaveFailure = "";
            Publish(snapshot);
        }
        catch (Exception error) when (Recoverable(error)) { SaveFailure = Reason(error); }
        finally { busy = false; }
    }

    private UsPack? OwnPack(string defName) => catalog?.Packs.FirstOrDefault(pack =>
        pack.PackageId == client.PackageId && pack.DefName == defName);

    internal bool? ReadPack(string defName) => current != null && client.CanWrite && OwnPack(defName) is { } pack
        ? current.Selected(pack) : null;

    internal bool SetPack(string defName, bool enabled)
    {
        if (!Writable || OwnPack(defName) is not { } pack) return false;
        return current!.Selected(pack) == enabled || Edit(d => d.SetPack(pack, enabled), false, out _);
    }

    internal bool SetEnabled(bool enabled)
        => Writable && (Enabled == enabled || Edit(d => d.SetEnabled(enabled), false, out _));

    internal bool SetLogging(string mode)
        => Writable && (Logging == mode || Edit(d => d.SetLogging(mode), false, out _));

    internal bool QueueOverride(UsOverride row, out string diagnostic)
        => Edit(d => d.ReplaceOverride(row), false, out diagnostic);

    internal bool CommitOverride(UsOverride row, out string diagnostic)
        => Edit(d => d.ReplaceOverride(row), true, out diagnostic);

    internal bool QueueFields(UsOverride patch, out string diagnostic)
        => Edit(d => d.PatchFields(patch), false, out diagnostic);

    internal bool CommitFields(UsOverride patch, out string diagnostic)
        => Edit(d => d.PatchFields(patch), true, out diagnostic);

    private bool Edit(Action<EmbeddedDocument> change, bool commit, out string diagnostic)
    {
        diagnostic = "";
        if (!Writable) { diagnostic = "SettingsAuthorityUnavailable"; return false; }
        busy = true;
        try
        {
            RequireAuthority();
            var next = current!.Copy();
            change(next);
            var snapshot = next.Snapshot();
            Validate(snapshot);
            if (commit) Write(next);
            else
            {
                SavePending = true;
                saveAttempts = 0;
                saveAt = Environment.TickCount64 + 350;
            }
            current = next;
            SaveFailure = "";
            Publish(snapshot);
            if (PublicationPending) diagnostic = (commit ? "Committed:" : "Queued:") + PublicationFailure;
            return true;
        }
        catch (Exception error) when (Recoverable(error))
        {
            // A rejected synchronous candidate is still the caller's responsibility.
            // Retry can only act on an already adopted edit or a pending publication.
            diagnostic = Reason(error);
            return false;
        }
        finally { busy = false; }
    }

    private void Validate(UsSnapshot snapshot)
    {
        string reason = client.Validate(snapshot);
        if (reason.Length != 0) throw new InvalidDataException(reason);
    }

    private void Publish(UsSnapshot snapshot)
    {
        pendingPublication = snapshot;
        publishAttempts = 0;
        RepairPublication();
    }

    private void RepairPublication()
    {
        if (pendingPublication == null) return;
        try
        {
            RequireAuthority();
            PublicationFailure = client.Publish(pendingPublication);
            if (PublicationFailure.Length == 0) { pendingPublication = null; return; }
        }
        catch (Exception error) when (Recoverable(error)) { PublicationFailure = Reason(error); }
        publishAt = RetryAt(++publishAttempts);
    }

    private static long RetryAt(int failures) => failures >= 4 ? long.MaxValue :
        Environment.TickCount64 + (failures switch { 1 => 1500, 2 => 6000, _ => 24000 });

    internal void Tick() => Pump(false);
    internal void Flush() => Pump(true);
    internal void Retry()
    {
        if (busy) return;
        if (catalog == null)
        {
            if (client.Accepted && SaveFailure.Length != 0) Subscribe();
            return;
        }
        if (current == null) { Load(catalog); return; }
        saveAttempts = publishAttempts = 0;
        Pump(true);
    }

    private void Pump(bool force)
    {
        if (busy || current == null || (!SavePending && !PublicationPending)) return;
        busy = true;
        try
        {
            long now = Environment.TickCount64;
            if (PublicationPending && (force || now >= publishAt)) RepairPublication();
            if (SavePending && (force || now >= saveAt)) Write(current);
        }
        catch (Exception error) when (Recoverable(error))
        {
            SaveFailure = Reason(error);
            saveAt = error is IOException or UnauthorizedAccessException ? RetryAt(++saveAttempts) : long.MaxValue;
        }
        finally { busy = false; }
    }

    private void RequireOriginal(UsConfigFormat.Snapshot expected)
    {
        var actual = UsConfigFormat.ProveForCommit(path);
        if (UsConfigFormat.IsMomentary(actual.State)) throw new IOException("ConfigDocumentUnreadable");
        if (!UsConfigFormat.SameDocument(expected, actual)) throw new InvalidDataException("ConfigDocumentChangedSinceLoad");
        RequireAuthority();
    }

    private void Write(EmbeddedDocument next)
    {
        var original = proof ?? throw new InvalidDataException("SettingsNotLoaded");
        RequireAuthority();
        RequireOriginal(original);
        UsConfigFormat.Snapshot? staged = null;
        UsAtomicConfigFile.Write(path, temp =>
        {
            next.Save(temp);
            staged = UsConfigFormat.ProveForCommit(temp);
            if (staged.State != UsConfigFormat.DiskState.Current) throw new InvalidDataException("InvalidStagedSettings");
            var readback = new EmbeddedDocument(staged, catalog!, client, content.PackageId).Snapshot();
            if (UsWire.Write(next.Snapshot()) != UsWire.Write(readback))
                throw new InvalidDataException("ConfigStagedSnapshotMismatch");
            Validate(readback);
        }, () =>
        {
            if (original.State == UsConfigFormat.DiskState.Legacy) PreserveOriginal(original);
            RequireOriginal(original);
        }, targetExisted: original.State != UsConfigFormat.DiskState.NewFile);
        proof = staged!;
        SavePending = false;
        SaveFailure = "";
        PhysicalSaveCount++;
    }

    private void PreserveOriginal(UsConfigFormat.Snapshot original)
    {
        RequireOriginal(original);
        string backup = path + ".v1.bak";
        var prior = UsConfigFormat.ProveForCommit(backup);
        if (UsConfigFormat.SameDocument(original, prior)) return;
        if (prior.State != UsConfigFormat.DiskState.NewFile)
            backup = path + ".v1-" + Guid.NewGuid().ToString("N") + ".bak";
        UsAtomicConfigFile.Write(backup, temp =>
        {
            File.WriteAllBytes(temp, original.Bytes!);
            if (!UsConfigFormat.SameDocument(original, UsConfigFormat.ProveForCommit(temp)))
                throw new IOException("ConfigLegacyBackupMismatch");
        }, () => RequireOriginal(original), targetExisted: false);
    }

    private static bool Recoverable(Exception error) => error is not OutOfMemoryException
        and not StackOverflowException and not AccessViolationException;

    // Keep local paths and XML fragments out of product readback.
    private static string Reason(Exception error) => error is InvalidDataException ? error.Message : error.GetType().Name;
}
