using System;
using System.Collections.Generic;
using System.Globalization;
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
    public static readonly DiagnosticCode ParamsChanged = new("nn.params_changed", Severity.Error,
        "A module's parameters changed after its optimizer was made.",
        "Make the optimizer after the module's parts are final (in code that extends GodotRL).");
    public static readonly DiagnosticCode NotTrainable = new("optim.not_trainable", Severity.Error,
        "An optimizer was given a tensor that does not require gradients.",
        "Pass Module.Parameters() to the optimizer (in code that extends GodotRL).");
    public static readonly DiagnosticCode DeviceChanged = new("optim.device_changed", Severity.Error,
        "A parameter moved to another device after its optimizer was made.",
        "Make the optimizer after moving the model (in code that extends GodotRL).");

    readonly Tensor[] _parameters;
    readonly List<(string Name, Tensor[] Values)> _slots = new();

    /// <summary>Rejects parameters without gradients; create the optimizer after moving the module.</summary>
    protected Optimizer(IReadOnlyList<Tensor> parameters, float learningRate)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = new Tensor[parameters.Count];
        for (int i = 0; i < _parameters.Length; i++)
        {
            var p = parameters[i] ?? throw new ArgumentNullException(nameof(parameters), $"Parameter {i} is null.");
            if (!p.RequiresGrad)
                throw DiagnosticException.Of(NotTrainable, i.ToString(CultureInfo.InvariantCulture),
                    $"Parameter {i} {ShapeUtil.Format(p.Shape)} does not require gradients (a buffer?); pass Module.Parameters().");
            _parameters[i] = p;
        }
        LearningRate = learningRate;
    }

    public IReadOnlyList<Tensor> Parameters => _parameters;
    public float LearningRate { get; set; }
    public long StepCount { get; protected set; }

    /// <summary>Zeroed state tensors, one per parameter, on each parameter's device.</summary>
    protected Tensor[] Slot(string name)
    {
        StateBlob.CheckName(name);
        foreach (var (existing, _) in _slots)
            if (existing == name) throw new ArgumentException($"{GetType().Name} already has a slot named '{name}'.", nameof(name));
        var values = new Tensor[_parameters.Length];
        for (int i = 0; i < values.Length; i++) values[i] = Tensor.Persistent(_parameters[i].Device, _parameters[i].Shape);
        _slots.Add((name, values));
        return values;
    }

    /// <summary>Stops with <c>optim.device_changed</c> when a parameter moved after the optimizer was made.</summary>
    protected void CheckDevice(int index, Tensor state)
    {
        var parameter = _parameters[index];
        if (!ReferenceEquals(parameter.Device, state.Device))
            throw DiagnosticException.Of(DeviceChanged, index.ToString(CultureInfo.InvariantCulture),
                $"{GetType().Name}: parameter {index} is on {parameter.Device} but its optimizer state is on {state.Device}. " +
                "Create the optimizer after moving the model (Module.To).");
    }

    /// <summary>Parameters without a gradient are skipped; the step count still increments.</summary>
    public abstract void Step();

    /// <summary>Forgets every step taken: the step count and all state are as for a new optimizer.</summary>
    public virtual void Restart()
    {
        StepCount = 0;
        foreach (var (_, values) in _slots)
            foreach (var value in values)
            {
                using var write = value.OpenWrite();
                write.Values.Clear();
            }
    }

    public void ZeroGrad()
    {
        foreach (var p in _parameters) p.ZeroGrad();
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("steps", StepCount);
        foreach (var (name, values) in _slots)
        {
            var slot = w.Child(name);
            for (int i = 0; i < values.Length; i++) slot.Tensor(i.ToString(CultureInfo.InvariantCulture), values[i]);
        }
        SaveExtra(w);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        StepCount = r.Long("steps");
        foreach (var (name, values) in _slots)
        {
            var slot = r.Child(name);
            for (int i = 0; i < values.Length; i++) slot.Tensor(i.ToString(CultureInfo.InvariantCulture), values[i]);
        }
        LoadExtra(r);
    }

    protected virtual void SaveExtra(StateWriter w) { }
    protected virtual void LoadExtra(StateReader r) { }
}
