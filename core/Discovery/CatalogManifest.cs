using System;
using System.Collections.Generic;

namespace GodotRL.Discovery;

/// <summary>Serializable snapshot of the catalog: what <c>Codegen</c> turns into <c>rl_catalog.gd</c>.</summary>
public sealed record CatalogManifest
{
    public IReadOnlyList<Entry> Ops { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Layers { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Heads { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Algorithms { get; init; } = Array.Empty<Entry>();

    /// <summary>One descriptor as GDScript sees it.</summary>
    public sealed record Entry(string Id, string Label, bool IsBuiltin, int Since, GdSupport Gd);

    public static CatalogManifest Build() => throw new NotImplementedException();
}
