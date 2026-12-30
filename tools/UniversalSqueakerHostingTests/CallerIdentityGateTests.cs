using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Threading;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.HostingTests.ForeignUi;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker.HostingTests;

/// <summary>Intentional pre-fix mutant matching UsClient before the [NoInlining] Resolve barrier.
/// Exists strictly as a counterfactual control so both the static IL audit and the dynamic .NET 10
/// Tier-1 PGO test fail closed if they ever stop catching the caller-identity regression.</summary>
internal sealed class UnprotectedMutantUsClient
{
    private readonly UsHostBinding binding;
    internal UnprotectedMutantUsClient(UsHostBinding binding) => this.binding = binding;
    internal bool Accepted => binding.IsAccepted;
    internal Delegate? Resolve(string id, int major) => binding.Resolve(id, major);
    internal bool CanWrite => Accepted && binding.Resolve("us.configuration.owner", 1) is Func<bool> owns && owns();
}

internal sealed class PgoSiblingMod : Mod
{
    public PgoSiblingMod(ModContentPack content) : base(content) { }
    public override string SettingsCategory() => "Sibling";
}

internal sealed class PgoProductionHostMod : Mod
{
    private readonly UsClient client;
    private readonly bool catalogReady = true;
    public PgoProductionHostMod(ModContentPack content, UsClient client) : base(content) => this.client = client;
    private bool CanEdit => catalogReady && client.CanWrite;
    public override string SettingsCategory() => CanEdit ? "HostMod" : "";
}

internal sealed class PgoUnprotectedMutantMod : Mod
{
    private readonly UnprotectedMutantUsClient client;
    private readonly bool catalogReady = true;
    public PgoUnprotectedMutantMod(ModContentPack content, UnprotectedMutantUsClient client) : base(content) => this.client = client;
    private bool CanEdit => catalogReady && client.CanWrite;
    public override string SettingsCategory() => CanEdit ? "HostMod" : "";
}

internal static class CallerIdentityGateTests
{
    private static readonly Dictionary<short, OpCode> OpCodeMap = BuildOpCodeMap();

    internal sealed record ClientIlAudit(
        bool FoundType,
        int ResolveCount,
        bool ResolveHasNoInlining,
        bool ResolveHasTailPrefix,
        bool ResolveCallsHostBinding,
        List<string> DirectHostBindingCallers);

    internal static void RunStaticIlAndDynamicPgoChecks(Action<bool, string> check)
    {
        Console.WriteLine("Hosting & SDK: static IL NoInlining/no-tailcall audit & dynamic .NET 10 Tier-1 PGO counterfactual...");
        string hostAsmPath = typeof(UsClient).Assembly.Location;
        check(!string.IsNullOrEmpty(hostAsmPath) && File.Exists(hostAsmPath),
            "compiled host test assembly exists on disk for ECMA-335 IL inspection");

        var prodAudit = InspectClientIl(hostAsmPath, "UniversalSqueaker.Sdk.UsClient");
        check(prodAudit.FoundType && prodAudit.ResolveCount == 1,
            "UsClient defines exactly one Resolve method");
        check(prodAudit.ResolveHasNoInlining,
            "UsClient.Resolve carries MethodImplAttributes.NoInlining");
        check(!prodAudit.ResolveHasTailPrefix,
            "UsClient.Resolve emits no IL tail. prefix");
        check(prodAudit.ResolveCallsHostBinding,
            "UsClient.Resolve directly invokes UsHostBinding.Resolve");
        check(prodAudit.DirectHostBindingCallers.Count == 1
            && prodAudit.DirectHostBindingCallers[0] == "UniversalSqueaker.Sdk.UsClient::Resolve",
            "UsClient.Resolve is the sole direct caller of UsHostBinding.Resolve in UsClient (actual: "
            + string.Join(", ", prodAudit.DirectHostBindingCallers) + ")");

        // Counterfactual static IL check: verify our ECMA-335 audit actually catches the pre-fix mutant.
        var mutantAudit = InspectClientIl(hostAsmPath, typeof(UnprotectedMutantUsClient).FullName!);
        check(mutantAudit.FoundType && !mutantAudit.ResolveHasNoInlining
            && mutantAudit.DirectHostBindingCallers.Any(c => c.EndsWith("::get_CanWrite", StringComparison.Ordinal)),
            "static IL counterfactual detects missing NoInlining and unguarded UsHostBinding.Resolve call in mutant");

        // Dynamic 3-assembly .NET 10 Release Tier-1 PGO test in fresh subprocesses with explicit PGO env flags.
        var prodRun = RunPgoSubprocess("production");
        check(prodRun.ExitCode == 0,
            "dynamic 3-assembly .NET 10 Tier-1 PGO production UsClient keeps caller identity across 75,000 calls ("
            + prodRun.Summary + ")");

        var mutantRun = RunPgoSubprocess("mutant");
        check(mutantRun.ExitCode == 0,
            "dynamic 3-assembly .NET 10 Tier-1 PGO counterfactual mutant reproduces caller-identity loss ("
            + mutantRun.Summary + ")");
    }

