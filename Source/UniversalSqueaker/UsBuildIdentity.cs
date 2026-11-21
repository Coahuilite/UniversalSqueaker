using System;
using System.Linq;
using System.Reflection;

namespace UniversalSqueaker;

internal static class UsBuildIdentity
{
    internal static readonly Version CarrierApiMinimum = ReadVersion("UniversalSqueaker.CarrierApiMinimum");
    internal static readonly Version CarrierApiExclusiveMaximum = ReadVersion("UniversalSqueaker.CarrierApiExclusiveMaximum");

    private static Version ReadVersion(string key)
    {
        var value = typeof(UsBuildIdentity).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == key).Value;
        return Version.Parse(value ?? throw new InvalidOperationException("Missing build identity: " + key));
    }
}
