using System;

namespace GodotRL.Distributed;

/// <summary>One message on a module channel: who sent it (0 = learner or local, n = worker n) and the payload.</summary>
public readonly record struct ModuleMessage(ModuleChannel Channel, int From, ReadOnlyMemory<byte> Payload);
