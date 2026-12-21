using System;

namespace GodotRL.Discovery;

/// <summary>
/// A built-in GDScript kernel: the descriptor id it runs, the <see cref="GdCatalogAttribute"/> family it serves
/// (the descriptor base, <c>ActionHeadKind</c> or <c>LayerType</c>), the script it lives in (<c>res://…</c>) and the
/// inner class (empty when the script itself is the kernel).
/// </summary>
public sealed record GdKernelScript(string Id, Type Family, string ScriptPath, string InnerClass);
