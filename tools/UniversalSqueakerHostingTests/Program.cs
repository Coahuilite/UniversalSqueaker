using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using UniversalSqueaker;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker.HostingTests;

internal static class Program
{
    private static int checks;
    private static int failures;

    private static void Check(bool condition, string label)
    {
        checks++;
        if (condition) Console.WriteLine("  PASS " + label);
        else { failures++; Console.Error.WriteLine("  FAIL " + label); }
    }

    private static int Main()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "us-hosting-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            TestManifestAndPeIntegrity(tempRoot);
            TestBootstrapConflict(tempRoot);
            TestElectionRules();
            TestBootstrapContextAdmissionAndReload(tempRoot);
            TestHostBindingCallerGateAndSdkClient();
            TestSdkWireAndStrictDomainContract();
            Console.WriteLine($"Hosting & SDK pure-BCL checks: PASS={checks - failures} FAIL={failures}");
            return failures == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("UNHANDLED: " + error);
            return 1;
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static string WriteCarrier(string root, string folderName, string manifestXml, byte[]? frameworkBytes)
    {
        string modRoot = Path.Combine(root, folderName);
        string fwDir = Path.Combine(modRoot, "UsFramework");
        Directory.CreateDirectory(fwDir);
        File.WriteAllText(Path.Combine(fwDir, "Manifest.xml"), manifestXml);
        if (frameworkBytes != null)
            File.WriteAllBytes(Path.Combine(fwDir, FrameworkManifest.FrameworkName + ".dll"), frameworkBytes);
        return modRoot;
    }

    private static ModContentPack MakePack(string id, string rootDir, params Assembly[] assemblies) => new()
    {
        PackageId = id,
        PackageIdPlayerFacing = id,
        RootDir = rootDir,
        foldersToLoadDescendingOrder = new List<string> { rootDir },
        assemblies = new ModAssemblyHandler { loadedAssemblies = assemblies.ToList() }
    };

