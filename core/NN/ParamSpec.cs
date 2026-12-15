using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>What a parameter is for; the init scheme works by role.</summary>
public enum ParamRole : byte { Weight, Bias, Scale, Shift, Recurrent, Other }

/// <summary>A parameter's own initializer; wins over the scheme.</summary>
public delegate void ParamInit(Tensor value, Rng rng);

/// <summary>Static declaration of a parameter: its name (a graph name), role and optional initializer.</summary>
public sealed record ParamSpec
{
    ParamSpec(string name, ParamRole role, ParamInit? init, bool trainable)
    {
        Name = name;
        Role = role;
        Init = init;
        Trainable = trainable;
    }

    public string Name { get; }
    public ParamRole Role { get; }
    public ParamInit? Init { get; }
    /// <summary>False for buffers.</summary>
    public bool Trainable { get; }

    public static ParamSpec Weight(string name, ParamInit? init = null) => new(name, ParamRole.Weight, init, true);
    public static ParamSpec Recurrent(string name, ParamInit? init = null) => new(name, ParamRole.Recurrent, init, true);
    public static ParamSpec Bias(string name, ParamInit? init = null) => new(name, ParamRole.Bias, init, true);
    public static ParamSpec Scale(string name) => new(name, ParamRole.Scale, null, true);
    public static ParamSpec Shift(string name) => new(name, ParamRole.Shift, null, true);
    public static ParamSpec Other(string name, ParamInit? init = null) => new(name, ParamRole.Other, init, true);
    public static ParamSpec Buffer(string name, ParamInit? init = null) => new(name, ParamRole.Other, init, false);
}

/// <summary>How <see cref="Module.Initialize"/> fills parameters by role. Init draws on the host with <see cref="Rng"/>.</summary>
public abstract class InitScheme
{
    public abstract void Fill(Tensor value, ParamRole role, Rng rng);

    /// <summary>Orthogonal weights (modified Gram-Schmidt in double) with <paramref name="gain"/>, zero biases.</summary>
    public static InitScheme Orthogonal(float gain) => new ByRole((t, rng) => Init.Orthogonal(t, rng, gain));
    /// <summary>Uniform ±1/sqrt(fan in) weights, zero biases.</summary>
    public static InitScheme LeCun { get; } = new ByRole(Init.LeCunUniform);
    /// <summary>Glorot uniform weights, zero biases.</summary>
    public static InitScheme Xavier { get; } = new ByRole((t, rng) => Init.XavierUniform(t, rng));

    /// <summary>Weights and recurrent weights by the given rule; scales one; biases, shifts and others zero.</summary>
    sealed class ByRole(Action<Tensor, Rng> weights) : InitScheme
    {
        public override void Fill(Tensor value, ParamRole role, Rng rng)
        {
            switch (role)
            {
                case ParamRole.Weight or ParamRole.Recurrent: weights(value, rng); break;
                case ParamRole.Scale: Init.Constant(value, 1f); break;
                default: Init.Constant(value, 0f); break;
            }
        }
    }
}
