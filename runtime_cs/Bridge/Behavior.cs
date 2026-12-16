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
    /// <summary>An <c>RLAlgorithmConfig</c> resource, or null.</summary>
    public Resource? Algorithm => Resource.Get(RLContract.Behavior.Algorithm).AsGodotObject() as Resource;
    public Resource? Model => Resource.Get(RLContract.Behavior.Model).AsGodotObject() as Resource;
    public bool Deterministic => Resource.Get(RLContract.Behavior.Deterministic).AsBool();

    BehaviorMode ModeOf(int value) => Enum.IsDefined((BehaviorMode)value)
        ? (BehaviorMode)value
        : throw DiagnosticException.Of(RLContract.DiagnosticCodes.AgentUnknownMode, Resource.ResourcePath,
            $"Behavior mode {value} is not one of {string.Join(", ", Enum.GetNames<BehaviorMode>())}.");
}
