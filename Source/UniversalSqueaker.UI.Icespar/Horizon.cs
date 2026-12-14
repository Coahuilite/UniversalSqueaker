using System.Numerics;
using ProjectCalcite.Core.Contracts;
using ProjectCalcite.RimWorld.Api;
using ProjectCalcite.RimWorld.Draw;
using UnityEngine;
using Verse;

namespace UniversalSqueaker.UI.Icespar;

// This is a window material, not another list item. The authored landscape occupies
// the bottom of the image; anchor that edge when a different aspect ratio crops it.
internal sealed class Horizon : IDisposable
{
    private const string Key = "horizon";
    private static readonly List<ImageVersion> Retired = new();
    private ImageVersion? image;
    private IDisposable? lease;
    private UiRect coverage;

    internal string? Mount(ICalciteClient client, UiRect bounds)
    {
        using var source = typeof(Horizon).Assembly.GetManifestResourceStream("Horizon.png");
        if (source == null) return null;
        byte[] bytes = new byte[source.Length];
        source.ReadExactly(bytes);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(bytes)) return null;
            texture.wrapMode = TextureWrapMode.Clamp;
            image = new ImageVersion(texture);
        }
        finally
        {
            // Once adopted, only ImageVersion can release this texture.
            if (image == null) texture.Dispose();
        }
        Align(client, bounds);
        return Key;
    }

    internal void Align(ICalciteClient client, UiRect bounds)
    {
        if (image == null || bounds.Width <= 0 || bounds.Height <= 0) return;
        float s = Prefs.UIScale;
        var pixels = new UiRect(bounds.X * s, bounds.Y * s, bounds.Width * s, bounds.Height * s);
        if (pixels == coverage) return;

        var texture = image.Texture;
        float scale = Math.Max(pixels.Width / texture.width, pixels.Height / texture.height);
        float width = texture.width * scale, height = texture.height * scale;
        float x = pixels.X + (pixels.Width - width) / 2, y = pixels.Bottom - height;
        var toUv = new Matrix3x2(1 / width, 0, 0, 1 / height, -x / width, -y / height);
        var source = client.Backdrops.FromImage(image, toUv, pixels);
        lease?.Dispose();
        lease = client.Backdrops.Register(Key, source);
        coverage = pixels;
    }

    public void Dispose()
    {
        try { lease?.Dispose(); }
        finally
        {
            lease = null;
            if (image != null)
            {
                image.Retire();
                Retired.Add(image);
                image = null;
            }
        }
    }

    // Main thread only. A scene change can end the owner before the final frame
    // releases its reference. Keep only the version across owners, never a handle.
    internal static bool Drain()
    {
        for (int i = Retired.Count - 1; i >= 0; i--)
            if (Retired[i].TryRelease()) Retired.RemoveAt(i);
        return Retired.Count == 0;
    }
}
