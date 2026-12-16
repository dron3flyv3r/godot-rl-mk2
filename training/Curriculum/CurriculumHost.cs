using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Curriculum;
using GodotRL.Fields;

namespace GodotRL.Academy;

/// <summary>
/// The parameter provider of a curriculum run: one draw per arena reset (agents beginning after the same reset share
/// it; an agent outside an arena draws per episode), handed to GDScript as field name → value in the field's own
/// terms (a float, an int or enum value, a bool, a vector's components).
/// </summary>
internal sealed class CurriculumHost
{
    readonly CurriculumDriver _driver;
    readonly FieldSchema _fields;
    readonly Dictionary<ulong, (long Index, ParamDraw Draw, float[] Values)> _byArena = new();

    public CurriculumHost(CurriculumDriver driver)
    {
        _driver = driver;
        _fields = driver.Fields;
    }

    public ParamDraw Provide(Node agent, ArenaReset reset, Godot.Collections.Dictionary values)
    {
        if (!_byArena.TryGetValue(reset.Arena, out var last) || last.Index != reset.Index)
        {
            var flat = last.Values ?? new float[_fields.Size];
            last = (reset.Index, _driver.Draw(flat), flat);
            _byArena[reset.Arena] = last;
        }
        foreach (var slot in _fields.Slots)
            values[slot.Name] = VariantOf(slot.Kind.ToData(last.Values.AsSpan(slot.Offset, slot.Size), slot));
        return last.Draw;
    }

    static Variant VariantOf(object data) => data switch
    {
        bool b => b,
        long l => l,
        int i => i,
        double d => d,
        float f => f,
        double[] list => list,
        float[] list => list,
        Vector2 v => v,
        Vector3 v => v,
        _ => data.ToString() ?? "",
    };
}
