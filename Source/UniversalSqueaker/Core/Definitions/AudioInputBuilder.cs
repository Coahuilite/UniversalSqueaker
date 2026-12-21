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
    private void AddIssue(string message, string target, string reason, string inputTarget, string? inputSource = null,
        string? action = null, bool detailOnly = false)
    {
        Issues.Add(message);
        IssueRecords.Add(new AuthoringIssue(message, target, reason, detail: message, action: action,
            claim: AuthoringIssue.Inputs(inputTarget, inputSource, action), detailOnly: detailOnly));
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
    /// <summary>The caller supplies the exact resolved domain. A bare defName does not imply Pawn.</summary>
    public bool AddPack(string packageId, string defName, VoicePackDeclaration declaration, BehaviorDomain domain,
        Func<string, string?> bindSound, string? selectionKey = null)
        => AddPack(packageId, defName, declaration, domain, bindSound, selectionKey, null);
    // The native adapter may name the loaded Def; public package/Def strings do not establish that fact.
    internal bool AddPack(string packageId, string defName, VoicePackDeclaration declaration, BehaviorDomain domain,
        Func<string, string?> bindSound, string? selectionKey, string? diagnosticTarget)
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

            declaration.ValidateSubject();
            if (domain.Target != declaration.Subject || domain.Child != declaration.Child
                || domain.Family is "Pawn" or "Thing" && declaration.SubjectKind == "WorldObject"
                || domain.Family == "WorldObject" && declaration.SubjectKind == "Thing")
                throw new ArgumentException("Resolved domain does not match the pack subject");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var batch = new List<AudioCandidate>();
            string? firstFailure = null;
            void MissingReference(string detail, string reason, string reference, string? action = null)
            {
                firstFailure ??= detail;
                AddIssue(key + ":" + detail, diagnosticOwner, reason, key, reference, action, detailOnly: true);
            }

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
                    MissingReference("Missing action " + entry.Action, "MissingAction", entry.Action);
                    continue;
                }

                var sounds = new List<string>();
                foreach (string name in references.OrderBy(x => x, StringComparer.Ordinal))
                {
                    string? bound = bindSound(name);
                    if (bound == null) MissingReference("Unbound sound " + name, "UnboundSound", name, definitions.KnownAction(entry.Action));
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
                batch.Add(new AudioCandidate(key + "/" + entry.Key, sounds.FirstOrDefault() ?? "", entry.Action, domain.Target,
                    entry.Weight, entry.Volume ?? 1, domain.Identity.ResponseFamily, domain.Namespace, pitch: entry.Pitch, participation: participation,
                    packKey: resolvedSelectionKey, packWeight: declaration.Weight, childDomain: domain.Child,
                    sourceDomain: domain.Identity, sounds: sounds, age: entry.Age, egg: entry.Egg));
            }
            foreach (var fallback in declaration.Fallbacks)
            {
                if (!definitions.HasAction(fallback.Key))
                {
                    MissingReference("Missing fallback action " + fallback.Key, "MissingFallbackAction", fallback.Key);
                    continue;
                }
                string? bound = bindSound(fallback.Value);
                if (bound == null)
                {
                    MissingReference("Unbound fallback " + fallback.Value, "UnboundFallback", fallback.Value, definitions.KnownAction(fallback.Key));
                    bound = ""; // Keep the mapping distinct from an undeclared fallback.
                }
                batch.Add(new AudioCandidate(key + "/fallback/" + fallback.Key, bound, fallback.Key, domain.Target, 1,
                    family: domain.Identity.ResponseFamily, targetNamespace: domain.Namespace, sourceDomain: domain.Identity,
                    packKey: resolvedSelectionKey, packWeight: declaration.Weight, childDomain: domain.Child, fallback: true));
            }

            // An empty sound list still represents an exact-age entry. It does not prove any audio bound.
            if (firstFailure != null && !batch.Any(entry => entry.SoundIds.Count > 0))
                AddIssue(key + ":No usable audio; first failure: " + firstFailure, diagnosticOwner, "PackAudioUnavailable", key);
            audio.AddRange(batch);
            admittedPacks.Add(new AdmittedVoicePack(key, resolvedSelectionKey, domain, declaration.Weight));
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
