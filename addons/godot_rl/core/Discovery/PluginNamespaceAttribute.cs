using System;

namespace GodotRL.Discovery;

/// <summary>
/// Marks the namespace of the type it sits on as one of the plugin's own, for code the plugin compiles into the
/// game's assembly (<c>runtime_cs/</c>, <c>training/</c>), where the assembly alone cannot tell plugin from game.
/// One marked type per namespace is enough; a new plugin namespace is one marked type in a new file. Only
/// <c>GodotRL</c> and <c>GodotRL.*</c> namespaces count.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PluginNamespaceAttribute : Attribute { }
