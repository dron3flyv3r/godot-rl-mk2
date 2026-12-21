using System;
using System.Collections.Generic;

namespace GodotRL.Discovery;

/// <summary>
/// One mirrored section: the C# type, the GDScript script and member that repeat it (<c>""</c> for the script's
/// top-level constants), and its names in GDScript spelling with their values as text.
/// </summary>
public sealed record MirrorSection(Type CsType, string Script, string Member, IReadOnlyList<(string Name, string Value)> Names);
