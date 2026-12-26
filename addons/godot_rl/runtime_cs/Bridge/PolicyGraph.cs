using System;
using Godot;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Inference;
using GodotRL.Keys;

namespace GodotRL.Bridge;

/// <summary>
/// A model's network on the C# kernels for the GDScript policy of a .NET game (<c>csharp_graph.gd</c>, which loads it by
/// script path). It only computes: actions, masks, random numbers and each agent's memory stay in GDScript.
/// </summary>
public partial class PolicyGraph : RefCounted
{
    [GdMirror("res://addons/godot_rl/runtime/inference/csharp_graph.gd", Member = "RLBridge")]
    public static class Names
    {
        public const string Script = "res://addons/godot_rl/runtime_cs/Bridge/PolicyGraph.cs";
        public const string Load = nameof(PolicyGraph.Load), Run = nameof(PolicyGraph.Run), NextState = nameof(PolicyGraph.NextState),
            ResetState = nameof(PolicyGraph.ResetState), InputSize = nameof(PolicyGraph.InputSize),
            StateSize = nameof(PolicyGraph.StateSize), OutputSize = nameof(PolicyGraph.OutputSize);
    }

    KernelGraph _graph = null!;
    double[] _output = [];
    float[] _state = [];
    float[] _nextState = [];

    public int InputSize => _graph.InputSize;
    public int StateSize => _graph.StateSize;
    public int OutputSize => _graph.OutputSize(Std.Heads.Policy);

    /// <summary>
    /// What keeps the network from running; empty when it is ready. Any exception is an answer too: a build that trims or
    /// compiles ahead of time may lack what finds the kernels, and the game then plays in GDScript.
    /// </summary>
    public string Load(string graphJson, float[] weights)
    {
        try
        {
            var problems = new DiagnosticList();
            if (StoredGraph.Read(graphJson, weights, problems) is not { } graph) return string.Join(" ", problems.All);
            _graph = graph;
            return "";
        }
        catch (Exception e)
        {
            return $"{e.GetType().Name}: {e.Message}";
        }
    }

    /// <summary>The policy head's rows; the rows' next state is then in <see cref="NextState"/>.</summary>
    public double[] Run(float[] observations, int rows, double[] state)
    {
        int stateValues = rows * StateSize;
        Fit(ref _state, stateValues);
        Fit(ref _nextState, stateValues);
        for (int i = 0; i < stateValues; i++) _state[i] = (float)state[i];
        _graph.Run(observations, _state, _nextState, rows);
        return Widened(_graph.Output(Std.Heads.Policy), ref _output);
    }

    public double[] NextState() => Array.ConvertAll(_nextState, value => (double)value);

    public double[] ResetState(int rows)
    {
        var fresh = new float[rows * StateSize];
        _graph.ResetState(fresh, rows);
        return Array.ConvertAll(fresh, value => (double)value);
    }

    static void Fit(ref float[] values, int count)
    {
        if (values.Length != count) values = new float[count];
    }

    static double[] Widened(ReadOnlySpan<float> values, ref double[] into)
    {
        if (into.Length != values.Length) into = new double[values.Length];
        for (int i = 0; i < values.Length; i++) into[i] = values[i];
        return into;
    }
}
