using System;
using System.Collections.Generic;
using System.Linq;

namespace UniversalSqueaker.Kernel;

public sealed class AudioPackSelection
{
    public AudioDomain Domain { get; }
    public IReadOnlyList<string> Keys { get; }
    public AudioPackSelection(AudioDomain domain, IEnumerable<string> keys)
    { Domain = domain; Keys = Array.AsReadOnly(keys.ToArray()); }
}
