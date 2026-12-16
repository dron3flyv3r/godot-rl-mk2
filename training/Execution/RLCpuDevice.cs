using Godot;
using GodotRL.Devices;

namespace GodotRL;

/// <summary>The CPU device (SIMD kernels, worker threads).</summary>
[GlobalClass]
public partial class RLCpuDevice : RLDevice
{
    public override Device Create() => CpuDevice.Instance;
}
