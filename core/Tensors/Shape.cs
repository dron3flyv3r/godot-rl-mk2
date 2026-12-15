using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tensors;

/// <summary>One dimension: a fixed size, or a named variable size bound per episode (not built yet).</summary>
public readonly record struct Dim
{
    Dim(int size, string? variable)
    {
        FixedSize = size;
        Variable = variable;
    }

    /// <summary>The name of a variable dimension; null for a fixed one.</summary>
    public string? Variable { get; }
    public bool IsFixed => Variable is null;
    int FixedSize { get; }

    public int Size => IsFixed ? FixedSize : throw new InvalidOperationException($"Dimension '{Variable}' has no fixed size.");

    public static Dim Fixed(int size) =>
        size >= 0 ? new Dim(size, null) : throw new ArgumentOutOfRangeException(nameof(size));

    public static Dim Named(string variable) => new(0, variable ?? throw new ArgumentNullException(nameof(variable)));

    public static implicit operator Dim(int size) => Fixed(size);

    public override string ToString() => IsFixed ? FixedSize.ToString(System.Globalization.CultureInfo.InvariantCulture) : Variable!;
}

/// <summary>The shape of one value (no batch axis), in dimensions.</summary>
public sealed class Shape : IEquatable<Shape>
{
    readonly Dim[] _dims;

    public Shape(params ReadOnlySpan<Dim> dims) => _dims = dims.ToArray();

    public static Shape Of(params ReadOnlySpan<int> sizes)
    {
        var dims = new Dim[sizes.Length];
        for (int i = 0; i < sizes.Length; i++) dims[i] = sizes[i];
        return new Shape(dims);
    }

    public int Rank => _dims.Length;
    public ReadOnlySpan<Dim> Dims => _dims;
    public bool IsFixed => _dims.All(d => d.IsFixed);

    /// <summary>The fixed size of an axis; negative axes count from the end.</summary>
    public int this[int axis] => _dims[axis < 0 ? axis + _dims.Length : axis].Size;

    /// <summary>Product of all fixed sizes.</summary>
    public int Size
    {
        get
        {
            int n = 1;
            foreach (var d in _dims) n *= d.Size;
            return n;
        }
    }

    public int[] ToArray() => _dims.Select(d => d.Size).ToArray();

    public bool Equals(Shape? other) => other is not null && _dims.AsSpan().SequenceEqual(other._dims);
    public override bool Equals(object? obj) => obj is Shape s && Equals(s);

    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var d in _dims) h.Add(d);
        return h.ToHashCode();
    }

    public override string ToString() => "[" + string.Join(", ", _dims) + "]";
}

/// <summary>The per-sample shapes of a layer's inputs.</summary>
public sealed class ShapeList : IReadOnlyList<Shape>
{
    readonly Shape[] _shapes;

    public ShapeList(params ReadOnlySpan<Shape> shapes) => _shapes = shapes.ToArray();

    /// <summary>One rank-1 shape per size.</summary>
    public static ShapeList Of(params ReadOnlySpan<int> flatSizes)
    {
        var shapes = new Shape[flatSizes.Length];
        for (int i = 0; i < flatSizes.Length; i++) shapes[i] = Shape.Of(flatSizes[i]);
        return new ShapeList(shapes);
    }

    public Shape this[int index] => _shapes[index];
    public int Count => _shapes.Length;
    public IEnumerator<Shape> GetEnumerator() => ((IEnumerable<Shape>)_shapes).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public override string ToString() => string.Join(", ", _shapes.Select(s => s.ToString()));
}
