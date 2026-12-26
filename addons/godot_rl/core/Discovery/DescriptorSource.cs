using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>Turns declared types into descriptors (a <c>[Layer]</c> class, an algorithm class). Found like any class.</summary>
public abstract class DescriptorSource<T> where T : Descriptor
{
    /// <summary>
    /// The attribute that makes a class one of these, when there is one. Only public classes reach <see cref="From"/>; the catalog
    /// reports another one that carries this attribute.
    /// </summary>
    public virtual Type? Marker => null;

    public abstract IEnumerable<T> From(Type type, DiagnosticList problems);
}