    internal static int RunPgoWorker(string mode, Func<string, UsHostBinding> createActiveBinding)
    {
        var bootstrapAsm = typeof(UsHost).Assembly;
        var hostAsm = typeof(Program).Assembly;
        var foreignAsm = typeof(ModOptionsDriver).Assembly;
        if (ReferenceEquals(bootstrapAsm, hostAsm) || ReferenceEquals(hostAsm, foreignAsm) || ReferenceEquals(bootstrapAsm, foreignAsm))
        {
            Console.Error.WriteLine("PGO worker requires 3 distinct CLR assemblies.");
            return 10;
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), "us-pgo-worker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var binding = createActiveBinding(tempRoot);
            var pack = new ModContentPack { PackageId = "example.host", PackageIdPlayerFacing = "example.host", RootDir = tempRoot };
            var sibling = new PgoSiblingMod(pack);

            if (mode == "production")
            {
                var mods = new List<Mod> { sibling, new PgoProductionHostMod(pack, new UsClient(binding)) };
                int totalEmpty = 0;
                for (int round = 0; round < 15; round++)
                {
                    int empty = ModOptionsDriver.CountEmptyCategories(mods, 5000);
                    totalEmpty += empty;
                    if (empty > 0)
                    {
                        Console.Error.WriteLine($"production lost caller identity at round={round} empty={empty}");
                        return 2;
                    }
                    Thread.Sleep(25);
                }
                Console.WriteLine($"production ok rounds=15 totalEmpty={totalEmpty}");
                return 0;
            }

            if (mode == "mutant")
            {
                var mods = new List<Mod> { sibling, new PgoUnprotectedMutantMod(pack, new UnprotectedMutantUsClient(binding)) };
                // Tier-0 warmup check (< Tier-0 call threshold of 30) proves the mutant binding starts valid.
                int tier0Empty = ModOptionsDriver.CountEmptyCategories(mods, 10);
                if (tier0Empty != 0)
                {
                    Console.Error.WriteLine($"mutant failed before Tier-1 PGO (tier0Empty={tier0Empty})");
                    return 4;
                }

                int firstFailRound = -1;
                int failEmpty = 0;
                for (int round = 1; round <= 30; round++)
                {
                    int empty = ModOptionsDriver.CountEmptyCategories(mods, 5000);
                    if (empty > 0)
                    {
                        firstFailRound = round;
                        failEmpty = empty;
                        break;
                    }
                    Thread.Sleep(25);
                }

                if (firstFailRound < 0)
                {
                    Console.Error.WriteLine("mutant never reproduced Tier-1 PGO caller-identity loss across 30 rounds (false-green guard triggered)");
                    return 3;
                }

                Console.WriteLine($"mutant reproduced PGO GDV caller-identity loss at round={firstFailRound} empty={failEmpty}");
                return 0;
            }

            Console.Error.WriteLine("Unknown --pgo-worker mode: " + mode);
            return 11;
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static (int ExitCode, string Summary) RunPgoSubprocess(string mode)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Missing Environment.ProcessPath");
        string entryDll = Assembly.GetEntryAssembly()?.Location ?? throw new InvalidOperationException("Missing entry assembly location");
        bool isDotnetHost = string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase);

        var startInfo = new ProcessStartInfo
        {
            FileName = exe,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (isDotnetHost) startInfo.ArgumentList.Add(entryDll);
        startInfo.ArgumentList.Add("--pgo-worker=" + mode);

        startInfo.Environment["DOTNET_TieredCompilation"] = "1";
        startInfo.Environment["DOTNET_TieredPGO"] = "1";
        startInfo.Environment["DOTNET_TC_QuickJitForLoops"] = "1";
        startInfo.Environment["DOTNET_ReadyToRun"] = "0";

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start PGO worker subprocess.");
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(30000))
        {
            try { process.Kill(true); } catch { }
            return (-1, "timeout");
        }

