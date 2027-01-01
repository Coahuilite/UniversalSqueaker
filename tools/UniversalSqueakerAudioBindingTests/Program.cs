using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using UniversalSqueaker;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;
using UniversalSqueaker.Responses;
using Verse;
using Verse.Sound;

internal static partial class Program
{
    private static int checks;
    private static void Check(bool value, string label)
    {
        checks++;
        if (!value)
        {
            Console.Error.WriteLine("FAIL " + label);
            throw new Exception(label);
        }
        Console.WriteLine("  PASS " + label);
    }

    private static XmlNode Add(XmlDocument document, string name, string attributes = "")
    {
        var temporary = new XmlDocument();
        temporary.LoadXml("<SoundDef " + attributes + "><defName>" + name + "</defName><value>before</value></SoundDef>");
        var node = document.ImportNode(temporary.DocumentElement!, true);
        document.DocumentElement!.AppendChild(node);
        return node;
    }

    private static void Main(string[] args)
    {
        try { Run(args); }
        catch (Exception error)
        {
            Console.Error.WriteLine("TYPE=" + error.GetType().FullName);
            Console.Error.WriteLine("MESSAGE=" + error.Message);
            Console.Error.WriteLine("STACK=" + error.StackTrace);
            Environment.ExitCode = 1;
        }
    }

    private static void Run(string[] args)
    {
        Console.WriteLine("Adapter args=[" + string.Join(",", args) + "]");
        if (args.Length > 1)
            throw new ArgumentException("Pass at most one adapter mode flag (prevents silent short-circuiting): " + string.Join(",", args));
        if (args.Contains("--da-select-missing-internal"))
        {
            DaSelectMissingTarget("MissingInternal");
            Console.WriteLine("DA Select missing-target fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--da-select-missing-feedback"))
        {
            DaSelectMissingTarget("MissingFeedback");
            Console.WriteLine("DA Select missing-target fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--da-select-missing-target"))
        {
            Console.Error.WriteLine("[DEPRECATED 0.8.x -> remove in 0.9.x] Prefer --da-select-missing-internal or --da-select-missing-feedback.");
            DaSelectMissingTarget(null);
            Console.WriteLine("DA Select missing-target fixture PASS: " + checks);
            return;
        }
        new Harmony("us.s2.controlled.adapter.fixture").PatchAll(Assembly.GetExecutingAssembly());
        if (args.Contains("--refactor-through"))
        {
            InitializationOrder(); CompleteBinding(); RefactorThrough();
            Console.WriteLine("r2 Select/Eat/Attack/declared C# production chain PASS: " + checks);
            return;
        }
        if (args.Contains("--canonical-audio"))
        {
            InitializationOrder(); CompleteBinding(); CallerConsumption(); S5InstanceOutputWithRealPatches();
            Console.WriteLine("r2 canonical audio/dynamic owned output PASS: " + checks);
            return;
        }
        if (args.Contains("--work-core") || args.Contains("--work-missing") || args.Contains("--work-care-lifetime"))
        {
            InitializationOrder(); CompleteBinding(); WorkCore(args.Contains("--work-missing"), args.Contains("--work-care-lifetime"));
            Console.WriteLine("Core Work production fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--equip-dev-entry"))
        {
            Console.Error.WriteLine("[DEPRECATED 0.8.x -> remove in 0.9.x] ResponseDebugActions Dev menu was retired; running --dc-native equip checks.");
            InitializationOrder(); CompleteBinding(); DcNative(false, false);
            Console.WriteLine("DC production native candidate fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--dc-select-settings"))
        {
            InitializationOrder(); CompleteBinding(); DcSelectSettings();
            Console.WriteLine("DC Select player settings production fixture PASS: " + checks);
            return;
        }
        if (args.Any(x => x == "--dc-native" || x == "--dc-unselected" || x == "--dc-missing"))
        {
            InitializationOrder();
            CompleteBinding();
            DcNative(args.Contains("--dc-unselected"), args.Contains("--dc-missing"));
            Console.WriteLine("DC production native candidate fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--db-eat-missing"))
        {
            DbEatMissing();
            Console.WriteLine("DB Eat missing-target fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--db-eat"))
        {
            InitializationOrder();
            CompleteBinding();
            DbEat();
            Console.WriteLine("DB Eat production owner fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--db-result-routing"))
        {
            InitializationOrder();
            CompleteBinding();
            DbResultRouting();
            Console.WriteLine("DB result consumer routing fixture PASS: " + checks);
            return;
        }
        if (args.Contains("--da-select"))
        {
            InitializationOrder();
            CompleteBinding();
            DaActualSelect();
        }
        else if (args.Contains("--partial-observation"))
        {
            Console.Error.WriteLine("[DEPRECATED 0.8.x -> remove in 0.9.x] Final-object binding runs in default Gate 18; raw XML observation fault injection was retired.");
            FinalObjectBindingIndependentOfOriginalXml();
        }
        else
        {
            if (args.Length != 0) throw new ArgumentException("Unknown adapter mode: " + string.Join(",", args));
            InitializationOrder();
            NativePools();
            DelayedPools();
            CompleteBinding();
            FinalObjectBindingIndependentOfOriginalXml();
            CallerConsumption();
            S3PawnFactAdapter();
            S3NewAuthorDoesNotNeedLegacyTable();
            S5InstanceOutputWithRealPatches();
            S4ActualRuntimeCallers();
        }
        Console.WriteLine("S2 controlled adapter fixture PASS: " + checks + " (not native game evidence)");
    }

