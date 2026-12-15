using System;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Observations;

/// <summary>
/// A network input: the packed <see cref="Vector"/>, a tensor key with its own fixed shape (a conv encoder's
/// image), or the <see cref="Action"/> fed to a critic. Its shape in a behavior comes from the
/// <see cref="ObservationSpec"/>. GDScript declares tensor keys with <c>RLObservationKey.tensor(name, shape)</c>.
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
