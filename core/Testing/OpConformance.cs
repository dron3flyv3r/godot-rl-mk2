using System;
using GodotRL.Tensors;

namespace GodotRL.Testing;

/// <summary>Conformance kit for ops: forward against a reference, backward against finite differences, device parity.</summary>
public static class OpConformance
{
    public static void Check(OpKind op, Tolerance tolerance) => throw new NotImplementedException();
}
