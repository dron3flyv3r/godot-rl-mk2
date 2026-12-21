namespace GodotRL.Discovery;

/// <summary>Base of every discoverable kind (layers, ops, heads, algorithms, value kinds, param kinds).</summary>
public abstract class Descriptor
{
    /// <summary>The one string: in files, on the wire, in GDScript. Dotted owner outside <c>GodotRL</c>.</summary>
    public abstract string Id { get; }
    public virtual string Label => Id;
    /// <summary>The model format version that can hold this descriptor.</summary>
    public virtual int Since => 1;
    /// <summary>
    /// In a family with GDScript kernels (<see cref="GdCatalogAttribute.KernelBases"/>): a built-in without a
    /// kernel is reported by codegen. False for descriptors the GDScript runtime runs another way.
    /// </summary>
    public virtual bool NeedsGdKernel => true;
    /// <summary>Declared in a <c>GodotRL</c> namespace; set by the catalog, never by the author.</summary>
    public bool IsBuiltin { get; internal set; }
    public sealed override string ToString() => Id;
}
