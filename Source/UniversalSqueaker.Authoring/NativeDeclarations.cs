using System;
using System.Xml;
using UniversalSqueaker.Authoring;
using Verse;

namespace UniversalSqueaker
{
    // Verse discovers these exact names before the elected Framework is loaded.
    public sealed class UsVoicePackDef : Def
    {
        public VoicePackDeclaration declaration = new();
    }

    public sealed class UsActionDef : Def
    {
        public ActionDeclaration declaration = new();
    }

    public sealed class UsNotificationDef : Def
    {
        public string actionId = "";
        public long intervalTicks;
        public int priority;
    }

    public sealed class UsBehaviorSourceDef : Def
    {
        public BehaviorSourceDeclaration declaration = new();
    }

    public sealed class UsProviderDef : Def
    {
        public Type providerClass = null!;
    }
}

namespace UniversalSqueaker.Authoring
{
    // Copy only this field. A clone made in Verse's document would keep the entire
    // merged Def tree alive. The Framework checks grammar after verifying the owner.
    internal static class DeclarationXml
    {
        internal static XmlNode Capture(XmlNode node) => new XmlDocument { XmlResolver = null }.ImportNode(node, true);
    }

    public sealed class VoicePackDeclaration
    {
        internal XmlNode? Node { get; private set; }
        public void LoadDataFromXmlCustom(XmlNode node) => Node = DeclarationXml.Capture(node);
    }

    public sealed class ActionDeclaration
    {
        internal XmlNode? Node { get; private set; }
        public void LoadDataFromXmlCustom(XmlNode node) => Node = DeclarationXml.Capture(node);
    }

    public sealed class BehaviorSourceDeclaration
    {
        internal XmlNode? Node { get; private set; }
        public void LoadDataFromXmlCustom(XmlNode node) => Node = DeclarationXml.Capture(node);
    }
}
