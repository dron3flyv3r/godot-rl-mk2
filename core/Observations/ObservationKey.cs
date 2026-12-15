using System;
using GodotRL.Fields;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Observations;

/// <summary>
/// A network input: the packed <see cref="Vector"/>, a tensor key with its own fixed shape, or the
/// <see cref="Action"/> fed to a critic. Its shape in a behavior comes from the <see cref="ObservationSpec"/>.
/// </summary>
public sealed class ObservationKey : Key
{
    ObservationKey(string name, Shape? shape) : base(name, null) => DeclaredShape = shape;

    /// <summary>The packed input every named value is written into.</summary>
    public static ObservationKey Vector { get; } = new("vector", null);
    /// <summary>The action as a network input (critics that read it).</summary>
    public static ObservationKey Action { get; } = new("action", null);

    /// <summary>A tensor input of its own (row-major, channels last).</summary>
    public static ObservationKey Tensor(string name, params Dim[] dims) => new(name, new Shape(dims));

    /// <summary>Null for <see cref="Vector"/> and <see cref="Action"/>, whose sizes come from the behavior.</summary>
    public Shape? DeclaredShape { get; }
}

/// <summary>
/// A packed observation value declared once: name, value kind, range. Written with
/// <c>RLObservationWriter.Add</c>. Seam for the C# agent runtime; GDScript agents use <c>RLObservationKey</c>.
/// </summary>
public sealed class ObservationKey<T> : Key where T : unmanaged
{
    public ObservationKey(string name) : base(name, null) => throw new NotImplementedException();
    public ObservationKey(string name, float low, float high) : base(name, null) => throw new NotImplementedException();
    public ValueKind Kind => throw new NotImplementedException();
    public FieldSlot Slot => throw new NotImplementedException();
}
