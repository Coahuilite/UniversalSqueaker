namespace UniversalSqueaker;

// Legacy board and help fixtures use the routing vocabulary from 68dbd5c.
public enum SqueakVoicePackMode
{
    Vanilla,
    Fallback,
    Remix,
    Disabled
}

public static class SqueakVoicePackModes
{
    public static readonly SqueakVoicePackMode[] All =
    {
        SqueakVoicePackMode.Vanilla,
        SqueakVoicePackMode.Fallback,
        SqueakVoicePackMode.Remix,
        SqueakVoicePackMode.Disabled,
    };

    public static bool IsKnown(SqueakVoicePackMode mode)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i] == mode) return true;
        }
        return false;
    }
}
