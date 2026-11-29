using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker.Authoring;

/// <summary>Definition-stage audio input validation. It owns no behavior configuration or session.</summary>
public sealed class AudioInputBuilder
{
    private readonly DefinitionCatalog definitions;
    private readonly List<AudioCandidate> audio = new();
    private readonly HashSet<string> packKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> selectionKeys = new(StringComparer.Ordinal);
    public readonly List<string> Issues = new();
    internal readonly List<AuthoringIssue> IssueRecords = new();
    private void AddIssue(string message, string target, string reason, string inputTarget, string? inputSource = null, string? action = null)
    {
        Issues.Add(message);
        IssueRecords.Add(new AuthoringIssue(message, target, reason, detail: message, action: action,
            claim: AuthoringIssue.Inputs(inputTarget, inputSource, action)));
    }
    public AudioCandidate[] Entries => audio.ToArray();
    // F-03/GAME-02: immutable admission record of a fully validated pack declaration, independent of
    // whether the author enabled any playable entry. Pure Core data, no framework reference.
    public sealed class AdmittedVoicePack
    {
        public readonly string Key;
        public readonly string SelectionKey;
        public readonly BehaviorDomain Domain;
        public readonly double Weight;
        public AdmittedVoicePack(string key, string selectionKey, BehaviorDomain domain, double weight)
        {
            Key = key;
            SelectionKey = selectionKey;
            Domain = domain;
            Weight = weight;
        }
    }
    private readonly List<AdmittedVoicePack> admittedPacks = new();
    public AdmittedVoicePack[] Packs => admittedPacks.ToArray();
    public AudioInputBuilder(DefinitionCatalog definitions) { this.definitions = definitions; }
    public bool AddPack(string packageId, string defName, VoicePackDeclaration declaration, Func<string, string?> bindSound,
        string? selectionKey = null) => AddPack(packageId, defName, declaration, bindSound, selectionKey, null);
    // The native adapter may name the loaded Def; public package/Def strings do not establish that fact.
    internal bool AddPack(string packageId, string defName, VoicePackDeclaration declaration, Func<string, string?> bindSound,
        string? selectionKey, string? diagnosticTarget)
    {
        string diagnosticOwner = diagnosticTarget ?? "VoicePack";
        string key = packageId + "/" + defName;
        string resolvedSelectionKey = selectionKey ?? packageId + ":" + defName;
        bool reservedKey = false;
        bool reservedSelection = false;
        try
        {
            if (!AuthorXml.ExactKey(packageId) || !AuthorXml.ExactKey(defName) || !AuthorXml.ExactKey(resolvedSelectionKey)
                || declaration.FormatVersion != 1 || packKeys.Contains(key) || selectionKeys.Contains(resolvedSelectionKey))
            {
                throw new ArgumentException("Invalid/duplicate pack identity");
            }
            // Reserve both keys before bindSound callbacks so synchronous re-entrant AddPack cannot bypass deduplication.
            reservedKey = packKeys.Add(key);
            reservedSelection = selectionKeys.Add(resolvedSelectionKey);
            if (!reservedKey || !reservedSelection)
            {
                throw new ArgumentException("Invalid/duplicate pack identity");
            }
            if (double.IsNaN(declaration.Weight) || double.IsInfinity(declaration.Weight)
                || declaration.Weight <= 0 || declaration.Weight > float.MaxValue)
            {
                throw new ArgumentException("Invalid pack weight");
            }
            if (declaration.ActionParticipation.Keys.Any(x => !AuthorXml.ExactKey(x)))
            {
                throw new ArgumentException("Invalid pack-local action participation identity");
            }

            if (declaration.Race != "" && (declaration.Family != "Pawn" || declaration.Target != ""))
                throw new ArgumentException("Use one exact target declaration");
            var target = declaration.Domain;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var batch = new List<AudioCandidate>();
            foreach (var entry in declaration.Entries)
            {
                if (!AuthorXml.ExactKey(entry.Key) || !seen.Add(entry.Key))
                {
                    throw new ArgumentException("Duplicate entry key");
                }

                // F-03: structural/schema checks (including namespaced ActionId) run before Enabled==false skip
                // so a malformed disabled entry can never silently admit a race or directory entry.
                if (!AuthorXml.ActionId(entry.Action))
                {
                    throw new ArgumentException("Invalid entry action identity");
                }
                if ((entry.Sound == "") == (entry.Sounds.Count == 0) || entry.Age.HasValue && !Enum.IsDefined(typeof(Kernel.AgeBucket), entry.Age.Value))
                    throw new ArgumentException("Use exactly one sound or sounds list and a valid age");
                var references = entry.Sound != "" ? (IEnumerable<string>)new[] { entry.Sound } : entry.Sounds;
                foreach (string name in references)
                {
                    if (!AuthorXml.ExactKey(name)) throw new ArgumentException("Exact sound reference required");
                }
                if (entry.Participation.Keys.Any(x => !AuthorXml.ExactKey(x)))
                {
                    throw new ArgumentException("Invalid entry participation identity");
                }
                if (double.IsNaN(entry.Weight) || double.IsInfinity(entry.Weight) || entry.Weight <= 0 || entry.Weight > float.MaxValue
                    || entry.Volume.HasValue && (double.IsNaN(entry.Volume.Value) || double.IsInfinity(entry.Volume.Value) || entry.Volume.Value < 0 || entry.Volume.Value > float.MaxValue)
                    || double.IsNaN(entry.Pitch) || double.IsInfinity(entry.Pitch) || entry.Pitch <= 0 || entry.Pitch > float.MaxValue)
                {
                    throw new ArgumentException("Invalid entry numeric parameters");
                }

                if (entry.Enabled == false)
                {
                    continue;
                }

                if (!definitions.HasAction(entry.Action))
                {
                    AddIssue(key + ":Missing action " + entry.Action, diagnosticOwner, "MissingAction", key, entry.Action);
                    continue;
                }

                var sounds = new List<string>();
                foreach (string name in references.OrderBy(x => x, StringComparer.Ordinal))
                {
                    string? bound = bindSound(name);
                    if (bound == null) AddIssue(key + ":Unbound sound " + name, diagnosticOwner, "UnboundSound", key, name, definitions.KnownAction(entry.Action));
                    else if (!sounds.Contains(bound)) sounds.Add(bound);
                }

                var participation = new Dictionary<string, bool>(declaration.Participation, StringComparer.Ordinal);
                if (declaration.ActionParticipation.TryGetValue(entry.Action, out var actionDefaults))
                {
                    foreach (var setting in actionDefaults)
                    {
                        participation[setting.Key] = setting.Value;
                    }
                }
                foreach (var setting in entry.Participation)
                {
                    participation[setting.Key] = setting.Value;
                }
                if (participation.Keys.Any(x => !AuthorXml.ExactKey(x)))
                {
                    throw new ArgumentException("Invalid entry participation identity");
                }
                batch.Add(new AudioCandidate(key + "/" + entry.Key, sounds.FirstOrDefault() ?? "", entry.Action, target.Target,
                    entry.Weight, entry.Volume ?? 1, target.Family == "Pawn" ? SubjectFamily.PawnRace : SubjectFamily.NonPawn, target.Namespace, pitch: entry.Pitch, participation: participation,
                    packKey: resolvedSelectionKey, packWeight: declaration.Weight, childDomain: target.Child,
                    sounds: sounds, age: entry.Age, egg: entry.Egg));
            }
            foreach (var fallback in declaration.Fallbacks)
            {
                if (!definitions.HasAction(fallback.Key)) { AddIssue(key + ":Missing fallback action " + fallback.Key, diagnosticOwner, "MissingFallbackAction", key, fallback.Key); continue; }
                string? bound = bindSound(fallback.Value);
                if (bound == null) { AddIssue(key + ":Unbound fallback " + fallback.Value, diagnosticOwner, "UnboundFallback", key, fallback.Value, definitions.KnownAction(fallback.Key)); continue; }
                batch.Add(new AudioCandidate(key + "/fallback/" + fallback.Key, bound, fallback.Key, target.Target, 1,
                    family: target.Family == "Pawn" ? SubjectFamily.PawnRace : SubjectFamily.NonPawn, targetNamespace: target.Namespace,
                    packKey: resolvedSelectionKey, packWeight: declaration.Weight, childDomain: target.Child, fallback: true));
            }

            audio.AddRange(batch);
            admittedPacks.Add(new AdmittedVoicePack(key, resolvedSelectionKey, target, declaration.Weight));
            return true;
        }
        catch (Exception error)
        {
            if (reservedKey) packKeys.Remove(key);
            if (reservedSelection) selectionKeys.Remove(resolvedSelectionKey);
            AddIssue(key + ":" + error.Message, diagnosticOwner, "PackRejected", key);
            return false;
        }
    }

}
