using System;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL.Fields;

/// <summary>
/// <c>Vector2</c>: a Box of two values (x, y), −1..1 unless <c>[Range]</c> says otherwise. Lives in the Godot assembly
/// (the core has no Godot types); the catalog finds it because the assembly is marked <c>[GodotRLExtension]</c>.
/// </summary>
public sealed class Vector2Kind : ValueKind<Vector2>
{
    public override string Id => "vector2";
    public override string Label => "Vector2";

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        var (low, high) = BoxRange(declaration, diagnostics);
        return Space.Box(low, high, 2);
    }

    public override void Encode(in Vector2 value, FieldSlot slot, Span<float> flat)
    {
        flat[0] = value.X;
        flat[1] = value.Y;
    }

    public override Vector2 Decode(ReadOnlySpan<float> flat, FieldSlot slot) => new(flat[0], flat[1]);
}

/// <summary><c>Vector3</c>: a Box of three values (x, y, z), −1..1 unless <c>[Range]</c> says otherwise.</summary>
public sealed class Vector3Kind : ValueKind<Vector3>
{
    public override string Id => "vector3";
    public override string Label => "Vector3";

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        var (low, high) = BoxRange(declaration, diagnostics);
        return Space.Box(low, high, 3);
    }

    public override void Encode(in Vector3 value, FieldSlot slot, Span<float> flat)
    {
        flat[0] = value.X;
        flat[1] = value.Y;
        flat[2] = value.Z;
    }

    public override Vector3 Decode(ReadOnlySpan<float> flat, FieldSlot slot) => new(flat[0], flat[1], flat[2]);
}
