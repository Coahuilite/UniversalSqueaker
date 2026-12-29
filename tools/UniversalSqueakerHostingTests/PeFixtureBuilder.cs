using System;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace UniversalSqueaker.HostingTests;

/// <summary>
/// Emits standards-compliant ECMA-335 PE/CLI assemblies in memory so FrameworkManifest.Read and
/// BootstrapConflict execute real SHA-256 + PEReader + MetadataReader verification on real bytes.
/// </summary>
internal static class PeFixtureBuilder
{
    internal static byte[] BuildAssembly(string assemblyName, Version version,
        params (string Name, Version Version)[] references)
    {
        var metadata = new MetadataBuilder();
        var mvid = metadata.GetOrAddGuid(Guid.NewGuid());
        metadata.AddModule(0, metadata.GetOrAddString(assemblyName + ".dll"), mvid, default, default);
        metadata.AddAssembly(
            metadata.GetOrAddString(assemblyName),
            version,
            default,
            default,
            default,
            AssemblyHashAlgorithm.Sha1);

        foreach (var (refName, refVersion) in references)
        {
            metadata.AddAssemblyReference(
                metadata.GetOrAddString(refName),
                refVersion,
                default,
                default,
                default,
                default);
        }

        metadata.AddTypeDefinition(
            default,
            default,
            metadata.GetOrAddString("<Module>"),
            default,
            MetadataTokens.FieldDefinitionHandle(1),
            MetadataTokens.MethodDefinitionHandle(1));

        var peHeader = new PEHeaderBuilder(imageCharacteristics: Characteristics.ExecutableImage | Characteristics.Dll);
        var peBuilder = new ManagedPEBuilder(
            peHeader,
            new MetadataRootBuilder(metadata),
            new BlobBuilder(),
            flags: CorFlags.ILOnly);

        var peBlob = new BlobBuilder();
        peBuilder.Serialize(peBlob);
        return peBlob.ToArray();
    }
}
