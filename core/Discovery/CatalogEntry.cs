namespace GodotRL.Discovery;

/// <summary>One descriptor of a <see cref="CatalogFamily"/> as GDScript sees it.</summary>
public sealed record CatalogEntry(string Id, string Label, bool IsBuiltin, int Since, GdSupport Gd, bool NeedsGdKernel);
