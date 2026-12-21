using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>Turns declared types into descriptors (a <c>[Layer]</c> class, an algorithm class). Found like any class.</summary>
public abstract class DescriptorSource<T> where T : Descriptor
{
    public abstract IEnumerable<T> From(Type type, DiagnosticList problems);
}
