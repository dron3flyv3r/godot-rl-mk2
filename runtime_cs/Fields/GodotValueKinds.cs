using System;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL.Fields;

/// <summary>
/// <c>Vector2</c>: a Box of two values (x, y). Lives in the Godot assembly (the core has no Godot types);
/// the catalog finds it because the assembly is marked <c>[GodotRLExtension]</c>.
/// </summary>
public sealed class Vector2Kind : ValueKind<Vector2>
{
    public override string Id => "vector2";
    public override string Label => "Vector2";
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in Vector2 value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override Vector2 Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}

/// <summary><c>Vector3</c>: a Box of three values (x, y, z).</summary>
public sealed class Vector3Kind : ValueKind<Vector3>
{
    public override string Id => "vector3";
    public override string Label => "Vector3";
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in Vector3 value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override Vector3 Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}
