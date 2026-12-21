namespace GodotRL.Discovery;

/// <summary>How the GDScript runtime runs a descriptor. Mirrored as <c>RLCatalog.GdSupport</c>.</summary>
[GdCatalogEnum]
public enum GdSupport : byte
{
    None = 0,
    Lowered = 1,
    Kernel = 2,
}
