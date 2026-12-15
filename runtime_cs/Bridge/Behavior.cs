using System;
using Godot;

namespace GodotRL.Bridge;

/// <summary>What a behavior does. Mirrored as <c>RLBehavior.BehaviorMode</c> (same values).</summary>
public enum BehaviorMode { Train = 0, Inference = 1, Heuristic = 2 }

/// <summary>A behavior resource (<c>RLBehavior</c>, GDScript) read through the contract names.</summary>
internal readonly record struct BehaviorRef(Resource Resource)
{
    public string Name => throw new NotImplementedException();
    public BehaviorMode Mode => throw new NotImplementedException();
    public Resource? Algorithm => throw new NotImplementedException();
    public Resource? Model => throw new NotImplementedException();
    public bool Deterministic => throw new NotImplementedException();
}
