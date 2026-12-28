using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace UniversalSqueaker;

// Shared declaration syntax; no configuration ownership or effective behavior.
internal static class BehaviorSourceXml
{
    // These are ignorable by the first compatible saved-source reader. Never
    // accept the optional-* spelling in an author declaration or a template.
    internal const string SavedChance = "optional-chance", SavedCheck = "optional-checkSharedCooldown",
        SavedWrite = "optional-writeSharedCooldown";
    internal static bool KnownOptional(string key) => key is SavedChance or SavedCheck or SavedWrite;

    public static BehaviorDomain ReadDomain(XmlElement node) => new(node.GetAttribute("family"), node.GetAttribute("namespace"), node.GetAttribute("target"), node.GetAttribute("child"));
    public static BehaviorSource ReadSource(XmlElement node, BehaviorDomain domain, string id, bool preset = false)
    {
        bool snapshot = node.Name == "snapshot";
        if (snapshot)
        {
            CheckAttributes(node, "semantics");
        }
        else
        {
            CheckAttributes(node, "family", "namespace", "target", "child", "semantics");
        }
        var source = new BehaviorSource
        {
            Id = id,
            Domain = domain,
            Semantics = node.HasAttribute("semantics") ? int.Parse(node.GetAttribute("semantics"), CultureInfo.InvariantCulture) : 1
        };
        foreach (XmlElement action in node.ChildNodes.OfType<XmlElement>())
        {
            if (action.HasAttribute("hardIntervalTicks"))
                throw new ArgumentException("UnsupportedBehaviorTiming:" + id + ":" + action.GetAttribute("key")
                    + ":hardIntervalTicks; explicitly update to simulationIntervalTicks or interactionIntervalSeconds; no automatic conversion");
            CheckAttributes(action, "key", "enabled", "scope", "simulationIntervalTicks", "interactionIntervalSeconds", "talkingEnabled", "ageEnabled", "moodEnabled", "volume", "pitch", "phase", "nutritionScope", "drugScope", "selectRequirePlayerControlled", "selectRequireAwake", "selectRequireNotDowned", "requires",
                snapshot ? SavedChance : "chance", snapshot ? SavedCheck : "checkSharedCooldown", snapshot ? SavedWrite : "writeSharedCooldown");
            if (action.Name != "action")
            {
                throw new ArgumentException("Invalid behavior action shape");
            }
            string key = action.GetAttribute("key");
            if (source.Contributions.Any(x => x.Action == key))
            {
                throw new ArgumentException("Duplicate behavior action");
            }
            var values = new BehaviorValues();
            foreach (XmlAttribute field in action.Attributes)
            {
                string text = field.Value;
                switch (field.Name)
                {
                    case "key":
                    case "requires":
                        break;
                    case "enabled":
                        values.Enabled = bool.Parse(text);
                        break;
                    case "scope":
                        values.Scope = (BehaviorScope)Enum.Parse(typeof(BehaviorScope), text);
                        break;
                    case "simulationIntervalTicks":
                        values.SimulationIntervalTicks = long.Parse(text, CultureInfo.InvariantCulture);
                        break;
                    case "interactionIntervalSeconds":
                        values.InteractionIntervalSeconds = double.Parse(text, CultureInfo.InvariantCulture);
                        break;
                    case "chance" or SavedChance:
                        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double chance)
                            || !(chance >= 0 && chance <= 1))
                            throw new ArgumentException("InvalidBehaviorChance:" + key + ":expected 0..1");
                        values.Chance = chance;
                        break;
                    case "checkSharedCooldown" or SavedCheck:
                    case "writeSharedCooldown" or SavedWrite:
                        if (!bool.TryParse(text, out bool enabled))
                            throw new ArgumentException("InvalidBehaviorFlag:" + key + ":" + field.Name);
                        if (field.Name is "checkSharedCooldown" or SavedCheck) values.CheckSharedCooldown = enabled;
                        else values.WriteSharedCooldown = enabled;
                        break;
                    case "talkingEnabled":
                        values.TalkingEnabled = bool.Parse(text);
                        break;
                    case "ageEnabled":
                        values.AgeEnabled = bool.Parse(text);
                        break;
                    case "moodEnabled":
                        values.MoodEnabled = bool.Parse(text);
                        break;
                    case "volume":
                        values.Volume = double.Parse(text, CultureInfo.InvariantCulture);
                        break;
                    case "pitch":
                        values.Pitch = double.Parse(text, CultureInfo.InvariantCulture);
                        break;
                    case "phase": values.Phase = (EatPhase)Enum.Parse(typeof(EatPhase), text); break;
                    case "nutritionScope": values.NutritionScope = (EatNutritionScope)Enum.Parse(typeof(EatNutritionScope), text); break;
                    case "drugScope": values.DrugScope = (EatDrugScope)Enum.Parse(typeof(EatDrugScope), text); break;
                    case "selectRequirePlayerControlled": values.SelectRequirePlayerControlled = bool.Parse(text); break;
                    case "selectRequireAwake": values.SelectRequireAwake = bool.Parse(text); break;
                    case "selectRequireNotDowned": values.SelectRequireNotDowned = bool.Parse(text); break;
                    default:
                        throw new ArgumentException("Unknown behavior parameter " + field.Name);
                }
            }
            if (preset && values.HasSourceTiming) throw new ArgumentException("AuthorTimingInPlayerTemplate:" + key);
            var seenSettings = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlElement setting in action.ChildNodes.OfType<XmlElement>())
            {
                if (setting.ChildNodes.OfType<XmlElement>().Any())
                {
                    throw new ArgumentException("Response setting must be a leaf");
                }
                string identity = setting.GetAttribute("key");
                if (!seenSettings.Add(setting.Name + ":" + identity))
                {
                    throw new ArgumentException("Duplicate response setting");
                }
                if (string.IsNullOrWhiteSpace(identity) || identity != identity.Trim())
                {
                    throw new ArgumentException("Invalid response setting identity");
                }
                if (setting.Name == "parameter")
                {
                    CheckAttributes(setting, "key", "value");
                    values.ResponseParameters.Add(identity, double.Parse(setting.GetAttribute("value"), CultureInfo.InvariantCulture));
                }
                else if (setting.Name == "response")
                {
                    CheckAttributes(setting, "key", "enabled");
                    if (!setting.HasAttribute("enabled"))
                    {
                        throw new ArgumentException("Empty response setting");
                    }
                    if (setting.HasAttribute("enabled"))
                    {
                        values.ResponseEnabled.Add(identity, bool.Parse(setting.GetAttribute("enabled")));
                    }
                }
                else if (setting.Name == "participation")
                {
                    CheckAttributes(setting, "key", "apply");
                    values.Participation.Add(identity, bool.Parse(setting.GetAttribute("apply")));
                }
                else
                {
                    throw new ArgumentException("Unknown response setting " + setting.Name);
                }
            }
            source.Contributions.Add(new BehaviorContribution { Action = key, Values = values,
                RequiredFacts = action.GetAttribute("requires").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) });
        }
        return source;
    }
    public static bool ReadParticipation(string text)
    {
        if (text == "Apply")
        {
            return true;
        }
        if (text == "Skip")
        {
            return false;
        }
        throw new ArgumentException("Expected Apply or Skip participation");
    }

    internal static void CheckAttributes(XmlElement node, params string[] allowed)
    {
        if (node.ChildNodes.Cast<XmlNode>().Any(x => x.NodeType == XmlNodeType.Text && !string.IsNullOrWhiteSpace(x.InnerText)))
        {
            throw new ArgumentException("Unexpected behavior text in " + node.Name);
        }
        foreach (XmlAttribute attribute in node.Attributes)
        {
            if (!allowed.Contains(attribute.Name))
            {
                throw new ArgumentException("Unknown behavior field " + attribute.Name);
            }
        }
    }
}
