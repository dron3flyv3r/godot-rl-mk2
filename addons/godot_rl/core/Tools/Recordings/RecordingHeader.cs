using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>The start of a <c>.rlrec</c> file: <c>"GDRLREC1"</c>, u32 header length, JSON.</summary>
internal sealed record RecordingHeader(ObservationSpec Observations, ActionSpec Actions, RecordedRanges Ranges, RecordingSource? Source, string Scene, DateTime? Created, int Length)
{
    /// <summary>Far more than any behavior's header, and little enough that a damaged length costs nothing.</summary>
    const int MostBytes = 16 << 20;

    const int PrefixBytes = 12;

    public static ReadOnlySpan<byte> Magic => "GDRLREC1"u8;

    /// <summary>Null, with the reason in <paramref name="diagnostics"/>, when the stream does not start with one.</summary>
    public static RecordingHeader? Read(Stream stream, string path, DiagnosticList diagnostics)
    {
        Span<byte> prefix = stackalloc byte[PrefixBytes];
        int got = stream.ReadAtLeast(prefix, PrefixBytes, throwOnEndOfStream: false);
        if (got < Magic.Length || !prefix[..Magic.Length].SequenceEqual(Magic)) return Fail(RecordingCodes.NotARecording, "It does not start as a recording does.");
        uint length = got < PrefixBytes ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(prefix[Magic.Length..]);
        if (length == 0 || length > stream.Length - PrefixBytes) return Fail(RecordingCodes.BadHeader, "The file ends inside its header.");
        if (length > MostBytes) return Fail(RecordingCodes.BadHeader, $"Its header says it is {length} bytes long.");
        var json = new byte[length];
        stream.ReadExactly(json);

        var found = new DiagnosticList();
        try
        {
            using var document = JsonDocument.Parse(json);
            var header = Parse(HeaderJson.Object(document.RootElement, ""), PrefixBytes + (int)length, found);
            if (!found.HasErrors) return header;
        }
        catch (DiagnosticException e) { found.AddRange(e.Diagnostics); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or OverflowException or FormatException)
        {
            found.Error(RecordingCodes.BadHeader, "", e.Message);
        }
        // A head of an extension that is gone has its own fix; all else is a header no recorder writes.
        foreach (var problem in found.All)
            diagnostics.Add(problem with { Path = path, Code = problem.Code == ActionSpec.NoHead ? problem.Code : RecordingCodes.BadHeader, Message = At(problem) });
        return null;

        RecordingHeader? Fail(DiagnosticCode code, string message)
        {
            diagnostics.Error(code, path, message);
            return null;
        }
    }

    static string At(Diagnostic problem) => problem.Path.Length == 0 ? problem.Message : $"{problem.Path}: {problem.Message}";

    static RecordingHeader Parse(HeaderJson data, int length, DiagnosticList problems)
    {
        if (!data.Flag("scaled", true)) throw HeaderJson.Bad("scaled", "The observations are not as the network saw them.");
        var observations = ObservationSpec.ReadJson(data.Child("observation").Element, problems);
        var actions = ActionSpec.ReadJson(data.Value("actions"), problems).ResolveHeads(HeadCaps.None, problems);
        if (!problems.HasErrors) RequireSizes(observations, actions);
        var source = data.Has("model") ? SourceOf(data.Child("model")) : null;
        var ranges = problems.HasErrors ? null : RecordedRanges.Read(data.Child("observation"), observations);
        return new RecordingHeader(observations, actions, ranges!, source, data.Text("scene", "")!, TimeOf(data.Text("created", "")!), length);
    }

    static RecordingSource SourceOf(HeaderJson model) => new(model.Text("file"), model.Text("signature"), model.Text("weights"))
    {
        Run = model.Text("run", "")!,
        ScalesInputs = model.Has("scales_inputs") ? model.Flag("scales_inputs", false) : null,
    };

    /// <summary>Sizes are multiplied as whole numbers elsewhere, so a header with sizes no recording has stops here.</summary>
    static void RequireSizes(ObservationSpec observations, ActionSpec actions)
    {
        long values = observations.Inputs.Sum(input => observations.ShapeOf(input).ToArray().Aggregate(1L, (size, d) => checked(size * d)));
        if (values != observations.TotalSize || values == 0) throw HeaderJson.Bad("observation", $"An observation of {values} values.");
        if (actions.Branches.Count == 0) throw HeaderJson.Bad("actions", "There is no action.");
        if (actions.Branches.Sum(branch => (long)branch.Size) > int.MaxValue / 8) throw HeaderJson.Bad("actions", "The actions have more values than a recording can hold.");
    }

    static DateTime? TimeOf(string text) =>
        DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time) ? time : null;
}
