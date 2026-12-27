using System;
using System.Collections.Generic;
using Godot;

namespace GodotRL.Tools;

/// <summary>A result tree's plain data as Godot values.</summary>
static class PlainData
{
    /// <param name="firstHeld">Added to each index under <see cref="ResultTree.Keys.Held"/>, so no two trees of a page share one.</param>
    public static Godot.Collections.Dictionary ToGodot(IReadOnlyDictionary<string, object> node, int firstHeld)
    {
        var crossed = new Godot.Collections.Dictionary();
        foreach (var (key, value) in node)
            crossed[key] = key == ResultTree.Keys.Held ? firstHeld + (long)value : ToGodot(value, firstHeld);
        return crossed;
    }

    static Variant ToGodot(object value, int firstHeld) => value switch
    {
        string text => text,
        bool flag => flag,
        long whole => whole,
        double number => number,
        float[] row => row,
        byte[] pixels => pixels,
        IReadOnlyDictionary<string, object> node => ToGodot(node, firstHeld),
        IReadOnlyList<object> items => ToGodot(items, firstHeld),
        _ => throw new ArgumentException($"A result cannot cross to the editor with a {value.GetType().Name} in it."),
    };

    static Godot.Collections.Array ToGodot(IReadOnlyList<object> items, int firstHeld)
    {
        var crossed = new Godot.Collections.Array();
        foreach (object item in items) crossed.Add(ToGodot(item, firstHeld));
        return crossed;
    }
}
