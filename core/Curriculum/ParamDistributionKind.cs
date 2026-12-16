using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// Descriptor of a draw kind (constant, range, choice, ramp, or an outside one), found by the catalog. Reads a
/// distribution back from a checkpoint or a worker's table.
/// </summary>
[GdCatalog("PARAM_DISTRIBUTIONS")]
public abstract class ParamDistributionKind : Descriptor
{
    public abstract bool Accepts(FieldSlot field);
    public abstract ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics);
}
