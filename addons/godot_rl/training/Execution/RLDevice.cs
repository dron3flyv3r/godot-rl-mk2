using Godot;
using GodotRL.Devices;

namespace GodotRL;

// docs: internal
/// <summary>Where a behavior trains. Optional addons add GPU devices as subclasses.</summary>
[GlobalClass]
public abstract partial class RLDevice : Resource
{
    public abstract Device Create();
}
