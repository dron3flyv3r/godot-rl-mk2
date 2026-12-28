using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GodotRL.Models;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>From which range each value of a row was scaled. A recording made before these were written knows none.</summary>
internal sealed class RecordedRanges
{
    const string OfVector = "ranges", OfTensor = "range";

    static readonly RecordedRanges Unknown = new([], areKnown: false);

    readonly IReadOnlyList<Part> _parts;

    RecordedRanges(IReadOnlyList<Part> parts, bool areKnown) => (_parts, AreKnown) = (parts, areKnown);

    public bool AreKnown { get; }

    /// <summary>Null for a value the network sees as the game gave it.</summary>
    public GameRange? this[int value] => _parts.FirstOrDefault(part => value >= part.Start && value < part.End)?.Range;

    /// <param name="data">The header's <c>observation</c>, which <paramref name="observations"/> was read from.</param>
    public static RecordedRanges Read(HeaderJson data, ObservationSpec observations) =>
        data.Has(OfVector) ? new RecordedRanges([.. VectorParts(data, observations), .. TensorParts(data, observations)], areKnown: true) : Unknown;

    static IEnumerable<Part> VectorParts(HeaderJson data, ObservationSpec observations)
    {
        string path = $"{data.Path}.{OfVector}";
        var ranges = data.Value(OfVector);
        if (ranges.ValueKind != JsonValueKind.Array || ranges.GetArrayLength() != observations.VectorSize)
            throw HeaderJson.Bad(path, $"Expected one for each of the {observations.VectorSize} values.");
        int start = observations.VectorSize > 0 ? observations.OffsetOf(ObservationKey.Vector) : 0;
        return ranges.EnumerateArray().Select((range, i) => new Part(start + i, start + i + 1, Of(range, $"{path}[{i}]"))).ToArray();
    }

    static IEnumerable<Part> TensorParts(HeaderJson data, ObservationSpec observations) =>
        from input in data.Objects("inputs", required: false)
        where input.Has(OfTensor)
        let key = observations.Inputs.First(key => key.Name == input.Text("name"))
        let start = observations.OffsetOf(key)
        select new Part(start, start + observations.ShapeOf(key).Size, Of(input.Value(OfTensor), $"{input.Path}.{OfTensor}"));

    /// <summary>One too narrow for its size, such as 1766900000 to 1766900010, has equal ends once written as floats: such a value has no known range.</summary>
    static GameRange? Of(JsonElement range, string path)
    {
        if (range.ValueKind == JsonValueKind.Null) return null;
        if (range.ValueKind != JsonValueKind.Array || range.GetArrayLength() != 2) throw HeaderJson.Bad(path, "Expected the lowest and the highest value.");
        var read = new GameRange(HeaderJson.NumberOf(range[0], path), HeaderJson.NumberOf(range[1], path));
        return read.Low < read.High && float.IsFinite(read.Low) && float.IsFinite(read.High) ? read : null;
    }

    /// <summary>The values of a row from <paramref name="Start"/> up to <paramref name="End"/>, which have one range.</summary>
    sealed record Part(int Start, int End, GameRange? Range);
}
