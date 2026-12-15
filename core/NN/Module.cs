using System;
using System.Collections.Generic;
using GodotRL.Devices;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>Called with a module's output after its forward pass (activation probes).</summary>
public delegate void ForwardHook(string path, Module module, Tensor output);

/// <summary>
/// Base of trainable code. Parameters are allocated with <see cref="Param"/> from static
/// <see cref="ParamSpec"/>s; children are readonly fields (key: field name in snake_case) or
/// <see cref="ModuleList{T}"/>/<see cref="ModuleDict{T}"/> entries. Saved as its named tensors.
/// </summary>
public abstract class Module : IStateful
{
    /// <summary>Zeros on <see cref="Device.Current"/>, registered under the spec's name.</summary>
    protected Tensor Param(ParamSpec spec, params ReadOnlySpan<int> dims) => throw new NotImplementedException();
    /// <summary>Saved and moved with the module, never trained.</summary>
    protected Tensor Buffer(ParamSpec spec, params ReadOnlySpan<int> dims) => throw new NotImplementedException();

    /// <summary>Trainable parameters in registration order; cached by <see cref="Version"/>.</summary>
    public IReadOnlyList<Tensor> Parameters() => throw new NotImplementedException();
    public IEnumerable<KeyValuePair<string, Tensor>> NamedTensors() => throw new NotImplementedException();
    public IEnumerable<KeyValuePair<string, ParamSpec>> NamedSpecs() => throw new NotImplementedException();
    public IEnumerable<KeyValuePair<string, Module>> NamedChildren() => throw new NotImplementedException();

    /// <summary>The one init pass: each parameter's own <see cref="ParamSpec.Init"/>, else the scheme by role.</summary>
    public void Initialize(InitScheme scheme, Rng rng) => throw new NotImplementedException();
    public IDisposable OnForward(ForwardHook hook) => throw new NotImplementedException();
    public Module To(Device device) => throw new NotImplementedException();
    /// <summary>Bumps when the tree's parts change; an optimizer stops with <c>nn.params_changed</c> if it moved.</summary>
    public int Version => throw new NotImplementedException();

    /// <summary>Copies every named tensor of <paramref name="source"/> (same structure): a hard target-network update.</summary>
    public void CopyFrom(Module source) => throw new NotImplementedException();
    /// <summary><c>this = (1 - tau) · this + tau · source</c> over every named tensor: a Polyak target update.</summary>
    public void LerpFrom(Module source, float tau) => throw new NotImplementedException();

    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();

    private protected void RunHooks(Tensor output) => throw new NotImplementedException();
}

/// <summary>A module with a forward pass: one non-virtual <see cref="Forward"/> around <see cref="Compute"/>.</summary>
public abstract class Module<TIn, TOut> : Module
{
    public TOut Forward(TIn input, in ForwardContext ctx = default) => Compute(input, ctx);
    protected abstract TOut Compute(TIn input, in ForwardContext ctx);
}

/// <summary>One or more tensors in, one tensor out: base of layer modules and <see cref="Sequential"/>.</summary>
public abstract class TensorModule : Module<Layers.LayerInputs, Tensor>
{
    public Tensor Forward(Tensor input, in ForwardContext ctx = default) => Forward(new Layers.LayerInputs(input), ctx);
}

public static class ModuleExtensions
{
    /// <summary><see cref="Module.Initialize"/> that returns the module, for chaining.</summary>
    public static TModule Initialize<TModule>(this TModule module, InitScheme scheme, Rng rng) where TModule : Module
    {
        module.Initialize(scheme, rng);
        return module;
    }
}
