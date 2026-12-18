using GodotRL.Keys;

namespace GodotRL.Distributed;

/// <summary>
/// Typed name of one module channel (<c>lab.selfplay/opponents</c>; extension ids carry a dotted owner).
/// Declared once as <c>static readonly</c> beside the module that owns the traffic.
/// </summary>
public sealed class ModuleChannel : Key
{
    public ModuleChannel(string name, string? label = null) : base(name, label) { }
}