    private static void InitializationOrder()
    {
        SubSoundDef? nativePool = null;
        bool consumed = false;
        UsAudioBindings.InitializeAfterNativeAudioResolution(() =>
        {
            Check(nativePool != null && UsNativeAudioPool.Read(nativePool) != null,
                "actual startup adapter consumes completed native pool after queued resolution");
            consumed = true;
        });
        LongEventHandler.ExecuteWhenFinished(() =>
        {
            nativePool = new SubSoundDef(new List<ResolvedGrain> { new ResolvedGrain_Clip() }, 1);
        });
        Check(!consumed, "startup observation does not publish resources synchronously or on a time delay");
        LongEventHandler.FixtureExecuteGrowingQueue();
        Check(consumed, "native growing callback queue reaches appended initialization");
    }

    private static void NativePools()
    {
        var clip = new ResolvedGrain_Clip();
        var silence = new ResolvedGrain_Silence();
        Check(UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { clip, silence }, 2))?.Count == 2,
            "complete native clip/silence pool accepted");
        Check(UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { clip }, 0), out string reason) == null
            && reason == "pool-not-completed", "half-populated pool without completion rejected");
        var log = SqueakProductionProtocol.Failure(SqueakProductionEvent.AudioBindingRejected,
            new SqueakLogData(sound: "Late", reason: "UnsafeNativePool", detail: "sub-0-" + reason), "dev", "test");
        Check(log.Contains("reason=UnsafeNativePool detail=sub-0-pool-not-completed"),
            "binding detail survives log redaction alongside the stable reason");
        Check(UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { clip }, 2)) == null,
            "completion count mismatch rejected");
        Check(UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { new ResolvedGrain() }, 1)) == null,
            "unknown native grain rejected");
        Check(UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { clip, new ResolvedGrain_Clip { clip = null } }, 2),
            out string bad) == null && bad == "grain-1-missing-clip",
            "a missing clip rejects the whole pool and identifies the offending grain");
        foreach (UnityEngine.AudioDataLoadState state in Enum.GetValues(typeof(UnityEngine.AudioDataLoadState)))
        {
            var loading = new ResolvedGrain_Clip { clip = new UnityEngine.AudioClip { loadState = state } };
            Check((UsNativeAudioPool.Read(new SubSoundDef(new List<ResolvedGrain> { loading }, 1)) != null)
                == (state == UnityEngine.AudioDataLoadState.Loaded), "clip data readiness " + state);
        }
    }

    private static void DelayedPools()
    {
        var provider = new ModContentPack { PackageId = "test.audio" };
        var table = DefDatabase<SoundDef>.AllDefsListForReading;
        SoundDef AddPool(string name, int completed)
        {
            var sound = new SoundDef { defName = name, modContentPack = provider };
            sound.subSounds.Add(new SubSoundDef(new List<ResolvedGrain> { new ResolvedGrain_Clip() }, completed));
            table.Add(sound);
            return sound;
        }
        var late = AddPool("Late", 0);
        var stable = AddPool("Ready", 1);
        var changed = AddPool("Changed", 0);
        var foreign = AddPool("Foreign", 0);
        var bad = AddPool("Bad", 1);
        bad.subSounds.Add(new SubSoundDef(new List<ResolvedGrain> { new ResolvedGrain_Clip { clip = null } }, 1));
        var browse = AddPool("Browse", 0);
        UsAudioBindings.Publish();
        Check(UsAudioBindings.KeyForName("Ready") == "Ready" && UsAudioBindings.KeyFor(browse) == null,
            "ready key binds, browsing does not request a binding");
        var definitions = new DefinitionCatalog(0, 0, true);
        var inputs = new NativePackInputs(definitions);
        var pack = new VoicePackDeclaration { Subject = "Fixture" };
        pack.Entries.Add(new VoiceEntry { Key = "young", Action = CoreActions.Work, Age = AgeBucket.Child, Sound = "Late" });
        var domain = new BehaviorDomain("Pawn", "", "Fixture");
        Check(inputs.RegisterPack("entry.author", "Pack", pack, domain, "entry.author:Pack")
            && !inputs.RegisterPack("entry.author", "Pack", pack, domain, "entry.author:Pack"),
            "silent pack admitted once, structural duplicate rejected");
        inputs.PublishDiagnostics();
        definitions.Publish();
        var context = new SelectionContext(AudioDomains.RaceOnly("Fixture"), CoreActions.Work, AgeBucket.Child, true);
        AudioCandidate? Select() => new AudioCatalog(inputs.Inputs.Entries).Select(context,
            SqueakKernelAdapter.GateFor(null, null, null), new NoRolls());
        Check(Select() == null && definitions.IssueRecords.Any(i => i.Reason == "PackAudioUnavailable"),
            "admission alone cannot authorize playback");
        foreach (var sound in new[] { late, changed, foreign, bad })
            Check(UsAudioBindings.KeyForName(sound.defName) == null, "rejected before recovery: " + sound.defName);
        Check(!UsAudioBindings.RetryPending(), "no publication while pools are unsafe");
        late.subSounds[0] = browse.subSounds[0] = foreign.subSounds[0] = stable.subSounds[0];
        foreign.modContentPack = new ModContentPack { PackageId = "test.other" };
        table.Remove(changed);
        var replacement = AddPool("Changed", 1);
        Check(UsAudioBindings.RetryPending() && ReferenceEquals(UsAudioBindings.Resolve("Late"), late),
            "original requested object recovers once its pool is complete");
        Check(inputs.RebuildAudioInputs(), "the affected product republishes its audio");
        Check(Select() is { AudioId: "Late", PackKey: "entry.author:Pack" }
            && inputs.Inputs.Packs.Length == 1 && definitions.IssueRecords.Single().Reason == "PackRejected",
            "recovered audio reaches selector, preserving admission and unrelated diagnostics");
        Check(!UsAudioBindings.RetryPending() && ReferenceEquals(UsAudioBindings.Resolve("Ready"), stable),
            "repeated recovery is a no-op for healthy bindings");
        var healthy = inputs.Inputs;
        Check(!inputs.RebuildAudioInputs() && ReferenceEquals(inputs.Inputs, healthy),
            "recovery in another product keeps this healthy product's snapshot");
        foreach (string name in new[] { "Foreign", "Changed", "Bad", "Browse" })
            Check(UsAudioBindings.Resolve(name) == null, "recovery cannot redirect or broaden eligibility: " + name);
        table.Remove(late);
        var reloaded = AddPool("Late", 0);
        UsAudioBindings.Rebind();
        Check(inputs.RebuildAudioInputs(reload: true), "language reload replaces the prior generation");
        Check(ReferenceEquals(UsAudioBindings.Resolve("Changed"), replacement)
            && UsAudioBindings.Resolve("Foreign") == null && UsAudioBindings.Resolve("Browse") == null,
            "reload may replace a previously rejected object only from the original provider");
        Check(UsAudioBindings.Resolve("Late") == null && Select() == null,
            "an incomplete reloaded pool cannot retain the prior playable candidate");
        reloaded.subSounds[0] = stable.subSounds[0];
        Check(UsAudioBindings.RetryPending() && ReferenceEquals(UsAudioBindings.Resolve("Late"), reloaded),
            "after reload only the replacement object can recover");
        inputs.RebuildAudioInputs();
        Check(Select()?.AudioId == "Late" && definitions.IssueRecords.Single().Reason == "PackRejected",
            "recovered candidate returns without stale diagnostics after reload");
        UsAudioBindings.Publish();
        Check(!UsAudioBindings.RetryPending() && UsAudioBindings.Resolve("Late") == null, "new publication discards old requests");
        table.RemoveAll(x => x.modContentPack == provider || x == foreign);
    }

    private static void CompleteBinding()
    {
        var document = new XmlDocument();
        document.LoadXml("<Defs />");
        var owner = new ModContentPack { PackageId = "Actual.Provider" };
        var foreign = new ModContentPack { PackageId = "other.provider" };
        var assets = new Dictionary<XmlNode, LoadableXmlAsset>();
        for (int i = 0; i < 15; i++)
        {
            assets.Add(Add(document, "Ratkin" + i), new LoadableXmlAsset { mod = owner });
        }
        var renamed = Add(document, "BeforeRename");
        var replaced = Add(document, "RootReplace");
        var deleted = Add(document, "Deleted");
        var unsafeNode = Add(document, "Unsafe", "Unsafe='true'");
        var wrongSource = Add(document, "Conflicting");
        var failedOriginal = Add(document, "FailedDuplicate");
        foreach (var node in new[] { renamed, replaced, deleted, unsafeNode, wrongSource, failedOriginal })
        {
            assets.Add(node, new LoadableXmlAsset { mod = owner });
        }
        assets.Add(Add(document, "Z_Audio"), new LoadableXmlAsset { mod = new ModContentPack { PackageId = "aaa.audio" } });
        assets.Add(Add(document, "A_Audio"), new LoadableXmlAsset { mod = new ModContentPack { PackageId = "zzz.audio" } });
        var duplicate = Add(document, "Ratkin0");
        assets[duplicate] = new LoadableXmlAsset { mod = foreign };
        var failedDuplicate = Add(document, "FailedDuplicate", "Fail='true'");
        assets[failedDuplicate] = new LoadableXmlAsset { mod = foreign };
        // The final native objects may differ from this original XML batch.
        var dormant = Add(document, "Ratkin2", "MayRequire='unloaded.biotech.fixture'");
        assets[dormant] = new LoadableXmlAsset { mod = foreign };
        var inherited = Add(document, "temporary", "ParentName='FixtureAbstract'");
        inherited.RemoveChild(inherited.SelectSingleNode("defName")!);
        assets[inherited] = new LoadableXmlAsset { mod = owner };
        var ambiguousFirst = Add(document, "AmbiguousReplace");
        var ambiguousSecond = Add(document, "AmbiguousReplace");
        assets[ambiguousFirst] = new LoadableXmlAsset { mod = owner };
        assets[ambiguousSecond] = new LoadableXmlAsset { mod = foreign };
        LoadedModManager.FixtureDocument = document;
        LoadedModManager.CombineIntoUnifiedXML(new List<LoadableXmlAsset>(), assets);

        document.SelectSingleNode("Defs/SoundDef[defName='Ratkin1']/value")!.InnerText = "after-field-patch";
        renamed.SelectSingleNode("defName")!.InnerText = "AfterRename";
        document.DocumentElement!.RemoveChild(replaced);
        document.DocumentElement.RemoveChild(deleted);
        Add(document, "RootReplace").SelectSingleNode("value")!.InnerText = "after-root-patch";
        Add(document, "PatchedNew");
        assets[wrongSource] = new LoadableXmlAsset { mod = foreign };
        // Simulate the node returned by native inheritance, without implementing an inheritance loader.
        var inheritedResolved = new XmlDocument();
        inheritedResolved.LoadXml("<SoundDef><defName>InheritedName</defName><value>inherited-final</value></SoundDef>");
        XmlInheritance.ResolvedNodes[inherited] = inheritedResolved.DocumentElement!;
        document.DocumentElement.RemoveChild(ambiguousFirst);
        document.DocumentElement.RemoveChild(ambiguousSecond);
        Add(document, "AmbiguousReplace");

        int loader = 0;
        SoundDef? replacement = null;
        foreach (XmlNode node in document.DocumentElement.ChildNodes)
        {
            if (ReferenceEquals(node, dormant))
            {
                continue;
            }
            assets.TryGetValue(node, out var asset);
            Def? result = loader++ % 2 == 0
                ? DirectXmlLoader.DefFromNode(node, asset)
                : DirectXmlToObjectNew.DefFromNodeNew(node, asset);
            if (result is SoundDef sound)
            {
                if (ReferenceEquals(node, duplicate)) replacement = sound;
                DefDatabase<SoundDef>.AllDefsListForReading.RemoveAll(item => item.defName == sound.defName);
                DefDatabase<SoundDef>.AllDefsListForReading.Add(sound);
            }
        }
        UsAudioBindings.Publish();
        static bool BindsFinal(string name) => UsAudioBindings.KeyForName(name) == name
            && UsAudioBindings.Resolve(name) is { } sound
            && ReferenceEquals(sound, DefDatabase<SoundDef>.GetNamedSilentFail(name));

        Check(BindsFinal("Ratkin0") && ReferenceEquals(UsAudioBindings.Resolve("Ratkin0"), replacement),
            "the native overwrite winner is the only bound Ratkin0");
        for (int i = 1; i < 15; i++)
        {
            string key = "Ratkin" + i;
            Check(UsAudioBindings.KeyForName("Ratkin" + i) == key, "unrelated Ratkin resource survives " + i);
            Check(ReferenceEquals(UsAudioBindings.Resolve(key), DefDatabase<SoundDef>.GetNamedSilentFail("Ratkin" + i)),
                "consumer receives same final object " + i);
        }
        Check(UsAudioBindings.Resolve("Ratkin1")!.FixtureValue == "after-field-patch", "field patch uses final content");
        Check(BindsFinal("Ratkin2"), "an inactive same-name declaration cannot displace the final object");
        Check(BindsFinal("InheritedName"), "native inheritance supplies the final name and object");
        Check(UsAudioBindings.Resolve("InheritedName")!.FixtureValue == "inherited-final",
            "native inherited final content is the consumed object");
        Check(BindsFinal("AmbiguousReplace"), "replacement binds the final object despite ambiguous original sources");
        Check(BindsFinal("AfterRename"), "same-node rename binds the final name");
        Check(UsAudioBindings.KeyForName("BeforeRename") == null && UsAudioBindings.Resolve("BeforeRename") == null,
            "old resource name not resurrected after rename");
        Check(BindsFinal("RootReplace") && UsAudioBindings.Resolve("RootReplace")!.FixtureValue == "after-root-patch",
            "unique whole-root replacement uses final object/content");
        Check(UsAudioBindings.KeyForName("Deleted") == null, "deleted root never revived");
        Check(BindsFinal("PatchedNew"), "patch-created playable final object is usable");
        Check(UsAudioBindings.KeyForName("Unsafe") == null, "unsafe native pool isolated");
        Check(BindsFinal("Conflicting"), "a changed XML asset cannot override the final native object");
        Check(BindsFinal("FailedDuplicate"), "a failed constructor cannot displace the successful native object");
        Check(UsAudioBindings.KeyForName("actual.provider/Ratkin1") == null && UsAudioBindings.Resolve("actual.provider/Ratkin1") == null,
            "the original provider prefix is not an alias for a bound defName");
        Check(UsAudioBindings.KeyForName("author.referrer/Ratkin1") == null && UsAudioBindings.Resolve("author.referrer/Ratkin1") == null,
            "entry author cannot claim resource ownership");
    }

    private static void FinalObjectBindingIndependentOfOriginalXml()
    {
        var document = new XmlDocument();
        document.LoadXml("<Defs />");
        var owner = new ModContentPack { PackageId = "actual.provider" };
        var known = Add(document, "HiddenConflict");
        var duplicate = Add(document, "HiddenConflict");
        var assets = new Dictionary<XmlNode, LoadableXmlAsset>
        {
            [known] = new LoadableXmlAsset { mod = owner },
            [duplicate] = new LoadableXmlAsset { mod = new ModContentPack { PackageId = "other.provider" } }
        };
        document.DocumentElement!.RemoveChild(duplicate);
        var sound = (SoundDef)DirectXmlLoader.DefFromNode(known, assets[known])!;
        DefDatabase<SoundDef>.AllDefsListForReading.Add(sound);
        int priorFailures = EventRecords("audio.observation.failed").Length;
        int priorRejections = EventRecords("audio.binding.rejected").Length;
        UsAudioBindings.Publish();
        Check(UsAudioBindings.KeyForName("HiddenConflict") == "HiddenConflict"
            && ReferenceEquals(UsAudioBindings.Resolve("HiddenConflict"), sound),
            "surviving final SoundDef binds directly by defName without raw XML observation");
        var failures = EventRecords("audio.observation.failed").Skip(priorFailures).ToArray();
        Check(failures.Length == 0, "binding final objects emits no original XML observation failure");
        var rejections = EventRecords("audio.binding.rejected").Skip(priorRejections).Where(line => line.Contains("HiddenConflict", StringComparison.Ordinal)).ToArray();
        Check(rejections.Length == 0, "removed duplicate causes no spurious binding rejection");
        foreach (string line in failures.Concat(rejections)) Console.WriteLine(line);
    }
    // Read the actual sink records using the adopted fmt=3 wire contract. Decode fields
    // independently of the production formatter; do not infer success from its event call.
    private static string? LogField(string line, string field)
    {
        int start = line.IndexOf("usdiag fmt=", StringComparison.Ordinal);
        if (start < 0) return null;
        string prefix = field + "=";
        string? token = line.Substring(start).Split(' ').SingleOrDefault(part => part.StartsWith(prefix, StringComparison.Ordinal));
        return token == null ? null : Uri.UnescapeDataString(token.Substring(prefix.Length));
    }

    private static string[] EventRecords(string eventId) =>
        Log.Lines.Where(line => LogField(line, "evt") == eventId).ToArray();

    private static bool IsDailyV3(string record) =>
        LogField(record, "fmt") == "3" && LogField(record, "vis") == "daily";

    private sealed class NoRolls : UniversalSqueaker.Kernel.IRollSource
    {
        public double Next01() => throw new Exception("Unexpected adapter selection reroll");
    }

}
