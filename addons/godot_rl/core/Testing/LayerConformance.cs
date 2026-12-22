using System;
using System.Collections.Generic;
using MethodInfo = System.Reflection.MethodInfo;
using GodotRL.NN;
using GodotRL.NN.Layers;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Testing;

/// <summary>
/// Conformance kit for layers: the shapes and parameter count <see cref="LayerType.Analyze"/> finds on the shape
/// device match the built module, and the module's gradients (inputs, parameters, and a memory layer's state through
/// its output and next state) match finite differences.
/// </summary>
public static class LayerConformance
{
    const int Rows = 2;
    const float Step = 1e-2f;

    /// <summary>
    /// Checks a layer's shapes, parameter count and gradients; throws <c>ConformanceFailure</c> when one is wrong.
    /// <para>Inputs are drawn from <paramref name="domain"/>: <see cref="InputDomain.Positive"/> for log or sqrt, <see cref="InputDomain.Grid"/> near kinks.</para>
    /// </summary>
    public static void Check(LayerType layer, LayerSettings settings, ShapeList inputs, Tolerance tolerance,
                             InputDomain domain = InputDomain.Smooth)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var report = layer.Analyze(settings, inputs);
        if (report.Diagnostics.HasErrors)
            throw new ConformanceFailure($"'{layer.Id}': Analyze reports {report.Diagnostics}.");
        var module = layer.Build(settings, inputs);
        if (module.ParameterCount() != report.ParameterCount)
            throw new ConformanceFailure($"'{layer.Id}': the module has {module.ParameterCount()} parameters, Analyze found {report.ParameterCount}.");
        var rng = new Rng(0x1A7E5);
        foreach (var (_, value) in module.NamedTensors()) Init.Uniform(value, rng, -1f, 1f);
        var leaves = new List<Tensor>();
        var batch = new Tensor[inputs.Count];
        for (int i = 0; i < batch.Length; i++)
        {
            var dims = new int[inputs[i].Rank + 1];
            dims[0] = Rows;
            for (int a = 0; a < inputs[i].Rank; a++) dims[a + 1] = inputs[i][a];
            batch[i] = Tensor.From(OpConformance.Draw(domain, ShapeUtil.Size(dims), rng), dims);
            batch[i].RequiresGrad = true;
            leaves.Add(batch[i]);
        }
        var state = report.StateSize > 0
            ? Tensor.From(OpConformance.Draw(InputDomain.Smooth, Rows * report.StateSize, rng), Rows, report.StateSize)
            : null;
        var run = new Run(module, batch, state);
        if (state is not null)
        {
            state.RequiresGrad = true;
            leaves.Add(state);
        }
        int inputLeaves = leaves.Count;
        leaves.AddRange(module.Parameters());

        var output = run.Output(out var checkedValues);
        if (report.Output is { } expected && !Matches(output.Shape, expected, inputs.Count == 0 ? 1 : Rows))
            throw new ConformanceFailure($"'{layer.Id}': the module gives {ShapeUtil.Format(output.Shape)}, Analyze found {expected} per row.");
        if (leaves.Count == 0) return;
        var weights = new float[checkedValues.Size];
        for (int k = 0; k < weights.Length; k++) weights[k] = rng.NextFloat() * 2f - 1f;
        (checkedValues * Tensor.From(checkedValues.Device, weights, checkedValues.Shape)).Sum().Backward();

        for (int l = 0; l < leaves.Count; l++)
        {
            var leaf = leaves[l];
            var analytic = leaf.Grad?.ToArray() ?? new float[leaf.Size];
            var values = leaf.ToArray();
            for (int j = 0; j < values.Length; j++)
            {
                float kept = values[j];
                double up = LossWith(run, weights, leaf, j, kept + Step);
                double down = LossWith(run, weights, leaf, j, kept - Step);
                Set(leaf, j, kept);
                float numeric = (float)((up - down) / (2.0 * Step));
                if (!tolerance.Close(analytic[j], numeric))
                    throw new ConformanceFailure(
                        $"'{layer.Id}' gradient of {LeafName(l, batch.Length, inputLeaves)}, " +
                        $"element {j}: backward gives {analytic[j]}, finite differences {numeric}.");
            }
        }
    }

    static string LeafName(int leaf, int inputs, int inputLeaves) =>
        leaf < inputs ? $"input {leaf}" : leaf < inputLeaves ? "the state" : $"parameter {leaf - inputLeaves}";

    /// <summary>
    /// One forward pass of the layer: a <see cref="TensorModule"/>'s output, or a memory layer's step from the given
    /// state, whose next state is checked with its output.
    /// </summary>
    sealed class Run(Module module, Tensor[] batch, Tensor? state)
    {
        readonly MethodInfo? _step = module is TensorModule ? null : module.GetType().GetMethod(nameof(RecurrentLayerModule<LayerSettings>.Step));

        public Tensor Output(out Tensor checkedValues)
        {
            var x = batch.Length == 1 ? new LayerInputs(batch[0]) : new LayerInputs(batch);
            if (_step is null)
            {
                checkedValues = ((TensorModule)module).Forward(x);
                return checkedValues;
            }
            object?[] args = [x, state, null, default(ForwardContext)];
            var output = (Tensor)_step.Invoke(module, args)!;
            var next = (Tensor)args[2]!;
            checkedValues = Tensor.Concat([output.Reshape(output.SizeOf(0), -1), next]);
            return output;
        }
    }

    static double LossWith(Run run, float[] weights, Tensor leaf, int index, float value)
    {
        Set(leaf, index, value);
        using var _ = Autograd.NoGrad();
        run.Output(out var checkedValues);
        var output = checkedValues.Read();
        double loss = 0;
        for (int k = 0; k < output.Length; k++) loss += (double)weights[k] * output[k];
        return loss;
    }

    static void Set(Tensor leaf, int index, float value)
    {
        using var w = leaf.OpenWrite();
        w.Values[index] = value;
    }

    static bool Matches(ReadOnlySpan<int> batched, Shape perRow, int rows)
    {
        if (batched.Length != perRow.Rank + 1 || batched[0] != rows) return false;
        for (int a = 0; a < perRow.Rank; a++)
            if (batched[a + 1] != perRow[a]) return false;
        return true;
    }
}