        string detail = (stdout + " " + stderr).Trim().Replace('\r', ' ').Replace('\n', ' ');
        return (process.ExitCode, detail);
    }

    private static ClientIlAudit InspectClientIl(string assemblyPath, string typeFullName)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();

        TypeDefinitionHandle targetHandle = default;
        var ownedTypes = new HashSet<TypeDefinitionHandle>();
        foreach (var h in reader.TypeDefinitions)
        {
            var td = reader.GetTypeDefinition(h);
            if (!td.IsNested && FullTypeName(reader, td) == typeFullName)
            {
                targetHandle = h;
                ownedTypes.Add(h);
                break;
            }
        }

        if (targetHandle.IsNil)
            return new ClientIlAudit(false, 0, false, false, false, new List<string>());

        // Include nested compiler-generated closure/state-machine types declared under the target type.
        bool added;
        do
        {
            added = false;
            foreach (var h in reader.TypeDefinitions)
            {
                if (ownedTypes.Contains(h)) continue;
                var td = reader.GetTypeDefinition(h);
                if (td.IsNested && ownedTypes.Contains(td.GetDeclaringType()))
                {
                    ownedTypes.Add(h);
                    added = true;
                }
            }
        } while (added);

        int resolveCount = 0;
        bool resolveHasNoInlining = false;
        bool resolveHasTailPrefix = false;
        bool resolveCallsHostBinding = false;
        var directCallers = new List<string>();

        foreach (var typeHandle in ownedTypes)
        {
            var td = reader.GetTypeDefinition(typeHandle);
            string ownerName = typeHandle == targetHandle ? typeFullName : typeFullName + "+" + reader.GetString(td.Name);
            foreach (var mh in td.GetMethods())
            {
                var method = reader.GetMethodDefinition(mh);
                string methodName = reader.GetString(method.Name);
                bool isTargetResolve = typeHandle == targetHandle && methodName == "Resolve";

                bool hasTail = false;
                bool callsHostBindingResolve = false;
                if (method.RelativeVirtualAddress != 0)
                {
                    var body = pe.GetMethodBody(method.RelativeVirtualAddress);
                    ScanIl(body.GetILBytes() ?? Array.Empty<byte>(), reader, out hasTail, out callsHostBindingResolve);
                }

                if (callsHostBindingResolve)
                    directCallers.Add(ownerName + "::" + methodName);

                if (isTargetResolve)
                {
                    resolveCount++;
                    resolveHasNoInlining = ((MethodImplAttributes)method.ImplAttributes & MethodImplAttributes.NoInlining) != 0;
                    resolveHasTailPrefix = hasTail;
                    resolveCallsHostBinding = callsHostBindingResolve;
                }
            }
        }

        return new ClientIlAudit(true, resolveCount, resolveHasNoInlining, resolveHasTailPrefix, resolveCallsHostBinding, directCallers);
    }

    private static void ScanIl(byte[] il, MetadataReader reader, out bool hasTailPrefix, out bool callsHostBindingResolve)
    {
        hasTailPrefix = false;
        callsHostBindingResolve = false;
        int i = 0;
        while (i < il.Length)
        {
            byte first = il[i++];
            short value = first == 0xFE ? (short)(0xFE00 | il[i++]) : first;
            if (!OpCodeMap.TryGetValue(value, out var op))
                throw new InvalidOperationException($"Unknown IL opcode 0x{value:X4} at offset {i - 1}.");

            if (op == OpCodes.Tailcall) hasTailPrefix = true;

            int operandAt = i;
            switch (op.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    i += 1;
                    break;
                case OperandType.InlineVar:
                    i += 2;
                    break;
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    i += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    i += 8;
                    break;
                case OperandType.InlineSwitch:
                    int count = BitConverter.ToInt32(il, i);
                    i += 4 + count * 4;
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported IL operand type {op.OperandType}.");
            }

            if (op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Jmp || op == OpCodes.Ldftn || op == OpCodes.Ldvirtftn)
            {
                int token = BitConverter.ToInt32(il, operandAt);
                if (IsHostBindingResolveToken(reader, MetadataTokens.EntityHandle(token)))
                    callsHostBindingResolve = true;
            }
        }
    }

    private static bool IsHostBindingResolveToken(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.MemberReference)
        {
            var mr = reader.GetMemberReference((MemberReferenceHandle)handle);
            if (reader.GetString(mr.Name) != "Resolve") return false;
            if (mr.Parent.Kind == HandleKind.TypeReference)
            {
                var tr = reader.GetTypeReference((TypeReferenceHandle)mr.Parent);
                return reader.GetString(tr.Namespace) == "UniversalSqueaker.Hosting"
                    && reader.GetString(tr.Name) == "UsHostBinding";
            }
            if (mr.Parent.Kind == HandleKind.TypeDefinition)
            {
                var td = reader.GetTypeDefinition((TypeDefinitionHandle)mr.Parent);
                return FullTypeName(reader, td) == "UniversalSqueaker.Hosting.UsHostBinding";
            }
        }
        else if (handle.Kind == HandleKind.MethodDefinition)
        {
            var md = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
            if (reader.GetString(md.Name) != "Resolve") return false;
            var td = reader.GetTypeDefinition(md.GetDeclaringType());
            return FullTypeName(reader, td) == "UniversalSqueaker.Hosting.UsHostBinding";
        }
        return false;
    }

    private static string FullTypeName(MetadataReader reader, TypeDefinition td)
    {
        string ns = reader.GetString(td.Namespace);
        string name = reader.GetString(td.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private static Dictionary<short, OpCode> BuildOpCodeMap()
    {
        var map = new Dictionary<short, OpCode>();
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode op) map[op.Value] = op;
        }
        return map;
    }
}
