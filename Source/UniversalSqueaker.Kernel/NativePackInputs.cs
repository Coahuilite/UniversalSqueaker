using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Authoring;

namespace UniversalSqueaker;

/// <summary>Preserve admitted declarations independently of each native resource generation.</summary>
internal sealed class NativePackInputs
{
    private readonly DefinitionCatalog definitions;
    private readonly HashSet<string> unbound = new(StringComparer.Ordinal);
    private readonly List<(string Package, string Name, VoicePackDeclaration Declaration, BehaviorDomain Target, string Key)> packs = new();
    private int issueStart, recordStart;
    internal AudioInputBuilder Inputs { get; private set; }

    internal NativePackInputs(DefinitionCatalog definitions)
    {
        this.definitions = definitions;
        Inputs = new AudioInputBuilder(definitions);
    }

    internal bool RegisterPack(string package, string name, VoicePackDeclaration declaration, BehaviorDomain target, string key)
    {
        int start = Inputs.Issues.Count;
        var missing = new List<string>();
        string? Bind(string id)
        {
            string? bound = UsAudioBindings.KeyForName(id);
            if (bound == null) missing.Add(id);
            return bound;
        }
        if (Inputs.AddPack(package, name, declaration, target, Bind, key, name))
        {
            unbound.UnionWith(missing);
            // Keep the normalized declaration, never native XML or the already filtered SoundIds.
            packs.Add((package, name, declaration, target, key));
            return true;
        }

        // Structural rejections are permanent. Keep their diagnostics outside the replaceable inputs.
        int count = Inputs.Issues.Count - start;
        definitions.Issues.AddRange(Inputs.Issues.GetRange(start, count));
        definitions.IssueRecords.AddRange(Inputs.IssueRecords.GetRange(start, count));
        Inputs.Issues.RemoveRange(start, count);
        Inputs.IssueRecords.RemoveRange(start, count);
        return false;
    }

    internal bool RebuildAudioInputs(bool reload = false)
    {
        // A retry elsewhere must leave this product's audio revision alone.
        // Language reload can replace even a healthy native handle.
        if (!reload && !unbound.Any(id => UsAudioBindings.Resolve(id) != null)) return false;
        var next = new AudioInputBuilder(definitions);
        var missing = new HashSet<string>(StringComparer.Ordinal);
        string? Bind(string id)
        {
            if (UsAudioBindings.Resolve(id) != null) return id;
            missing.Add(id);
            return null;
        }
        foreach (var pack in packs)
        {
            if (!next.AddPack(pack.Package, pack.Name, pack.Declaration, pack.Target, Bind, pack.Key, pack.Name))
                throw new InvalidOperationException("AdmittedVoicePackChanged");
        }
        // Replace only diagnostics from the prior audio projection.
        definitions.Issues.RemoveRange(issueStart, Inputs.Issues.Count);
        definitions.IssueRecords.RemoveRange(recordStart, Inputs.IssueRecords.Count);
        Inputs = next;
        unbound.Clear();
        unbound.UnionWith(missing);
        PublishDiagnostics();
        return true;
    }

    internal void PublishDiagnostics()
    {
        issueStart = definitions.Issues.Count;
        recordStart = definitions.IssueRecords.Count;
        definitions.Issues.AddRange(Inputs.Issues);
        definitions.IssueRecords.AddRange(Inputs.IssueRecords);
    }
}
