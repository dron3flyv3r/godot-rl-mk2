using System;
using GodotRL.Diagnostics;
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
    public static readonly DiagnosticCode VariableDimsUnsupported = new("observation.variable_dims_unsupported", Severity.Error,
        "A tensor observation key has a dimension of variable size, which is not supported yet.",
        "Give every dimension of the tensor key a fixed size.");
    public static readonly DiagnosticCode EmptyShape = new("observation.tensor_shape", Severity.Error,
        "A tensor observation key has no dimensions, or a dimension below 1.",
        "Give the tensor key at least one dimension, each at least 1.");

    ObservationKey(string name, Shape? shape, bool isImage = false) : base(name, null)
    {
        DeclaredShape = shape;
        IsImage = isImage;
    }

    /// <summary>The packed input every named value is written into.</summary>
    public static ObservationKey Vector { get; } = new("vector", null);
    /// <summary>The action as a network input (critics that read it).</summary>
    public static ObservationKey Action { get; } = new("action", null);

    /// <summary>A tensor input of its own (row-major, channels last). Every dimension is fixed and at least 1.</summary>
    public static ObservationKey Tensor(string name, params Dim[] dims) => new(name, FixedShape(name, dims));

    /// <summary>
    /// An image input <c>[height, width, channels]</c> of values from 0 to 1 in 256 steps, written as they are. Stored
    /// experience keeps it as bytes, and it is not normalized.
    /// </summary>
    public static ObservationKey Image(string name, int height, int width, int channels) =>
        new(name, FixedShape(name, [Dim.Fixed(height), Dim.Fixed(width), Dim.Fixed(channels)]), isImage: true);

    /// <summary>The key a declaration or a model header describes.</summary>
    public static ObservationKey TensorOrImage(string name, int[] shape, bool isImage) =>
        new(name, FixedShape(name, Array.ConvertAll(shape, d => Dim.Fixed(d))), isImage);

    static Shape FixedShape(string name, Dim[] dims)
    {
        if (dims.Length == 0) throw DiagnosticException.Of(EmptyShape, name, "A tensor key needs at least one dimension.");
        foreach (var dim in dims)
        {
            if (!dim.IsFixed)
                throw DiagnosticException.Of(VariableDimsUnsupported, name, $"Dimension '{dim}' is variable; tensor keys take fixed sizes.");
            if (dim.Size < 1) throw DiagnosticException.Of(EmptyShape, name, "Every dimension of a tensor key is at least 1.");
        }
        return new Shape(dims);
    }

    /// <summary>Null for <see cref="Vector"/> and <see cref="Action"/>, whose sizes come from the behavior.</summary>
    public Shape? DeclaredShape { get; }

    /// <summary>Made by <see cref="Image"/>: values from 0 to 1 in 256 steps.</summary>
    public bool IsImage { get; }

    internal override bool IsGameFacing => true;
}
