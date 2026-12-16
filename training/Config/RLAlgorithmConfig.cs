using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// The Inspector face of an <see cref="AlgorithmConfig"/>. Each leaf (<c>RLPpoConfig</c>) is generated from the
/// config record's <c>[Hyper]</c> properties by Codegen and committed; a test fails when it is stale. A subclass of a
/// leaf overrides <c>CreateCore</c> to add what the Inspector cannot say (a policy from code).
/// </summary>
[GlobalClass]
public abstract partial class RLAlgorithmConfig : Resource
{
    /// <summary>The core config with the Inspector's values, checked; problems go to <paramref name="diagnostics"/>.</summary>
    public AlgorithmConfig ToCore(DiagnosticList diagnostics)
    {
        var core = CreateCore(diagnostics);
        core.Check(diagnostics);
        return core;
    }

    /// <summary>Generated per leaf: the record with every exported value.</summary>
    protected abstract AlgorithmConfig CreateCore(DiagnosticList diagnostics);

    /// <summary>A schedule export: the start value, shaped by the optional schedule resource (empty = constant).</summary>
    protected static Schedule ScheduleOf(double start, RLSchedule? shape) => shape?.ToCore(start) ?? Schedule.Constant(start);
}
