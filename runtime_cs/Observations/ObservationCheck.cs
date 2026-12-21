using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;

namespace GodotRL.Observations;

/// <summary>
/// What an agent writes must be what it declares, so the network the editor traces from the declaration is the one a
/// run builds. Checked when a session starts, before its network is built. The written row is in the order of the writes,
/// which only running the game knows, while a declaration is in the order of the sensors and the static keys; so the two
/// are compared as sets: the same values under the same key names (each key with as many values), and the same tensors
/// with the same shapes. When some written value has no name, only the vector's size is compared.
/// </summary>
internal static partial class ObservationCheck
{
    public static readonly DiagnosticCode Undeclared = new("observation.undeclared", Severity.Error,
        "An agent writes observations that differ from what it declares: a key written but not declared, declared but not written, of another size or shape, or a sensor that declares nothing.",
        "Declare every key the agent writes: a static RLObservationKey var on the agent or on the sensor, or a sensor's _declare() (Declare() in C#) built from its settings. Write every declared key at every decision.");

    /// <summary>
    /// Whether every agent writes what it declares. The first agent that does not is reported (one diagnostic per key,
    /// under its node path), with how many more do not.
    /// </summary>
    public static bool Passes(IReadOnlyList<IAgent> agents, DiagnosticList diagnostics)
    {
        string? first = null;
        int others = 0;
        foreach (var agent in agents)
        {
            var problems = Compare(agent.Declared, agent.Observation);
            if (problems.Count == 0) continue;
            if (first is not null)
            {
                others++;
                continue;
            }
            first = agent.Body.GetPath();
            foreach (var problem in problems) diagnostics.Error(Undeclared, first, $"Agent '{agent.Body.Name}' {problem}.");
        }
        if (others > 0)
            diagnostics.Error(Undeclared, first!, $"{others} more agent(s) of this behavior also write what they do not declare.");
        return first is null;
    }

    /// <summary>
    /// How <paramref name="written"/> differs from <paramref name="declared"/>, one sentence per key (after the agent's
    /// name: "writes 'to_goal' (2 values), which it does not declare"); empty when they agree.
    /// </summary>
    public static List<string> Compare(DeclaredObservation declared, ObservationSpec written)
    {
        var problems = Unknowns(declared);
        CompareVectors(declared.Spec, written, problems);
        CompareTensors(declared.Spec, written, problems);
        return problems;
    }

    /// <summary>What the declaration could not read: sensors without a declare method, scripts whose keys did not load.</summary>
    public static List<string> Unknowns(DeclaredObservation declared)
    {
        var problems = new List<string>();
        foreach (string sensor in declared.UndeclaredSensors)
            problems.Add($"has the sensor '{sensor}', which declares nothing (it has no _rl_sensor_declare)");
        foreach (string script in declared.UnreadScripts)
            problems.Add($"declares keys in '{script}', which could not be read");
        return problems;
    }

    static void CompareVectors(ObservationSpec declared, ObservationSpec written, List<string> problems)
    {
        if (written.Names.Count != written.VectorSize || declared.Names.Count != declared.VectorSize)
        {
            if (written.VectorSize != declared.VectorSize)
                problems.Add($"writes {written.VectorSize} vector values (not all named) but declares {declared.VectorSize}");
            return;
        }
        var declaredKeys = ValuesPerKey(declared.Names);
        var writtenKeys = ValuesPerKey(written.Names);
        foreach (var (key, count) in writtenKeys)
        {
            if (!declaredKeys.TryGetValue(key, out int declaredCount))
                problems.Add($"writes '{key}' ({Values(count)}), which it does not declare");
            else if (declaredCount != count)
                problems.Add($"writes '{key}' with {Values(count)} but declares it with {Values(declaredCount)}");
        }
        foreach (var (key, count) in declaredKeys)
            if (!writtenKeys.ContainsKey(key))
                problems.Add($"declares '{key}' ({Values(count)}), which it does not write");
    }

    static void CompareTensors(ObservationSpec declared, ObservationSpec written, List<string> problems)
    {
        var declaredTensors = Tensors(declared);
        var writtenTensors = Tensors(written);
        foreach (var (name, shape) in writtenTensors)
        {
            if (!declaredTensors.TryGetValue(name, out string? declaredShape))
                problems.Add($"writes the tensor '{name}' ({shape}), which it does not declare");
            else if (declaredShape != shape)
                problems.Add($"writes the tensor '{name}' as {shape} but declares it as {declaredShape}");
        }
        foreach (var (name, shape) in declaredTensors)
            if (!writtenTensors.ContainsKey(name))
                problems.Add($"declares the tensor '{name}' ({shape}), which it does not write");
    }

    /// <summary>Each key's name (a value name without its component, <c>to_goal/1</c> → <c>to_goal</c>) and its value count, in first-seen order.</summary>
    static Dictionary<string, int> ValuesPerKey(IReadOnlyList<string> names)
    {
        var counts = new Dictionary<string, int>();
        foreach (string name in names)
        {
            string key = Component().Replace(name, "");
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return counts;
    }

    static Dictionary<string, string> Tensors(ObservationSpec spec) =>
        spec.Inputs.Where(input => input != ObservationKey.Vector)
            .ToDictionary(input => input.Name, input => string.Join("×", spec.ShapeOf(input).ToArray()));

    static string Values(int count) => count == 1 ? "1 value" : $"{count} values";

    [GeneratedRegex(@"/\d+$")]
    private static partial Regex Component();
}
