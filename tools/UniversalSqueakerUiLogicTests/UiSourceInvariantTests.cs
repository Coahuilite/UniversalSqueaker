using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace UniversalSqueaker.UiLogicTests;

// The current windows and their layout share both Keyed tables. Schema2 belonged to the retired FL renderer.
internal static class UiSourceInvariantTests
{
    public static void RunAll() => VerifyLocalizationContract(RepoRoot());

    private static IEnumerable<string> EnumerateManifestAttributes(string path, string attribute)
    {
        if (!File.Exists(path))
        {
            throw new Exception("Layout missing: " + path);
        }

        var document = new XmlDocument();
        document.XmlResolver = null;
        document.Load(path);

        foreach (XmlNode node in document.SelectNodes("//*[@" + attribute + "]")!)
        {
            yield return ((XmlElement)node).GetAttribute(attribute);
        }
    }
    private static void VerifyLocalizationContract(string root)
    {
        Dictionary<string, string> english = ReadKeyedTable(Path.Combine(root, "Common", "Languages", "English", "Keyed"));
        Dictionary<string, string> chinese = ReadKeyedTable(Path.Combine(root, "Common", "Languages", "ChineseSimplified", "Keyed"));

        Assert(english.Count >= 100 && chinese.Count >= 100,
            "both Keyed tables must be populated (english=" + english.Count + ", chinese=" + chinese.Count + ")");

        var englishKeys = new HashSet<string>(english.Keys, StringComparer.Ordinal);
        var chineseKeys = new HashSet<string>(chinese.Keys, StringComparer.Ordinal);
        Assert(IsSameSet(englishKeys, chineseKeys),
            "the two Keyed tables must carry the identical key set; only-in-english={"
            + Join(englishKeys, chineseKeys) + "} only-in-chinese={" + Join(chineseKeys, englishKeys) + "}");

        foreach (KeyValuePair<string, string> entry in english)
        {
            Assert(entry.Value.Trim().Length > 0, "English Keyed entry has no text: " + entry.Key);
            string chineseText = chinese[entry.Key];
            Assert(chineseText.Trim().Length > 0, "Chinese Keyed entry has no text: " + entry.Key);

            // A translation that drops or renumbers a placeholder silently breaks the formatted line,
            // because the substituted argument lands in the wrong slot or disappears.
            Assert(SamePlaceholders(entry.Value, chineseText),
                "Keyed entry's {n} placeholders differ between languages: " + entry.Key
                + " english={" + entry.Value + "} chinese={" + chineseText + "}");
        }

        foreach (string key in CollectKeyedReferences(root))
        {
            Assert(englishKeys.Contains(key),
                "the UI references a Keyed entry that has no English text: " + key);
            Assert(chineseKeys.Contains(key),
                "the UI references a Keyed entry that has no Chinese text: " + key);
        }

        foreach (string manifest in ManifestPaths(root))
        {
            var document = new XmlDocument();
            document.Load(manifest);
            XmlNode? offenders = document.SelectSingleNode("//Widget[@Title or @Caption or @Text]");
            Assert(offenders == null,
                "shipped manifests must pass translatable text as *Key attributes, never as a literal;"
                + " offending element: " + (offenders?.Name ?? "") + " in " + manifest);
        }

    }

    private static Dictionary<string, string> ReadKeyedTable(string directory)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in new[] { "UniversalSqueaker.xml", "US_SettingsSurface.xml" })
        {
            string path = Path.Combine(directory, name);
            Assert(File.Exists(path), "Keyed table is missing: " + path);
            var document = new XmlDocument { XmlResolver = null };
            document.Load(path);
            foreach (XmlNode node in document.SelectNodes("/LanguageData/*")!)
                result.Add(node.Name, node.InnerText);
        }
        return result;
    }

    /// <summary>
    /// Every complete `US.*` string literal in the production source plus every `*Key` attribute value
    /// in the shipped manifests. Dots inside the key must be part of the character class or every
    /// key with three or more segments (US.Help.ScopeTree.ActionScope.Text) silently escapes the
    /// scan - and a reference that is never collected can never be asserted to exist. Literals
    /// ending in `.` are excluded on purpose: those are concatenation prefixes (for example
    /// `"US.Mood." + mood`) whose full key names cannot be read statically.
    /// </summary>
    private static HashSet<string> CollectKeyedReferences(string root)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        string sourceRoot = Path.Combine(root, "Source");

        foreach (string file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Split(Path.DirectorySeparatorChar).Any(segment => segment == "obj" || segment == "bin")) continue;
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                File.ReadAllText(file), "\"(US\\.[A-Za-z0-9_.]*)\""))
            {
                string key = match.Groups[1].Value;
                if (key is "US.StagedCandidate" or "US.SettingsHandle" or "US.ApiEpoch"
                    or "US.Trusted" or "US.TrustedRelease" or "US.TrustedCore" or "US.TrustedKernel"
                    or "US.TrustedCoreMvid" or "US.TrustedKernelMvid" or "US.TrustedAuthoringMvid"
                    or "US.TrustedUiMvid" or "US.TrustedUi") continue; // Metadata keys, never displayed.
                if (key.Length > 3 && !key.EndsWith(".", StringComparison.Ordinal)) keys.Add(key);
            }
        }

        foreach (string manifest in ManifestPaths(root))
        {
            // PlaceholderKey joined the list with step B: the checklist's search hint moved from a C#
            // literal into the input/text-field element, and a key the scanner does not collect is a
            // reference that can never be asserted to exist.
            foreach (string attribute in new[] { "TitleKey", "CaptionKey", "TextKey", "LabelKey", "HelpRef", "PlaceholderKey" })
            {
                foreach (string value in EnumerateManifestAttributes(manifest, attribute))
                {
                    if (value.StartsWith("US.", StringComparison.Ordinal)) keys.Add(value.Trim());
                }
            }
        }

        return keys;
    }

    private static IEnumerable<string> ManifestPaths(string root)
    {
        yield return Path.Combine(root, "Source", "UniversalSqueaker.UI.Icespar", "Layouts", "US_Settings.xml");
    }

    private static bool SamePlaceholders(string english, string chinese)
    {
        var left = new List<string>(System.Text.RegularExpressions.Regex.Matches(english, "\\{\\d+\\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value));
        var right = new List<string>(System.Text.RegularExpressions.Regex.Matches(chinese, "\\{\\d+\\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value));
        left.Sort(StringComparer.Ordinal);
        right.Sort(StringComparer.Ordinal);
        return left.SequenceEqual(right, StringComparer.Ordinal);
    }

    private static bool IsSameSet(HashSet<string> a, HashSet<string> b)
    {
        foreach (string item in a)
        {
            if (!b.Contains(item)) return false;
        }

        foreach (string item in b)
        {
            if (!a.Contains(item)) return false;
        }

        return true;
    }

    private static string Join(HashSet<string> source, HashSet<string> exclude)
    {
        var missing = new List<string>();
        foreach (string item in source)
        {
            if (!exclude.Contains(item)) missing.Add(item);
        }

        return string.Join(" ", missing);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static string RepoRoot()
    {
        string cwd = Environment.CurrentDirectory;
        if (File.Exists(Path.Combine(cwd, "Source", "UniversalSqueaker.Kernel", "UniversalSqueaker.Kernel.csproj"))) return cwd;
        DirectoryInfo? dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "scripts", "verify-local.ps1")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate repository root from " + AppDomain.CurrentDomain.BaseDirectory);
    }
}
