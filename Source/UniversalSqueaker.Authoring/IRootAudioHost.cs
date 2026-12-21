using System;
using System.Collections.Generic;
using Verse;

namespace UniversalSqueaker;

// Privileged source input, installed only by the actual management entry. The
// service binds each name itself and never receives a product document or path.
internal interface IRootAudioHost
{
    void Publish(IEnumerable<(string Race, IReadOnlyDictionary<string, string> Sounds)> roots);
    bool CanOffer(SoundDef sound);
    bool Mounted(ThingDef race);
    void StoreError(string target, Exception error, string stage);
    void PublishError(string target, Exception error);
    void Reject(string target, string reason);
}
