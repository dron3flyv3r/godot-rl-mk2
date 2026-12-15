using System;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Tensors;

namespace GodotRL.Observations;

/// <summary>
/// A behavior's network inputs: the packed vector (size and optional per-value names), then tensor keys.
/// Equal specs have the same inputs, sizes and names. Written into model headers and signatures.
/// </summary>
public sealed class ObservationSpec : IEquatable<ObservationSpec>
{
    public ObservationSpec(int vectorSize, IReadOnlyList<string>? names = null, IReadOnlyList<ObservationKey>? tensors = null) =>
        throw new NotImplementedException();

    public static ObservationSpec Vector(int size, IReadOnlyList<string>? names = null) => new(size, names);

    public int VectorSize => throw new NotImplementedException();
    /// <summary>One name per vector value (<c>prefix/name</c>, <c>name/0</c> for components); empty when unnamed.</summary>
    public IReadOnlyList<string> Names => throw new NotImplementedException();
    /// <summary>The vector input first (when not empty), then tensor keys in write order.</summary>
    public IReadOnlyList<ObservationKey> Inputs => throw new NotImplementedException();
    public Shape ShapeOf(ObservationKey input) => throw new NotImplementedException();
    /// <summary>Where an input starts in an agent's flat observation.</summary>
    public int OffsetOf(ObservationKey input) => throw new NotImplementedException();
    /// <summary>Floats in one flat observation, all inputs together.</summary>
    public int TotalSize => throw new NotImplementedException();

    public bool Equals(ObservationSpec? other) => throw new NotImplementedException();
    public override bool Equals(object? obj) => obj is ObservationSpec s && Equals(s);
    public override int GetHashCode() => throw new NotImplementedException();

    public void WriteJson(Utf8JsonWriter w) => throw new NotImplementedException();
    public static ObservationSpec ReadJson(JsonElement json, DiagnosticList diagnostics) => throw new NotImplementedException();
}

/// <summary>Write-order pieces an agent recorded at its first decision. Seam for the C# agent runtime.</summary>
public sealed class ObservationLayout
{
    /// <summary>One written piece: full name, key (null for unnamed values), offset, size, tensor shape.</summary>
    public sealed record Piece(string Name, object? Key, int Offset, int Size, Shape? TensorShape);

    public ObservationLayout(IReadOnlyList<Piece> pieces) => Pieces = pieces;
    public IReadOnlyList<Piece> Pieces { get; }
    public ObservationSpec ToSpec(ObservationBinding binding) => throw new NotImplementedException();
}

/// <summary>The values of variable dimensions for one episode. Always empty until variable shapes are built.</summary>
public readonly record struct ObservationBinding
{
    public static ObservationBinding Fixed => default;
    public bool IsFixed => true;
}
