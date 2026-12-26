using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>Native UI metadata for an admitted AudioCatalog pack. Not a Def or another audio reader.</summary>
public sealed class VoicePackInfo
{
    public string defName = "", label = "", description = "", raceDefName = "", targetDefName = "";
    public ModContentPack? modContentPack;
    public SqueakVoicePackScope scope;
    public float weight = 1;
    public string LabelCap => label;
#if US_OFFICIAL
    internal int MappedActions;
    internal bool HasBoundSounds { get; set; }
    public int CountPlayableActions() => MappedActions;
#else
    public IReadOnlyList<AudioCandidate> Entries = Array.Empty<AudioCandidate>();
    // An empty exact-age entry still participates in routing, but has no bound sound.
    internal bool HasBoundSounds => Entries.Any(entry => entry.SoundIds.Count != 0);
    public int CountPlayableActions() => Entries.Select(x => x.Action).Distinct(StringComparer.Ordinal).Count();
#endif
    internal string OwnerId => UsPackageIdentity.Of(modContentPack);
    public bool TryGetPackKey(out string key)
    {
        string package = OwnerId;
        key = package + ":" + defName;
        return package != "" && defName != "";
    }
}
#if !US_FRAMEWORK
/// <summary>Last-wins selection. Existing Pawn rows keep their exact spelling. An object row
/// names its own definition database and never populates either Pawn column.</summary>
public class VoicePackSelectionRecord : IExposable
{
    public SqueakVoicePackScope scope = SqueakVoicePackScope.Unspecified;
    public string raceDefName = "";
    public string xenotypeDefName = "";
    public string objectDefName = "";
    public List<string> enabledPackKeys = new();

    public void ExposeData()
    {
        Scribe_Values.Look(ref scope, "scope", SqueakVoicePackScope.Unspecified);
        Scribe_Values.Look(ref raceDefName, "raceDefName", "");
        Scribe_Values.Look(ref xenotypeDefName, "xenotypeDefName", "");
        Scribe_Values.Look(ref objectDefName, "objectDefName", "");
        Scribe_Collections.Look(ref enabledPackKeys, "enabledPackKeys", LookMode.Value);
        enabledPackKeys ??= new List<string>();
    }

    internal bool TryDomain(out Kernel.AudioDomain domain)
    {
        domain = default;
        if (scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject)
        {
            if (raceDefName != "" || xenotypeDefName != "") return false;
            try { domain = Kernel.AudioDomain.NativeObject(scope.ToString(), objectDefName); }
            catch (ArgumentException) { return false; }
            return true;
        }
        return objectDefName == "" && (scope == SqueakVoicePackScope.Race
            || scope == SqueakVoicePackScope.Xenotype && !string.IsNullOrEmpty(xenotypeDefName))
            && Kernel.AudioDomains.TryCreate(raceDefName, scope == SqueakVoicePackScope.Xenotype ? xenotypeDefName : "", out domain);
    }

    /// <summary>2b-2: record domain identity (scope, raceDefName, xenotypeDefName) field match.
    /// Consumers pass the exact race they are addressing; there is no implicit product race.</summary>
    internal static bool SameDomain(VoicePackSelectionRecord? record, SqueakVoicePackScope scope, string raceDefName, string xenotypeDefName)
        => record != null && record.objectDefName == ""
           && record.scope == scope
           && string.Equals(record.raceDefName, raceDefName, StringComparison.Ordinal)
           && string.Equals(record.xenotypeDefName, xenotypeDefName, StringComparison.Ordinal);
}

public readonly struct SqueakVoicePackDomainStatus
{
    public readonly SqueakVoicePackDomainState State;
    public readonly IReadOnlyList<string> EnabledKeys;
    public SqueakVoicePackDomainStatus(SqueakVoicePackDomainState state, IReadOnlyList<string> enabledKeys) { State = state; EnabledKeys = enabledKeys; }
}
#endif
