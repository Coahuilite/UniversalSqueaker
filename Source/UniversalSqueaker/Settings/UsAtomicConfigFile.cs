using System;
using System.IO;

namespace UniversalSqueaker;

/// <summary>
/// Same-directory staging: a failed serializer never truncates the live Config file. A refusal keeps the
/// live target's bytes, retains the staged candidate for diagnosis and never consumes it. This path
/// holds no exclusive lock on the target and never changes its permissions.
/// </summary>
internal static class UsAtomicConfigFile
{
    /// <summary>
    /// <paramref name="beforeCommit"/> is the last thing that runs before the filesystem commit, after
    /// the staged bytes are on disk. It is where a caller re-checks the target it is about to destroy, so
    /// it must stay between the flush and the replace/move: running it earlier (for example before the
    /// candidate is serialized) inspects a document that is no longer the one being replaced, and running
    /// it after the replace leaves nothing to protect. A refusal throws and is reported as a failed write.
    /// </summary>
    internal static bool TryWrite(string target, Action<string> serialize, out string failure, Action? beforeCommit = null)
    {
        try
        {
            Write(target, serialize, beforeCommit);
            failure = "";
            return true;
        }
        catch (Exception error)
        {
            failure = error.GetType().Name + ":" + error.Message
                + "; target=" + target + "; staged candidate=" + error.Data["US.StagedCandidate"];
            return false;
        }
    }

    // A production writer supplies the existence established by its document proof. In particular,
    // a first creation must never turn into a replace just because another writer created the path.
    // Keep the original exception class for the save owner's existing retry classification.
    internal static void Write(string target, Action<string> serialize, Action? beforeCommit = null,
        bool? targetExisted = null)
    {
        string staging = Path.Combine(Path.GetDirectoryName(target) ?? "", ".us-source-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            // Do not append to the target filename: a valid Config path may leave no room for that suffix.
            serialize(staging);
            // The serializer has closed its stream. Flush staged bytes before the filesystem commit.
            using (var stream = new FileStream(staging, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) stream.Flush(true);
            beforeCommit?.Invoke();
            if (targetExisted ?? File.Exists(target)) File.Replace(staging, target, null);
            else File.Move(staging, target);
        }
        catch (Exception error)
        {
            // Retain a failed staged file for diagnosis; it is never consumed as settings.
            error.Data["US.StagedCandidate"] = staging;
            throw;
        }
    }
}
