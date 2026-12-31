using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace UniversalSqueaker.UiLogicTests;

/// <summary>
/// Verifies real shipped localization tables (EN/ZH Keyed parity, placeholder parity,
/// Source/**/*.cs US.* literal coverage, ActionPresentations display keys) and real
/// Icespar layout style/attribute integrity.
/// </summary>
internal static class UiSourceInvariantTests
{
    public static void RunAll()
    {
        string root = RepoRoot();
        VerifyLocalizationContract(root);
        VerifyIcesparLayoutContract(root);
    }

    private static void VerifyLocalizationContract(string root)
    {
        Dictionary<string, string> english = ReadKeyedTable(Path.Combine(root, "Common", "Languages", "English", "Keyed"));
        Dictionary<string, string> chinese = ReadKeyedTable(Path.Combine(root, "Common", "Languages", "ChineseSimplified", "Keyed"));
        foreach (var table in new[] { english, chinese })
        {
            Assert(table["US.Panel.EntryAssign"].StartsWith(table["US.SettingsCategory"], StringComparison.Ordinal),
                "Main menu assignment hint must identify the full product");
            Assert(table["US.UI.Entry"].StartsWith("US ", StringComparison.Ordinal), "Keep the compact options label");
        }

        Assert(english.Count >= 100 && chinese.Count >= 100,
            "both Keyed tables must be populated (english=" + english.Count + ", chinese=" + chinese.Count + ")");

        var englishKeys = new HashSet<string>(english.Keys, StringComparer.Ordinal);
        var chineseKeys = new HashSet<string>(chinese.Keys, StringComparer.Ordinal);
        Assert(englishKeys.SetEquals(chineseKeys),
            "the two Keyed tables must carry the identical key set; only-in-english={"
            + Join(englishKeys, chineseKeys) + "} only-in-chinese={" + Join(chineseKeys, englishKeys) + "}");

        foreach (KeyValuePair<string, string> entry in english)
        {
            Assert(entry.Value.Trim().Length > 0, "English Keyed entry has no text: " + entry.Key);
            string chineseText = chinese[entry.Key];
            Assert(chineseText.Trim().Length > 0, "Chinese Keyed entry has no text: " + entry.Key);
            Assert(SamePlaceholders(entry.Value, chineseText),
                "Keyed entry's {n} placeholders differ between languages: " + entry.Key
                + " english={" + entry.Value + "} chinese={" + chineseText + "}");
        }

        foreach (string action in CoreActions.All)
        {
            string displayKey = ActionPresentations.Get(action).DisplayKey;
            Assert(englishKeys.Contains(displayKey) && chineseKeys.Contains(displayKey),
                "ActionPresentations display key missing from Keyed tables: " + displayKey);
        }

        foreach (string key in CollectSourceKeyedReferences(root))
        {
            Assert(englishKeys.Contains(key), "Source references a Keyed entry missing in English: " + key);
            Assert(chineseKeys.Contains(key), "Source references a Keyed entry missing in Chinese: " + key);
        }
    }

    private static void VerifyIcesparLayoutContract(string root)
    {
        string layoutPath = Path.Combine(root, "Source", "UniversalSqueaker.UI.Icespar", "Layouts", "US_Settings.xml");
        string stylesPath = Path.Combine(root, "Source", "UniversalSqueaker.UI.Icespar", "Defs", "US_SettingsStyles.xml");
        Assert(File.Exists(layoutPath), "Icespar layout missing: " + layoutPath);
        Assert(File.Exists(stylesPath), "Icespar styles missing: " + stylesPath);

        var stylesDoc = new XmlDocument { XmlResolver = null };
        stylesDoc.Load(stylesPath);
        var declaredStyles = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNode node in stylesDoc.SelectNodes("/Defs/Icespar.RimWorld.Defs.UIStyleDef/defName")!)
        {
            string defName = node.InnerText.Trim();
            Assert(defName.Length > 0, "Icespar UIStyleDef has empty defName in " + stylesPath);
            Assert(declaredStyles.Add(defName), "Icespar styles catalog declares duplicate UIStyleDef defName: " + defName);
        }
        Assert(declaredStyles.Count >= 10, "Icespar styles catalog must declare style defs (got " + declaredStyles.Count + ")");

        var layoutDoc = new XmlDocument { XmlResolver = null };
        layoutDoc.Load(layoutPath);
        int styleRefs = 0;
        foreach (XmlNode node in layoutDoc.SelectNodes("//*[@style]")!)
        {
            string style = ((XmlElement)node).GetAttribute("style").Trim();
            Assert(declaredStyles.Contains(style), "Icespar layout references undeclared style: " + style);
            styleRefs++;
        }
        Assert(styleRefs >= 10, "Icespar layout must reference real styles (got " + styleRefs + ")");

        // Text elements in the Icespar layout bind through ViewModel properties ({Binding}) or symbols,
        // never leaking raw untranslated US.* Keyed keys into literal text attributes.
        foreach (XmlNode node in layoutDoc.SelectNodes("//*[@text]")!)
        {
            string text = ((XmlElement)node).GetAttribute("text").Trim();
            Assert(!text.StartsWith("US.", StringComparison.Ordinal),
                "Icespar layout leaked raw US.* key into literal text attribute: " + text);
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

    private static HashSet<string> CollectSourceKeyedReferences(string root)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        string sourceRoot = Path.Combine(root, "Source");

        foreach (string file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin")) continue;
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "\"(US\\.[A-Za-z0-9_.]*)\""))
            {
                string key = match.Groups[1].Value;
                if (key is "US.TrustedUi" or "US.TrustedUiMvid") continue; // AssemblyMetadata stamps, not Keyed text.
                if (key.Length > 3 && !key.EndsWith(".", StringComparison.Ordinal)) keys.Add(key);
            }
        }

        return keys;
    }

    private static bool SamePlaceholders(string english, string chinese)
    {
        var left = Regex.Matches(english, "\\{\\d+\\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToList();
        var right = Regex.Matches(chinese, "\\{\\d+\\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToList();
        return left.SequenceEqual(right, StringComparer.Ordinal);
    }

    private static string Join(HashSet<string> source, HashSet<string> exclude)
        => string.Join(" ", source.Where(item => !exclude.Contains(item)));

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static string RepoRoot()
    {
        string cwd = Environment.CurrentDirectory;
        if (File.Exists(Path.Combine(cwd, "Source", "UniversalSqueaker.Kernel", "UniversalSqueaker.Kernel.csproj"))) return cwd;
        DirectoryInfo? dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "scripts", "verify-local.ps1"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root from " + AppDomain.CurrentDomain.BaseDirectory);
    }
}
