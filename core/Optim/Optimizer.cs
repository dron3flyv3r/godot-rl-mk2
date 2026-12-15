using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Optim;

/// <summary>
/// Base of optimizers. Per-parameter state lives in <see cref="Slot"/>s, saved by this base, so an outside
/// optimizer is saved exactly like Adam.
/// </summary>
public abstract class Optimizer : IStateful
{
    public static readonly DiagnosticCode ParamsChanged = new("nn.params_changed");
    public static readonly DiagnosticCode NotTrainable = new("optim.not_trainable");

    /// <summary>Rejects parameters without gradients; create the optimizer after moving the module.</summary>
    protected Optimizer(IReadOnlyList<Tensor> parameters, float learningRate) => throw new NotImplementedException();

    public IReadOnlyList<Tensor> Parameters => throw new NotImplementedException();
    public float LearningRate { get; set; }
    public long StepCount { get; protected set; }

    /// <summary>Zeroed state tensors, one per parameter, on each parameter's device.</summary>
    protected Tensor[] Slot(string name) => throw new NotImplementedException();

    /// <summary>Parameters without a gradient are skipped; the step count still increments.</summary>
    public abstract void Step();
    public void ZeroGrad() => throw new NotImplementedException();

    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();
    protected virtual void SaveExtra(StateWriter w) { }
    protected virtual void LoadExtra(StateReader r) { }
}
