using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>The scalars of one Adam step, computed once per step by the optimizer.</summary>
public readonly record struct AdamStepArgs(float LearningRate, float Beta1, float Beta2, float Epsilon,
                                           float BiasCorrection1, float BiasCorrection2, float WeightDecay, bool Decoupled);

/// <summary>A device with a fused Adam update. Without it, Adam runs the same arithmetic in tensor ops.</summary>
public interface IFusedAdam
{
    void AdamStep(Tensor parameter, Tensor grad, Tensor m, Tensor v, in AdamStepArgs args);
}

/// <summary>A device with a fused SGD update (no built-in optimizer uses it yet).</summary>
public interface IFusedSgd
{
    void SgdStep(Tensor parameter, Tensor grad, Tensor? velocity, float learningRate, float momentum, float weightDecay);
}

/// <summary>A device with a fused LSTM cell (<see cref="Ops.LstmCell"/>); without it the cell runs as tensor ops.</summary>
public interface IFusedLstm
{
    Tensor LstmCell(Tensor gates, Tensor c);
    (Tensor Gates, Tensor C) LstmCellBackward(Tensor gates, Tensor c, Tensor next, Tensor grad);
}

/// <summary>A device with a fused GRU cell (<see cref="Ops.GruCell"/>); without it the cell runs as tensor ops.</summary>
public interface IFusedGru
{
    Tensor GruCell(Tensor gates, Tensor hidden);
    (Tensor Gates, Tensor Hidden) GruCellBackward(Tensor gates, Tensor hidden, Tensor next, Tensor grad);
}