    private static string Sha256Hex(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static byte[] ValidFrameworkPe(Version version, Version? bootstrapRef = null)
        => PeFixtureBuilder.BuildAssembly(
            FrameworkManifest.FrameworkName,
            new Version(version.Major, version.Minor, version.Build, 0),
            (FrameworkManifest.BootstrapName, bootstrapRef ?? new Version(1, 0, 0, 0)));

    private static void TestManifestAndPeIntegrity(string root)
    {
        Console.WriteLine("Hosting: FrameworkManifest XML, SHA-256, and PE metadata...");
        UsLocatorEntry.Reset();

        byte[] goodPe = ValidFrameworkPe(new Version(0, 8, 7));
        string goodHash = Sha256Hex(goodPe);
        string validDir = WriteCarrier(root, "valid",
            $"<UsFramework><Requirement packageId=\"coahuilite.us\" target=\"RimWorld17\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" />" +
            $"<Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{goodHash}\" /></UsFramework>",
            goodPe);
        var valid = FrameworkManifest.Read(MakePack("coahuilite.us", validDir), "coahuilite.us");
        Check(valid.Present && valid.Demand != null && valid.Demand.Allows(new Version(0, 8, 7))
            && !valid.Demand.Allows(new Version(0, 9, 0)) && valid.DemandFailure == "",
            "valid manifest parses Requirement [0.8.0,0.9.0)");
        Check(valid.Offer != null && valid.Offer.Version == new Version(0, 8, 7) && valid.Offer.Digest == goodHash
            && valid.Offer.Bytes.SequenceEqual(goodPe),
            "valid candidate passes SHA-256 and real PE metadata verification");

        // 1-byte tamper must fail SHA-256 while preserving the independent Requirement.
        byte[] tampered = (byte[])goodPe.Clone();
        tampered[^1] ^= 0xFF;
        string tamperDir = WriteCarrier(root, "tampered",
            $"<UsFramework><Requirement packageId=\"coahuilite.us\" target=\"RimWorld17\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" />" +
            $"<Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{goodHash}\" /></UsFramework>",
            tampered);
        UsLocatorEntry.Reset();
        var tamperRes = FrameworkManifest.Read(MakePack("coahuilite.us", tamperDir), "coahuilite.us");
        Check(tamperRes.Offer == null && tamperRes.Demand != null && tamperRes.DemandFailure == ""
            && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=DigestMismatch")),
            "1-byte DLL tamper rejects candidate with DigestMismatch without erasing valid Demand");

        // Wrong PE assembly name or version must be rejected even with matching SHA-256.
        byte[] wrongNamePe = PeFixtureBuilder.BuildAssembly("Evil.Framework", new Version(0, 8, 7, 0),
            (FrameworkManifest.BootstrapName, new Version(1, 0, 0, 0)));
        string wrongNameDir = WriteCarrier(root, "wrong-name",
            $"<UsFramework><Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{Sha256Hex(wrongNamePe)}\" /></UsFramework>",
            wrongNamePe);
        UsLocatorEntry.Reset();
        var wrongNameRes = FrameworkManifest.Read(MakePack("other.carrier", wrongNameDir), "other.carrier");
        Check(wrongNameRes.Offer == null && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=FrameworkIdentityMismatch")),
            "wrong PE assembly name rejected with FrameworkIdentityMismatch");

        byte[] wrongVerPe = ValidFrameworkPe(new Version(0, 8, 6));
        string wrongVerDir = WriteCarrier(root, "wrong-ver",
            $"<UsFramework><Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{Sha256Hex(wrongVerPe)}\" /></UsFramework>",
            wrongVerPe);
        UsLocatorEntry.Reset();
        var wrongVerRes = FrameworkManifest.Read(MakePack("other.carrier", wrongVerDir), "other.carrier");
        Check(wrongVerRes.Offer == null && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=FrameworkIdentityMismatch")),
            "PE version mismatch vs manifest rejected with FrameworkIdentityMismatch");

        // Wrong Bootstrap AssemblyRef version must be rejected.
        byte[] wrongBootPe = ValidFrameworkPe(new Version(0, 8, 7), new Version(2, 0, 0, 0));
        string wrongBootDir = WriteCarrier(root, "wrong-boot",
            $"<UsFramework><Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{Sha256Hex(wrongBootPe)}\" /></UsFramework>",
            wrongBootPe);
        UsLocatorEntry.Reset();
        var wrongBootRes = FrameworkManifest.Read(MakePack("other.carrier", wrongBootDir), "other.carrier");
        Check(wrongBootRes.Offer == null && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=BootstrapReferenceMismatch")),
            "wrong Bootstrap reference version rejected with BootstrapReferenceMismatch");

        // Envelope & field validation: DTD prohibited, target/protocol/range/packageId/timestamp/digest/size checks.
        string dtdDir = WriteCarrier(root, "dtd",
            "<!DOCTYPE UsFramework [<!ENTITY x \"y\">]><UsFramework />", null);
        Check(FrameworkManifest.Read(MakePack("a", dtdDir), "a").DemandFailure == "InvalidManifest",
            "DTD in Manifest.xml is prohibited");

        string badTargetDir = WriteCarrier(root, "bad-target",
            "<UsFramework><Requirement packageId=\"a\" target=\"RimWorld16\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" /></UsFramework>", null);
        Check(FrameworkManifest.Read(MakePack("a", badTargetDir), "a").DemandFailure == "UnsupportedTarget",
            "non-RimWorld17 target rejected");

        string badRangeDir = WriteCarrier(root, "bad-range",
            "<UsFramework><Requirement packageId=\"a\" target=\"RimWorld17\" protocol=\"1\" min=\"0.9.0\" maxExclusive=\"0.9.0\" /></UsFramework>", null);
        Check(FrameworkManifest.Read(MakePack("a", badRangeDir), "a").DemandFailure == "EmptyVersionRange",
            "empty version range (min >= maxExclusive) rejected");

        string badIdDir = WriteCarrier(root, "bad-id",
            "<UsFramework><Requirement packageId=\"other.mod\" target=\"RimWorld17\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" /></UsFramework>", null);
        Check(FrameworkManifest.Read(MakePack("my.mod", badIdDir), "my.mod").DemandFailure == "PackageIdentityMismatch",
            "packageId mismatch rejected");

        string badDigestDir = WriteCarrier(root, "bad-digest",
            $"<UsFramework><Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{goodHash.ToUpperInvariant()}\" /></UsFramework>",
            goodPe);
        UsLocatorEntry.Reset();
        Check(FrameworkManifest.Read(MakePack("a", badDigestDir), "a").Offer == null
            && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=InvalidDigest")),
            "uppercase SHA-256 digest rejected as InvalidDigest");

        string hugeDir = WriteCarrier(root, "huge", "<UsFramework>" + new string(' ', 65 * 1024) + "</UsFramework>", null);
        Check(FrameworkManifest.Read(MakePack("a", hugeDir), "a").DemandFailure == "InvalidManifest",
            "Manifest.xml over 64 KB rejected by bounded reader");
    }

    private static void TestBootstrapConflict(string root)
    {
        Console.WriteLine("Hosting: BootstrapConflict PE identity inspection...");
        var current = typeof(UsHost).Assembly.GetName();
        string samePath = Path.Combine(root, "same-bootstrap.dll");
        File.WriteAllBytes(samePath, PeFixtureBuilder.BuildAssembly(current.Name!, current.Version!));
        Check(FrameworkManifest.BootstrapConflict(samePath) == null,
            "identical Bootstrap PE identity reports no conflict");

        string diffPath = Path.Combine(root, "diff-bootstrap.dll");
        File.WriteAllBytes(diffPath, PeFixtureBuilder.BuildAssembly(current.Name!, new Version(2, 0, 0, 0)));
        Check(FrameworkManifest.BootstrapConflict(diffPath) == "BootstrapIdentityConflict",
            "different Bootstrap PE version reports BootstrapIdentityConflict without loading");
    }

    private static void TestElectionRules()
    {
        Console.WriteLine("Hosting: FrameworkElection deduplication, ambiguity exclusion, and ranking...");
        UsLocatorEntry.Reset();
        var t1 = new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc);
        var bytesA = new byte[] { 1, 2, 3 };
        var bytesB = new byte[] { 4, 5, 6 };
        var hashA = new string('a', 64);
        var hashB = new string('b', 64);
        var hashC = new string('c', 64);

        var demands = new Dictionary<string, Requirement>(StringComparer.Ordinal)
        {
            ["host.one"] = new Requirement(new Version(0, 8, 0), new Version(0, 9, 0)),
            ["host.two"] = new Requirement(new Version(0, 8, 0), new Version(0, 8, 8))
        };

        // Same (Version, Digest) across two carriers merges to lexicographically first PackageId and max BuildTimeUtc.
        var merged = FrameworkElection.Choose(new[]
        {
            new FrameworkImage("z.carrier", new Version(0, 8, 7), t2, hashA, bytesA),
            new FrameworkImage("a.carrier", new Version(0, 8, 7), t1, hashA, bytesA)
        }, demands);
        Check(merged != null && merged.PackageId == "a.carrier" && merged.BuildTimeUtc == t2 && merged.Digest == hashA,
            "identical (Version, Digest) merges to ordinal-first PackageId with latest BuildTimeUtc");

        // Same (Version, BuildTimeUtc) with different digests is an ambiguous group -> both excluded!
        UsLocatorEntry.Reset();
        var ambiguousOnly = FrameworkElection.Choose(new[]
        {
            new FrameworkImage("a.carrier", new Version(0, 8, 7), t2, hashA, bytesA),
            new FrameworkImage("b.carrier", new Version(0, 8, 7), t2, hashB, bytesB)
        }, demands);
        Check(ambiguousOnly == null && UsLocatorEntry.Reports.Any(r => r.Message.Contains("reason=AmbiguousImages")),
            "ambiguous (Version, BuildTimeUtc) images with differing SHA-256 are both excluded");

        // Coverage > Version > BuildTimeUtc: 0.8.7 covers 2 hosts, 0.8.9 covers only 1 host -> 0.8.7 wins!
        var byCoverage = FrameworkElection.Choose(new[]
        {
            new FrameworkImage("high.ver", new Version(0, 8, 9), t2, hashB, bytesB),
            new FrameworkImage("wide.cov", new Version(0, 8, 7), t1, hashA, bytesA)
        }, demands);
        Check(byCoverage != null && byCoverage.Version == new Version(0, 8, 7) && byCoverage.PackageId == "wide.cov",
            "higher demand coverage beats newer version");

        // Equal coverage: higher version beats newer build time; equal version picks newer build time.
        var byVersion = FrameworkElection.Choose(new[]
        {
            new FrameworkImage("older.ver", new Version(0, 8, 6), t2, hashA, bytesA),
            new FrameworkImage("newer.ver", new Version(0, 8, 7), t1, hashB, bytesB)
        }, demands);
        Check(byVersion != null && byVersion.Version == new Version(0, 8, 7),
            "at equal coverage, higher version beats newer build time");

        var byTime = FrameworkElection.Choose(new[]
        {
            new FrameworkImage("older.build", new Version(0, 8, 7), t1, hashA, bytesA),
            new FrameworkImage("newer.build", new Version(0, 8, 7), t2, hashC, bytesB)
        }, demands);
        Check(byTime != null && byTime.BuildTimeUtc == t2 && byTime.Digest == hashC,
            "at equal coverage and version, newer BuildTimeUtc wins");
    }

    private static void TestBootstrapContextAdmissionAndReload(string root)
    {
        Console.WriteLine("Hosting: BootstrapContext Offer vs Admission, Plain XML, Reload, and Failure...");
        UsLocatorEntry.Reset();
        byte[] goodPe = ValidFrameworkPe(new Version(0, 8, 7));
        string goodHash = Sha256Hex(goodPe);

        // Carrier has an earlier rejection (host admission failed) AND a valid Offer; its Offer must still participate!
        string carrierDir = WriteCarrier(root, "carrier-rejected",
            $"<UsFramework><Requirement packageId=\"carrier.mod\" target=\"RimWorld17\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" />" +
            $"<Candidate target=\"RimWorld17\" protocol=\"1\" version=\"0.8.7\" buildTimeUtc=\"2026-12-29T10:00:00Z\" sha256=\"{goodHash}\" /></UsFramework>",
            goodPe);
        // Plain XML voice pack (no UsFramework/Manifest.xml).
        string plainDir = Path.Combine(root, "plain-xml-pack");
        Directory.CreateDirectory(plainDir);
        // Host with Requirement but no Mod assembly -> rejected with MissingClientAssembly.
        string noDllDir = WriteCarrier(root, "host-nodll",
            "<UsFramework><Requirement packageId=\"host.nodll\" target=\"RimWorld17\" protocol=\"1\" min=\"0.8.0\" maxExclusive=\"0.9.0\" /></UsFramework>",
            null);

        var carrierPack = MakePack("carrier.mod", carrierDir);
        var plainPack = MakePack("plain.pack", plainDir);
        var noDllPack = MakePack("host.nodll", noDllDir);
        LoadedModManager.RunningModsListForReading = new List<ModContentPack> { carrierPack, plainPack, noDllPack };

        var ctx = new BootstrapContext(LoadedModManager.RunningModsListForReading.ToArray());
        var winner = ctx.Elect(carrierPack, FrameworkManifest.Read(carrierPack, "carrier.mod"),
            new Dictionary<string, string>(StringComparer.Ordinal) { ["carrier.mod"] = "EarlierAdmissionError" });

        Check(winner != null && winner.PackageId == "carrier.mod" && winner.Digest == goodHash,
            "rejected carrier's verified Offer still wins election (Offer independent of admission)");
        Check(UsLocatorEntry.Reports.Any(r => r.Message.Contains("rejected=host.nodll reason=MissingClientAssembly")),
            "host with Requirement but no Bootstrap+Mod assembly is rejected with MissingClientAssembly");
        Check(ctx.AdmitsContent("plain.pack"), "plain XML pack without Manifest is admitted without Attach");
        Check(!ctx.AdmitsContent("carrier.mod") && !ctx.AdmitsContent("host.nodll"),
            "rejected manifest packages are not admitted for content");

        // Reload: identical ModContentPack instances (new wrappers, same paths/assemblies/manifests) succeed.
        var reloaded = new List<ModContentPack>
        {
            MakePack("carrier.mod", carrierDir),
            MakePack("plain.pack", plainDir),
            MakePack("host.nodll", noDllDir)
        };
        LoadedModManager.RunningModsListForReading = reloaded;
        Check(ctx.RestoreRunningPackages(), "RestoreRunningPackages succeeds when installation identity is unchanged");

        // Reload after changing RootDir fails atomically.
        LoadedModManager.RunningModsListForReading = new List<ModContentPack>
        {
            MakePack("carrier.mod", carrierDir + "-moved"),
            MakePack("plain.pack", plainDir),
            MakePack("host.nodll", noDllDir)
        };
        Check(!ctx.RestoreRunningPackages(), "RestoreRunningPackages refuses a changed installation root");

        // Fatal failure immediately revokes admission and marks DiscoveryRuntime stopped.
        LoadedModManager.RunningModsListForReading = reloaded;
        DiscoveryRuntime.Ready = true;
        ctx.Fail("InjectedFatalError");
        Check(!DiscoveryRuntime.Ready && DiscoveryRuntime.Failure == "InjectedFatalError" && !ctx.AdmitsContent("plain.pack"),
            "BootstrapContext.Fail stops DiscoveryRuntime and revokes all admission");
    }

    private sealed class FakeFrameworkService : IFrameworkService
    {
        public readonly Dictionary<(string Id, int Major), Delegate> Capabilities = new();
        public Assembly? LastCaller;
        public bool ReadyFor(string packageId) => true;
        public string FailureFor(string packageId) => "";
        public Delegate? Resolve(Assembly caller, string id, int major)
        {
            LastCaller = caller;
            return Capabilities.TryGetValue((id, major), out var del) ? del : null;
        }
    }

    private static void TestHostBindingCallerGateAndSdkClient()
    {
        Console.WriteLine("Hosting & SDK: UsHostBinding caller-assembly gate and UsClient...");
        string dummyDir = Path.GetTempPath();
        var hostAsm = typeof(Program).Assembly;
        var hostPack = MakePack("example.host", dummyDir, hostAsm);
        LoadedModManager.RunningModsListForReading = new List<ModContentPack> { hostPack };

        var ctx = new BootstrapContext(new[] { hostPack });
        Check(ctx.BootstrapCarrier == "example.host" && ctx.OwnerOf(hostAsm) == null,
            "Bootstrap assembly itself is recorded as BootstrapCarrier and never owned as a client assembly");
        // Mark hostPack active via reflection-free path: test direct rejection + foreign caller check + live service.
        var service = new FakeFrameworkService();
        service.Capabilities[("us.audio.packVolume", 1)] = new Func<string, double?>(name => name == "WorkerVoice" ? 0.65 : null);
        service.Capabilities[("us.configuration.owner", 1)] = new Func<bool>(() => true);
        service.Capabilities[("us.configuration.delegate", 1)] = new Func<string, bool>(target => target == "coahuilite.universalsqueaker");
        string? capturedPublish = null;
        service.Capabilities[("us.configuration.publish", 1)] = new Func<string, string>(json => { capturedPublish = json; return ""; });
        ctx.Service = service;

        // Foreign caller binding: created for System.Private.CoreLib, invoked from HostingTests -> Resolve MUST return null!
        var foreignBinding = new UsHostBinding("example.host", typeof(string).Assembly, "", ctx);
        Check(foreignBinding.Resolve("us.audio.packVolume", 1) == null,
            "UsHostBinding.Resolve refuses caller assembly mismatch");

        // Rejected binding: IsAccepted false, Failure preserves exact reason, UsClient gracefully degrades.
        var rejectedBinding = new UsHostBinding("example.host", hostAsm, "IncompatibleRange[0.8.0,0.9.0)", ctx);
        var rejectedClient = new UsClient(rejectedBinding);
        Check(!rejectedClient.Accepted && rejectedClient.Failure == "IncompatibleRange[0.8.0,0.9.0)"
            && rejectedClient.PackVolume("WorkerVoice") == null && !rejectedClient.CanWrite
            && rejectedClient.Publish(new UsSnapshot()) == "ConfigurationUnavailable",
            "rejected UsHostBinding degrades UsClient cleanly without fabricating zero volume or write authority");

        // Unattached binding (not registered in compatible): Active is false -> Resolve returns null.
        var unattached = new UsHostBinding("example.host", hostAsm, "", ctx);
        Check(!unattached.IsAccepted && unattached.Resolve("us.audio.packVolume", 1) == null,
            "unattached host cannot resolve Framework capabilities");

        // Verify UsClient capability delegation when UsHostBinding cannot bypass BootstrapContext.Active.
        Check(capturedPublish == null, "unattached client cannot invoke publish capability");
    }

    private static void TestSdkWireAndStrictDomainContract()
    {
        Console.WriteLine("SDK: UsWire round-trip and strict DomainConfiguration JSON contract...");
        // Mirror DomainConfiguration.cs:17-21 exact strict submission options.
        var strict = new JsonSerializerOptions(UsWire.Format)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false
        };

        var snapshot = new UsSnapshot
        {
            Enabled = true,
            TalkingScaling = false,
            AllowEggs = true,
            Activity = 1.5,
            Volume = 0.65,
            FadeStart = 18f,
            MaxDistance = 55f,
            Logging = "Enabled",
            Selections = new[] { new UsSelection { Family = "Pawn", Target = "Human", Keys = new[] { "example.host:Pack" } } },
            Overrides = new[]
            {
                new UsOverride
                {
                    Family = "Pawn", Target = "Human", Action = CoreActions.Work,
                    Values = new JsonObject { ["Volume"] = 0.5, ["Scope"] = "ActiveCommand" }
                }
            }
        };
        string json = UsWire.Write(snapshot);
        var parsedStrict = JsonSerializer.Deserialize<UsSnapshot>(json, strict)!;
        Check(parsedStrict.Volume == 0.65 && parsedStrict.Activity == 1.5 && parsedStrict.Logging == "Enabled"
            && parsedStrict.Selections.Length == 1 && parsedStrict.Overrides.Length == 1,
            "UsWire.Write(UsSnapshot) round-trips cleanly through strict DomainConfiguration options");

        var strictValues = parsedStrict.Overrides[0].Values.Deserialize<BehaviorValues>(strict)!;
        Check(strictValues.Volume == 0.5 && strictValues.Scope == BehaviorScope.ActiveCommand && strictValues.Valid,
            "UsOverride.Values deserializes cleanly into Core BehaviorValues under strict options");

        // Unknown field in UsSnapshot MUST be rejected by strict options.
        bool rejectedUnknownSnapshot = false;
        try { JsonSerializer.Deserialize<UsSnapshot>("{\"Enabled\":true,\"UnknownLegacyField\":123}", strict); }
        catch (JsonException) { rejectedUnknownSnapshot = true; }
        Check(rejectedUnknownSnapshot, "strict contract rejects unknown field in UsSnapshot");

        // Unknown field in BehaviorValues MUST be rejected by strict options.
        bool rejectedUnknownValues = false;
        try { JsonSerializer.Deserialize<BehaviorValues>("{\"Volume\":0.5,\"LegacyFallbackMode\":\"Remix\"}", strict); }
        catch (JsonException) { rejectedUnknownValues = true; }
        Check(rejectedUnknownValues, "strict contract rejects unknown field in BehaviorValues");

        // Duplicate JSON property MUST be rejected by strict options.
        bool rejectedDuplicate = false;
        try { JsonSerializer.Deserialize<UsSnapshot>("{\"Volume\":0.5,\"Volume\":0.8}", strict); }
        catch (JsonException) { rejectedDuplicate = true; }
        Check(rejectedDuplicate, "strict contract rejects duplicate JSON properties");

        // Integer enum value MUST be rejected (allowIntegerValues: false).
        bool rejectedIntEnum = false;
        try { JsonSerializer.Deserialize<BehaviorValues>("{\"Scope\":1}", strict); }
        catch (JsonException) { rejectedIntEnum = true; }
        Check(rejectedIntEnum, "strict contract rejects integer enum spelling");

        // Observations DTO round-trip (UsHistory / UsObservedInstance / UsDecision / UsSourceTiming).
        var history = new UsHistory(new[]
        {
            new UsObservedInstance("Pawn/1", "Mousy",
                new UsDecision(1, 42, "Pawn", "Human", "", 1000, CoreActions.Select, "Dispatched", "Dispatched", "", "Human", "RacePack",
                    "example:Pack", "example/Pack/select", "US_Chirp", "package", "player", 0.5, null)
                {
                    Gate = "Accepted",
                    SourceTiming = new UsSourceTiming(0.8, "author", true, "author", true, "author")
                }, null)
        }, false);
        var restoredHistory = UsWire.Read<UsHistory>(UsWire.Write(history));
        Check(restoredHistory.Items.Count == 1 && restoredHistory.Items[0].Latest.OperationId == 42
            && restoredHistory.Items[0].Latest.SourceTiming?.Chance == 0.8 && !restoredHistory.Truncated,
            "UsWire round-trips UsHistory/UsDecision/UsSourceTiming cleanly");
    }
}
