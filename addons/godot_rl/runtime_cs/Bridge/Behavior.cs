using System;
using Godot;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>What a behavior does. Mirrored as <c>RLBehavior.BehaviorMode</c> (same values).</summary>
[GdMirror(RLContract.Scripts.Behavior)]
public enum BehaviorMode { Train = 0, Inference = 1, Heuristic = 2 }

/// <summary>A behavior resource (<c>RLBehavior</c>, GDScript) read through the contract names. The only C# code that reads its properties.</summary>
internal readonly record struct BehaviorRef(Resource Resource)
{
    /// <summary>The behavior name, or the resource's file name when it has none.</summary>
    public string Name => Resource.Call(RLContract.Behavior.DisplayName).AsString();
    public BehaviorMode Mode => ModeOf(Resource.Get(RLContract.Behavior.Mode).AsInt32());
    /// <summary>
    /// The <c>RLAlgorithmConfig</c> resource in force (the behavior's own when it overrides, else
    /// <paramref name="inherited"/>, the Academy's default), or null.
    /// </summary>
    public Resource? AlgorithmOr(Resource? inherited) =>
        Resource.Call(RLContract.Behavior.AlgorithmOr, Variant.From(inherited)).AsGodotObject() as Resource;
    /// <summary>An algorithm is set but the behavior does not override the Academy's, so it is not used.</summary>
    public bool AlgorithmIgnored => Resource.Call(RLContract.Behavior.AlgorithmIgnored).AsBool();
    public Resource? Model => Resource.Get(RLContract.Behavior.Model).AsGodotObject() as Resource;
    public bool Deterministic => Resource.Get(RLContract.Behavior.Deterministic).AsBool();
    /// <summary>The network script resource (<c>RLNetwork</c> or <c>RLCsNetwork</c>), or null for the algorithm's default.</summary>
    public Resource? Network => Resource.Get(RLContract.Behavior.Network).AsGodotObject() as Resource;

    BehaviorMode ModeOf(int value) => Enum.IsDefined((BehaviorMode)value)
        ? (BehaviorMode)value
        : throw DiagnosticException.Of(RLContract.DiagnosticCodes.AgentUnknownMode, Resource.ResourcePath,
            $"Behavior mode {value} is not one of {string.Join(", ", Enum.GetNames<BehaviorMode>())}.");
}
