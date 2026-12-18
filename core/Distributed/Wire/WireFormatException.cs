using System;

namespace GodotRL.Distributed.Wire;

/// <summary>A message that cannot be decoded (cut short, an unknown id, bytes left over). The one rule: close the channel with its message as the reason.</summary>
public sealed class WireFormatException(string message) : Exception(message);
