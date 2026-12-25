using System;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Data;

/// <summary>Element types a column may hold: their sizes and layout tags.</summary>
static class ColumnElement
{
    public static int SizeOf(Type element) => TagOf(element) switch
    {
        "f64" or "i64" => 8,
        "f32" or "i32" => 4,
        _ => 1,
    };

    public static string TagOf(Type element) =>
        element == typeof(float) ? "f32"
        : element == typeof(double) ? "f64"
        : element == typeof(int) ? "i32"
        : element == typeof(long) ? "i64"
        : element == typeof(byte) ? "u8"
        : element == typeof(bool) ? "b8"
        : element == typeof(StepOutcome) ? "outcome"
        : throw new ArgumentException($"A step column holds float, double, int, long, byte, bool or StepOutcome; not {element.Name}.");

    public static StepColumn? ColumnOf(string tag, string name, int width) => tag switch
    {
        "f32" => StepColumn<float>.Derived(name, width, null),
        "f64" => StepColumn<double>.Derived(name, width, null),
        "i32" => StepColumn<int>.Derived(name, width, null),
        "i64" => StepColumn<long>.Derived(name, width, null),
        "u8" => StepColumn<byte>.Derived(name, width, null),
        "b8" => StepColumn<bool>.Derived(name, width, null),
        "outcome" => StepColumn<StepOutcome>.Derived(name, width, null),
        _ => null,
    };
}
