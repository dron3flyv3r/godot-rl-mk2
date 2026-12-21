using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record LstmSettings(
    [property: Hyper(Min = 1, SoftMax = 512, Help = "Memory size: the output's values, and each half of the state.")] int Units) : LayerSettings;

/// <summary>
/// Long short-term memory over a flat input: gates <c>x·W_input + h·W_state + b</c> in the order i, f, g, o; the state
/// is <c>h</c> then <c>c</c> (2·units), the output <c>h</c>. Orthogonal weights (gain 1) and a forget-gate bias of 1, so a
/// fresh layer keeps what it holds.
/// </summary>
[Layer("lstm", Name = "LSTM", Category = LayerCategory.Memory, Export = LayerExport.Node)]
public sealed class LstmLayer : RecurrentLayerModule<LstmSettings>
{
    public static readonly ParamSpec InputWeight = ParamSpec.Weight("w_input", MemoryInit.Orthogonal);
    public static readonly ParamSpec StateWeight = ParamSpec.Recurrent("w_state", MemoryInit.Orthogonal);
    public static readonly ParamSpec Bias = ParamSpec.Bias("bias", OpenForgetGate);

    readonly Tensor _inputWeight, _stateWeight, _bias;

    public LstmLayer(LstmSettings settings, ShapeList inputs) : base(settings)
    {
        Inputs = MemoryInit.FlatInput(settings.Units, inputs);
        _inputWeight = Param(InputWeight, Inputs, 4 * settings.Units);
        _stateWeight = Param(StateWeight, settings.Units, 4 * settings.Units);
        _bias = Param(Bias, 4 * settings.Units);
    }

    /// <summary>Values per input row.</summary>
    public int Inputs { get; }
    public int Units => Settings.Units;
    public override int StateSize => 2 * Units;

    protected override Tensor ComputeStep(LayerInputs x, Tensor state, out Tensor next, in ForwardContext ctx)
    {
        var gates = x[0].MatMul(_inputWeight) + state.SliceLast(0, Units).MatMul(_stateWeight) + _bias;
        next = Tensor.LstmCell(gates, state.SliceLast(Units, Units));
        return next.SliceLast(0, Units);
    }

    static void OpenForgetGate(Tensor bias, Rng rng)
    {
        int units = bias.Size / 4;
        using var write = bias.OpenWrite();
        write.Values.Clear();
        write.Values.Slice(units, units).Fill(1f);
    }

    public static string Summary(LstmSettings settings) => $"{settings.Units} units";

    public static IInferenceKernel Kernel(LstmSettings settings, KernelContext context) => LstmKernel.Create(settings, context);
}
