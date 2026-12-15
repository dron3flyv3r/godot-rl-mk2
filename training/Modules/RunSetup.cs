using System;
using Godot;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Seeding;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// Fills <paramref name="values"/> (field name → value) with one episode's parameters for <paramref name="agent"/>
/// and returns the rest of the draw. The Academy packs both under <c>RLContract.ParamDraw</c> keys for GDScript.
/// </summary>
public delegate ParamDraw ParamProvider(Node agent, Godot.Collections.Dictionary values);

/// <summary>
/// What <see cref="RLAcademyModule.ConfigureRun"/> gets: the run's seeds, role and diagnostics, and the session
/// components a module may supply. Each component has one answer: a second module setting it is
/// <c>training.exclusive_conflict</c>.
/// </summary>
public sealed class RunSetup
{
    internal RunSetup() { }

    /// <summary>The run's root sequence; a module spawns its own stream (<c>Seeds.Spawn("curriculum")</c>).</summary>
    public SeedSequence Seeds => throw new NotImplementedException();
    public ProcessRole Role => throw new NotImplementedException();
    /// <summary>True for the preflight setup; the real run's setup follows.</summary>
    public bool IsPreflight => throw new NotImplementedException();
    public DiagnosticList Diagnostics => throw new NotImplementedException();

    /// <summary>Goes into every session's <c>SessionOptions.Curriculum</c>.</summary>
    public CurriculumDriver? Curriculum { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    /// <summary>Goes into every session's <c>SessionOptions.Ranking</c>.</summary>
    public IProgressRanking? Ranking { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    /// <summary>
    /// The per-episode draw for agents of both languages. The Academy stores it in Engine meta
    /// (<c>godot_rl_param_provider</c>) as a Callable and removes it when the run ends (only if the slot still holds it).
    /// </summary>
    public void RegisterParamProvider(ParamProvider provider) => throw new NotImplementedException();
}
