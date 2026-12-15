using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Policies;

namespace GodotRL.Models;

/// <summary>What export needs from the trained policy: model, observation transform fragments, settings, metadata.</summary>
public sealed class ExportContext
{
    public ExportContext(PolicyModel policy, ModelLevel level = ModelLevel.Final)
    {
        Policy = policy;
        Level = level;
    }

    public PolicyModel Policy { get; }
    public ModelLevel Level { get; }
    public Dictionary<string, string> Metadata { get; } = new();
}

/// <summary>Observation rows Verify runs: random within declared ranges, plus edge rows, from a fixed seed.</summary>
public sealed record VerifyCases(int Rows = 64, ulong Seed = 1, bool IncludeMasks = true);

/// <summary>Largest error per output (head params, deterministic actions) between the training graph and the file.</summary>
public sealed record VerifyReport(float MaxError, string WorstOutput, int WorstRow, DiagnosticList Diagnostics)
{
    public bool Passed => !Diagnostics.HasErrors;
}

/// <summary>
/// Export: lowers the policy to the graph and weights of a <c>.rlmodel</c>. <see cref="Verify"/> runs the file on
/// the C# inference runtime against the training forward pass; <see cref="WriteGoldens"/> writes the same cases
/// for the GDScript runtime's conformance test.
/// </summary>
public static class ModelExport
{
    public static readonly DiagnosticCode Mismatch = new("export.mismatch");
    public static readonly DiagnosticCode NotLowerable = new("export.not_lowerable");

    /// <summary>Relative tolerance: <c>|a - b| &lt;= Tolerance · (1 + |b|)</c>.</summary>
    public const float Tolerance = 1e-4f;

    public static ModelFile Export(ExportContext context, DiagnosticList diagnostics) => throw new NotImplementedException();
    public static VerifyReport Verify(ModelFile model, PolicyModel policy, VerifyCases cases) => throw new NotImplementedException();
    public static void WriteGoldens(ModelFile model, VerifyCases cases, string path) => throw new NotImplementedException();
}

/// <summary>
/// The golden file the GDScript runtime must pass: JSON with the model path, observation rows, masks,
/// expected parameter rows and expected deterministic actions (agent units), and the tolerance.
/// </summary>
public static class GoldenWriter
{
    public const int Version = 1;
    public static void Write(string path, ModelFile model, ReadOnlySpan<float> observations, ReadOnlySpan<byte> masks, int rows,
        ReadOnlySpan<float> parameters, ReadOnlySpan<float> actions, float tolerance) => throw new NotImplementedException();
}
