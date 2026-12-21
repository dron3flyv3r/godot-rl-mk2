using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>Module traffic: one <c>ModuleRouter</c> frame (channel name + payload), carried as is.</summary>
public readonly record struct Module(ReadOnlyMemory<byte> Frame) : IWireMessage<Module>
{
    public static byte Id => 10;

    public static Module Read(ref WireReader reader) => new(reader.ReadBlob());

    public void Write(WireBuffer buffer) => buffer.WriteBlob(Frame.Span);
}
