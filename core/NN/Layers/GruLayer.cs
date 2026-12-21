using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record GruSettings(
    [property: Hyper(Min = 1, SoftMax = 512, Help = "Memory size: the output's values and the state's.")] int Units) : LayerSettings;

/// <summary>
/// A gated recurrent unit over a flat input (PyTorch's form): input gates <c>x·W_input + b_input</c> and state gates
/// <c>h·W_state + b_state</c>, each r, z, n; <c>h' = n + z·(h − n)</c> with <c>n = tanh(x_n + r·h_n)</c>. The state and
/// the output are <c>h</c>. Orthogonal weights (gain 1), zero biases.
/// </summary>
[Layer("gru", Name = "GRU", Category = LayerCategory.Memory, Export = LayerExport.Node)]
public sealed class GruLayer : RecurrentLayerModule<GruSettings>
{
    public static readonly ParamSpec InputWeight = ParamSpec.Weight("w_input", MemoryInit.Orthogonal);
    public static readonly ParamSpec StateWeight = ParamSpec.Recurrent("w_state", MemoryInit.Orthogonal);
    public static readonly ParamSpec InputBias = ParamSpec.Bias("bias_input");
    public static readonly ParamSpec StateBias = ParamSpec.Bias("bias_state");

    readonly Tensor _inputWeight, _stateWeight, _inputBias, _stateBias;
    readonly Tensor[] _gates = new Tensor[2];

    public GruLayer(GruSettings settings, ShapeList inputs) : base(settings)
    {
        Inputs = MemoryInit.FlatInput(settings.Units, inputs);
        _inputWeight = Param(InputWeight, Inputs, 3 * settings.Units);
        _stateWeight = Param(StateWeight, settings.Units, 3 * settings.Units);
        _inputBias = Param(InputBias, 3 * settings.Units);
        _stateBias = Param(StateBias, 3 * settings.Units);
    }

    /// <summary>Values per input row.</summary>
    public int Inputs { get; }
    public int Units => Settings.Units;
    public override int StateSize => Units;

    protected override Tensor ComputeStep(LayerInputs x, Tensor state, out Tensor next, in ForwardContext ctx)
    {
        _gates[0] = x[0].MatMul(_inputWeight) + _inputBias;
        _gates[1] = state.MatMul(_stateWeight) + _stateBias;
        next = Tensor.GruCell(Tensor.Concat(_gates), state);
        return next;
    }

    public static string Summary(GruSettings settings) => $"{settings.Units} units";

    public static IInferenceKernel Kernel(GruSettings settings, KernelContext context) => GruKernel.Create(settings, context);
}
