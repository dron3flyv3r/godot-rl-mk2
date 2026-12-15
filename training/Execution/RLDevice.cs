using Godot;
using GodotRL.Devices;

namespace GodotRL.Training.Execution;

/// <summary>Where a behavior trains. Optional addons add GPU devices as subclasses.</summary>
[GlobalClass]
public abstract partial class RLDevice : Resource
{
    public abstract Device Create();
}

/// <summary>The CPU device (SIMD kernels, worker threads).</summary>
[GlobalClass]
public partial class RLCpuDevice : RLDevice
{
    public override Device Create() => CpuDevice.Instance;
}
