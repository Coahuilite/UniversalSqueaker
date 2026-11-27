using System;
using System.Collections.Generic;
using System.Linq;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

// The shipped FL0.9 consumers pass the same frozen vector to bindings and retained snapshots.
// The separate Legacy08 author build keeps its original read-only copy path.
internal static class UsBehaviorChoices
{
    internal static IReadOnlyList<UiChoice<T>> Empty<T>()
#if !US_PREVIEW_NEUTRAL || US_FULL_PREVIEW
        => UiImmutableChoices<T>.Empty;
#else
        => Array.Empty<UiChoice<T>>();
#endif

    internal static IReadOnlyList<UiChoice<T>> Freeze<T>(IReadOnlyList<UiChoice<T>> choices)
#if !US_PREVIEW_NEUTRAL || US_FULL_PREVIEW
        => UiImmutableChoices<T>.From(choices);
#else
        => Array.AsReadOnly(choices.ToArray());
#endif
}

// Source choices depend on the exact domain, the immutable directory publication and the
// actual translated inherit/rejection captions. The caller still reads current source intent.
// Keep only one entry, not a cache of previously visited domains or directories.
internal sealed class UsBehaviorSourceChoiceCache
{
    private readonly string rejectedValue;
    private BehaviorDomain? domain;
    private BehaviorSourceDirectory? directory;
    private string? inherit, rejected;
    private IReadOnlyList<UiChoice<string>>? choices;

    internal UsBehaviorSourceChoiceCache(string rejectedValue) => this.rejectedValue = rejectedValue;

    internal IReadOnlyList<UiChoice<string>> Read(BehaviorDomain currentDomain, BehaviorSourceDirectory currentDirectory,
        string inheritCaption, string? rejectedCaption)
    {
        if (choices != null && Equals(domain, currentDomain) && ReferenceEquals(directory, currentDirectory)
            && inherit == inheritCaption && rejected == rejectedCaption) return choices;

        var next = new List<UiChoice<string>> { new(inheritCaption, "") };
        if (rejectedCaption != null) next.Add(new UiChoice<string>(rejectedCaption, rejectedValue));
        next.AddRange(currentDirectory.Candidates(currentDomain).Select(source => new UiChoice<string>(source.Id, source.Id)));
        var frozen = UsBehaviorChoices.Freeze(next);
        domain = currentDomain; directory = currentDirectory;
        inherit = inheritCaption; rejected = rejectedCaption;
        return choices = frozen;
    }
}
