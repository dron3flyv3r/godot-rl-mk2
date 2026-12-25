using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Tensors;

namespace GodotRL.Observations;

/// <summary>
/// A behavior's network inputs: the packed vector (size and optional per-value names), then tensor keys in name order
/// (ordinal), whatever order they were given, written or declared in: the row an agent writes follows it, so the
/// network the editor traces from a declaration is the one a run trains. Equal specs have the same inputs, sizes and
/// names. Written into model headers and signatures.
/// </summary>
public sealed class ObservationSpec : IEquatable<ObservationSpec>
{
    readonly string[] _names;
    readonly ObservationKey[] _inputs;
    readonly int[] _offsets;

    public ObservationSpec(int vectorSize, IReadOnlyList<string>? names = null, IReadOnlyList<ObservationKey>? tensors = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vectorSize);
        _names = names?.ToArray() ?? [];
        if (_names.Length != 0 && _names.Length != vectorSize)
            throw new ArgumentException($"{_names.Length} names for {vectorSize} vector values.", nameof(names));
        var inputs = new List<ObservationKey>();
        if (vectorSize > 0) inputs.Add(ObservationKey.Vector);
        foreach (var tensor in (tensors ?? []).OrderBy(tensor => tensor.Name, StringComparer.Ordinal))
        {
            if (tensor.DeclaredShape is not { IsFixed: true })
                throw new ArgumentException($"The tensor input '{tensor.Name}' needs a fixed shape.", nameof(tensors));
            if (inputs.Any(i => i.Name == tensor.Name))
                throw new ArgumentException($"Two inputs are named '{tensor.Name}'.", nameof(tensors));
            inputs.Add(tensor);
        }
        VectorSize = vectorSize;
        _inputs = inputs.ToArray();
        _offsets = new int[_inputs.Length];
        int offset = 0;
        for (int i = 0; i < _inputs.Length; i++)
        {
            _offsets[i] = offset;
            offset += ShapeOf(_inputs[i]).Size;
        }
        TotalSize = offset;
        ImageRanges = RangesOfImages();
    }

    public static ObservationSpec Vector(int size, IReadOnlyList<string>? names = null) => new(size, names);

    public int VectorSize { get; }
    /// <summary>One name per vector value (<c>prefix/name</c>, <c>name/0</c> for components); empty when unnamed.</summary>
    public IReadOnlyList<string> Names => _names;
    /// <summary>The vector input first (when not empty), then tensor keys in name order.</summary>
    public IReadOnlyList<ObservationKey> Inputs => _inputs;

    public Shape ShapeOf(ObservationKey input) =>
        input == ObservationKey.Vector ? Shape.Of(VectorSize) : _inputs[IndexOf(input)].DeclaredShape!;

    /// <summary>Where an input starts in an agent's flat observation.</summary>
    public int OffsetOf(ObservationKey input) => _offsets[IndexOf(input)];

    /// <summary>Floats in one flat observation, all inputs together.</summary>
    public int TotalSize { get; }

    /// <summary>Where the images are in one flat observation, in order; images side by side are one range.</summary>
    public IReadOnlyList<ValueRange> ImageRanges { get; }

    ValueRange[] RangesOfImages()
    {
        var ranges = new List<ValueRange>();
        for (int i = 0; i < _inputs.Length; i++)
        {
            if (!_inputs[i].IsImage) continue;
            var range = new ValueRange(_offsets[i], ShapeOf(_inputs[i]).Size);
            if (ranges.Count > 0 && ranges[^1].End == range.Start) ranges[^1] = ranges[^1] with { Count = ranges[^1].Count + range.Count };
            else ranges.Add(range);
        }
        return ranges.ToArray();
    }

    int IndexOf(ObservationKey input)
    {
        for (int i = 0; i < _inputs.Length; i++)
            if (_inputs[i].Name == input?.Name) return i;
        throw new ArgumentException($"'{input?.Name}' is not an input of this spec.", nameof(input));
    }

    public bool Equals(ObservationSpec? other)
    {
        if (other is null || VectorSize != other.VectorSize || _inputs.Length != other._inputs.Length) return false;
        if (!_names.AsSpan().SequenceEqual(other._names)) return false;
        for (int i = 0; i < _inputs.Length; i++)
            if (_inputs[i].Name != other._inputs[i].Name || _inputs[i].IsImage != other._inputs[i].IsImage
                || !ShapeOf(_inputs[i]).Equals(other.ShapeOf(other._inputs[i]))) return false;
        return true;
    }

    public override bool Equals(object? obj) => obj is ObservationSpec s && Equals(s);
    public override int GetHashCode() => HashCode.Combine(VectorSize, TotalSize, _inputs.Length);

    /// <summary><c>{"size", "names", "inputs": [{"name", "shape", "image"}]}</c>; size counts every input, and
    /// <c>image</c> is written only when true.</summary>
    public void WriteJson(Utf8JsonWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.WriteStartObject();
        w.WriteNumber("size", TotalSize);
        w.WriteStartArray("names");
        foreach (var name in _names) w.WriteStringValue(name);
        w.WriteEndArray();
        w.WriteStartArray("inputs");
        foreach (var input in _inputs)
        {
            w.WriteStartObject();
            w.WriteString("name", input.Name);
            w.WriteStartArray("shape");
            foreach (int d in ShapeOf(input).ToArray()) w.WriteNumberValue(d);
            w.WriteEndArray();
            if (input.IsImage) w.WriteBoolean("image", true);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    /// <summary>A broken spec reads as an empty one with a <c>model.bad_header</c> diagnostic.</summary>
    public static ObservationSpec ReadJson(JsonElement json, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        try
        {
            var data = HeaderJson.Object(json, "observation");
            int size = data.Whole("size");
            var names = data.Strings("names", required: false);
            var inputs = data.Objects("inputs", required: false);
            int vectorSize = inputs.Count == 0 ? size : 0;
            var tensors = new List<ObservationKey>();
            foreach (var input in inputs)
            {
                string name = input.Text("name");
                var dims = input.Wholes("shape");
                if (name == ObservationKey.Vector.Name) vectorSize = dims.Aggregate(1, (a, b) => a * b);
                else tensors.Add(ObservationKey.TensorOrImage(name, dims.ToArray(), input.Flag("image", false)));
            }
            var spec = new ObservationSpec(vectorSize, names.Count == 0 ? null : names, tensors);
            return spec.TotalSize == size ? spec
                : throw HeaderJson.Bad("observation.size", $"The inputs hold {spec.TotalSize} values but the size is {size}.");
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
        }
        catch (ArgumentException e)
        {
            diagnostics.Error(ModelFile.BadHeader, "observation", e.Message);
        }
        return Vector(0);
    }
}
