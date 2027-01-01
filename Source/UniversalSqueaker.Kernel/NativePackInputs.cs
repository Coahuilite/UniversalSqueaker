using System;
using System.Collections.Generic;
using UniversalSqueaker.Authoring;

namespace UniversalSqueaker;

/// <summary>Preserve admitted declarations independently of each native resource generation.</summary>
internal sealed class NativePackInputs
{
    private readonly DefinitionCatalog definitions;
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
        if (Inputs.AddPack(package, name, declaration, target, UsAudioBindings.KeyForName, key, name))
        {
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

    internal void RebuildAudioInputs()
    {
        var next = new AudioInputBuilder(definitions);
        foreach (var pack in packs)
        {
            if (!next.AddPack(pack.Package, pack.Name, pack.Declaration, pack.Target,
                    name => UsAudioBindings.Resolve(name) == null ? null : name, pack.Key, pack.Name))
                throw new InvalidOperationException("AdmittedVoicePackChanged");
        }
        // Replace only diagnostics from the prior audio projection.
        definitions.Issues.RemoveRange(issueStart, Inputs.Issues.Count);
        definitions.IssueRecords.RemoveRange(recordStart, Inputs.IssueRecords.Count);
        Inputs = next;
        PublishDiagnostics();
    }

    internal void PublishDiagnostics()
    {
        issueStart = definitions.Issues.Count;
        recordStart = definitions.IssueRecords.Count;
        definitions.Issues.AddRange(Inputs.Issues);
        definitions.IssueRecords.AddRange(Inputs.IssueRecords);
    }
}
