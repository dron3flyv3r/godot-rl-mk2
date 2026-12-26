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
            ResetState = nameof(PolicyGraph.ResetState), Failure = nameof(PolicyGraph.Failure), InputSize = nameof(PolicyGraph.InputSize),
            StateSize = nameof(PolicyGraph.StateSize), OutputSize = nameof(PolicyGraph.OutputSize);
    }

    KernelGraph _graph = null!;
    double[] _output = [];
    float[] _freshState = [];
    float[] _state = [];
    float[] _nextState = [];
    double[] _nextStateOut = [];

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
            _freshState = new float[graph.StateSize];
            graph.ResetState(_freshState, 1);
            _graph = graph;
            return "";
        }
        catch (Exception e)
        {
            return Described(e);
        }
    }

    /// <summary>Why the last <see cref="Run"/> gave no rows.</summary>
    public string Failure { get; private set; } = "";

    /// <summary>
    /// The policy head's rows; the rows' next state is then in <see cref="NextState"/>. Empty when a kernel threw (one of the
    /// game's own may, on values it does not expect): <see cref="Failure"/> says why, and there is no next state.
    /// </summary>
    public double[] Run(float[] observations, int rows, double[] state)
    {
        try
        {
            int stateValues = rows * StateSize;
            Fit(ref _state, stateValues);
            Fit(ref _nextState, stateValues);
            for (int i = 0; i < stateValues; i++) _state[i] = (float)state[i];
            _graph.Run(observations, _state, _nextState, rows);
            return Widened(_graph.Output(Std.Heads.Policy), ref _output);
        }
        catch (Exception e)
        {
            Failure = Described(e);
            return [];
        }
    }

    public double[] NextState() => Widened(_nextState, ref _nextStateOut);

    public double[] ResetState(int rows)
    {
        var fresh = new double[rows * StateSize];
        for (int i = 0; i < fresh.Length; i++) fresh[i] = _freshState[i % StateSize];
        return fresh;
    }

    static string Described(Exception e) => $"{e.GetType().Name}: {e.Message}";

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
