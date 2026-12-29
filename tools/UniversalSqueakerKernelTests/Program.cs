using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UniversalSqueaker;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.KernelTests;

/// <summary>Replay the ordinary routing matrix and check deterministic results.
/// The complete historical mode matrix runs against its original selector at 68dbd5c.</summary>
public static class Program
{
    private const string CorpusFileName = "us-corpus-0.1.0.txt";
    private const string UpdateCorpusArgument = "--update-corpus";
    private const string EmitCorpusArgument = "--emit-corpus";
    private static readonly long[] Seeds = { 1, 2, 3 };
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);

    public static int RunOneShot() => global::Program.RunOneShot();

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--oneshot") return RunOneShot();
        string? emitCorpusPath = null;
        if (args.Length == 0)
        {
            // 默认：只比较，不写任何语料（包括不写仓库内的默认基线）。
        }
        else if (args.Length == 1 && string.Equals(args[0], UpdateCorpusArgument, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("The historical corpus is frozen. Use --emit-corpus <path> for an ordinary routing trace.");
            return 2;
        }
        else if (args.Length == 2 && string.Equals(args[0], EmitCorpusArgument, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(args[1]))
        {
            emitCorpusPath = args[1];
        }
        else
        {
            Console.Error.WriteLine("Usage: UniversalSqueakerKernelTests [--oneshot | --update-corpus | --emit-corpus <path>]");
            return 2;
        }
        try
        {
            return Run(emitCorpusPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("UNHANDLED: " + ex.GetType().FullName + " :: " + ex.Message);
            return 1;
        }
    }

    private static int Run(string? emitCorpusPath)
    {
        int failures = 0;
        Console.WriteLine("Unit tests...");
        UnitTests.RunAll(ref failures);

        string corpusDir = Path.Combine(FindRepositoryRoot(), "tools", "UniversalSqueakerKernelTests", "fixtures", "corpus");
        string corpusPath = Path.Combine(corpusDir, CorpusFileName);

        Console.WriteLine("Ordinary pack replay (frozen string-key inputs)...");
        string corpus;
        try
        {
            corpus = GenerateCorpus();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("  corpus generation exception: " + ex.GetType().FullName + " :: " + ex.Message);
            return 1;
        }
        byte[] generated = Utf8WithoutBom.GetBytes(corpus);

        if (emitCorpusPath != null)
        {
            string fullPath = Path.GetFullPath(emitCorpusPath);
            if (string.Equals(fullPath, corpusPath, StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("Refusing to overwrite the frozen historical corpus.");
                return 2;
            }
            string? parentDir = Path.GetDirectoryName(fullPath);
            if (parentDir != null) Directory.CreateDirectory(parentDir);
            File.WriteAllBytes(fullPath, generated);
            Console.WriteLine("  ok: candidate corpus emitted to explicit path: " + fullPath
                + " (" + CountLines(corpus) + " cases, " + generated.Length + " bytes)");
        }

        byte[] baseline = Utf8WithoutBom.GetBytes(OrdinaryExpectations(corpusPath));
        if (BytesEqual(generated, baseline))
            Console.WriteLine("  ok: ordinary assignments match, table-only inputs are silent (" + CountLines(corpus) + " cases)");
        else
        {
            Console.Error.WriteLine("  FAIL: ordinary routing delta detected (generated " + generated.Length + " bytes, expected " + baseline.Length + " bytes)");
            failures++;
        }

        Console.WriteLine("Replay determinism check...");
        byte[] replay = Utf8WithoutBom.GetBytes(GenerateCorpus());
        if (BytesEqual(generated, replay))
        {
            Console.WriteLine("  ok: deterministic replay zero delta");
        }
        else
        {
            Console.Error.WriteLine("  FAIL: deterministic replay delta detected");
            failures++;
        }

        Console.WriteLine(failures == 0 ? "UniversalSqueaker kernel characterization passed." : "UniversalSqueaker kernel characterization FAILED (" + failures + ").");
        return failures == 0 ? 0 : 1;
    }

    private static bool BytesEqual(byte[] left, byte[] right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++) if (left[i] != right[i]) return false;
        return true;
    }

    // The old Fallback route checked ordinary packs in the same order. Keep those
    // frozen rows verbatim except for table-only hits, which now require silence.
    private static string OrdinaryExpectations(string corpusPath)
    {
        StringBuilder expected = new();
        foreach (string line in File.ReadLines(corpusPath))
        {
            if (!line.Contains("|Fallback|", StringComparison.Ordinal)) continue;
            var fields = line.Split('|');
            if (fields[8] == "BuiltInFallback")
                expected.AppendJoin('|', fields[..7]).Append("|-|-|-");
            else
                expected.Append(line);
            expected.Append('\n');
        }
        return expected.ToString();
    }

    private static string GenerateCorpus()
    {
        StringBuilder sb = new();
        foreach (string scenario in Scenarios.ScenarioNames)
        {
            SqueakPoolRegistry registry = Scenarios.BuildRegistry(scenario);
            AppendScenarioCases(sb, scenario, registry, Scenarios.DomainsFor(scenario));
        }
        return sb.ToString();
    }

    private static void AppendScenarioCases(StringBuilder sb, string scenario, SqueakPoolRegistry registry, AudioDomain[] domains)
    {
        bool[] eggFlags = new[] { false, true };
        foreach (AudioDomain domain in domains)
        {
            foreach (string actionKey in Scenarios.FrozenRoutingKeys)
            {
                foreach (bool allowEggs in eggFlags)
                {
                    foreach (long seed in Seeds)
                    {
                        foreach (SimGate gate in new[] { SimGate.All, SimGate.Partial })
                        {
                            ChainResult result = registry.Select(
                                new SelectionContext(domain, ActionKeyMirror.FrozenId(actionKey), AgeBucket.Adult, false, allowEggs),
                                gate, new LcgRandom(seed));
                            sb.Append(scenario).Append("|Fallback|").Append(domain).Append('|')
                              .Append(actionKey).Append('|').Append(seed).Append('|').Append(gate == SimGate.All ? "all" : "partial").Append('|');
                            sb.Append(allowEggs ? "on" : "off").Append('|');
                            sb.Append(result.SoundKey ?? "-").Append('|').Append(TierName(result.Tier)).Append('|')
                              .Append(result.PoolStableKey ?? "-").Append('\n');
                        }
                    }
                }
            }
        }
    }

    private static string TierName(ChainTier? tier) => tier switch
    {
        ChainTier.XenotypePack => "XenotypePack",
        ChainTier.RacePack => "RacePack",
        _ => "-",
    };

    private static int CountLines(string text)
    {
        int count = 0;
        foreach (char c in text) if (c == '\n') count++;
        return count;
    }

    internal static string FindRepositoryRoot()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            DirectoryInfo? dir = new DirectoryInfo(start);
            while (dir != null)
            {
                // A relocated test may have an unrelated management AGENTS.md above it.
                if (File.Exists(Path.Combine(dir.FullName, "tools", "UniversalSqueakerKernelTests", "UniversalSqueakerKernelTests.csproj")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        throw new InvalidOperationException("Kernel test project root not found from cwd or " + AppContext.BaseDirectory);
    }
}
