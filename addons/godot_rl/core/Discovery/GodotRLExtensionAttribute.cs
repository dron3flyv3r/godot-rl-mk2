using System;

namespace GodotRL.Discovery;

/// <summary><c>[assembly: GodotRLExtension]</c>: the catalog and the key index scan this assembly.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class GodotRLExtensionAttribute : Attribute { }
