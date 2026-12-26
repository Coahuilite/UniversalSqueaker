using System;
using System.Collections.Generic;
using System.Linq;

namespace UniversalSqueaker.Hosting;

internal static class FrameworkElection
{
    internal static FrameworkImage? Choose(IEnumerable<FrameworkImage> verified,
        IReadOnlyDictionary<string, Requirement> demands)
    {
        // All inputs already have the same target and generation. Carrier identity breaks ties
        // only between interchangeable copies. The newest authenticated time belongs to the image.
        var images = verified.GroupBy(x => (x.Version, x.Digest)).Select(group =>
        {
            var copies = group.OrderBy(x => x.PackageId, StringComparer.Ordinal).ToArray();
            var image = copies[0] with { BuildTimeUtc = copies.Max(x => x.BuildTimeUtc) };
            int coverage = demands.Values.Count(range => range.Allows(image.Version));
            UsLocatorEntry.Report(0, $"candidate={image.Version} build={image.BuildTimeUtc:O} sha256={image.Digest} " +
                $"compatible={coverage} sources={string.Join(",", copies.Select(x => x.PackageId))}");
            return (Image: image, Coverage: coverage);
        });

        var eligible = new List<(FrameworkImage Image, int Coverage)>();
        foreach (var group in images.GroupBy(x => (x.Image.Version, x.Image.BuildTimeUtc)))
        {
            if (group.Count() == 1) eligible.Add(group.Single());
            else UsLocatorEntry.Report(1, $"candidate={group.Key.Version} build={group.Key.BuildTimeUtc:O} " +
                "reason=AmbiguousSignedImages excluded=" + string.Join(",", group.Select(x => x.Image.Digest)));
        }

        if (eligible.Count == 0) return null;
        if (eligible.Count == 1) return eligible[0].Image;
        return eligible.OrderByDescending(x => x.Coverage)
            .ThenByDescending(x => x.Image.Version)
            .ThenByDescending(x => x.Image.BuildTimeUtc)
            .First().Image;
    }
}
