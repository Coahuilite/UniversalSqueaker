using System;
using System.Collections.Generic;

namespace Verse;

/// <summary>Characterization stub: captures SqueakLog's only Verse touchpoint, preserving emission order.</summary>
public static class Log
{
    public readonly struct Entry
    {
        public readonly string Level;
        public readonly string Text;
        public Entry(string level, string text) { Level = level; Text = text; }
    }

    public static readonly List<Entry> Captured = new();
    public static bool ThrowOnEmit;

    private static void Record(string level, string text)
    {
        if (ThrowOnEmit) throw new InvalidOperationException("injected sink failure");
        Captured.Add(new Entry(level, text));
    }

    public static void Message(string text) => Record("info", text);
    public static void Warning(string text) => Record("warning", text);
    public static void Error(string text) => Record("error", text);

    public static void Reset()
    {
        Captured.Clear();
        ThrowOnEmit = false;
    }
}
