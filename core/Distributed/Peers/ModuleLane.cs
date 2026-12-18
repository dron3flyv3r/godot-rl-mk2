using System;
using System.Collections.Generic;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// A <see cref="ModuleRouter"/>'s view of a channel the learner and a worker share with their own messages: each router
/// frame it sends goes out as a <see cref="Module"/> message, and the <see cref="Module"/> messages the owner receives
/// are queued here (<see cref="Enqueue"/>) for the router's next <see cref="ModuleRouter.Poll"/>. Disposing it leaves the
/// channel to its owner.
/// </summary>
internal sealed class ModuleLane : IMessageChannel
{
    IMessageChannel? _channel;
    readonly WireBuffer _buffer = new();
    readonly Queue<byte[]> _received = new();
    bool _closed;

    /// <param name="channel">Null: not connected yet (<see cref="Connect"/>); until then what is sent is dropped.</param>
    public ModuleLane(IMessageChannel? channel = null) => _channel = channel;

    public void Connect(IMessageChannel channel) => _channel = channel;

    public bool IsOpen => !_closed && _channel is { IsOpen: true };
    public string? CloseReason => IsOpen ? null : _closed ? "the module lane was closed" : _channel?.CloseReason ?? "not connected";

    public void Send(ReadOnlySpan<byte> message)
    {
        if (!IsOpen) return;
        _channel!.Send(new Module(message.ToArray()), _buffer);
    }

    public bool TryReceive(out ReadOnlyMemory<byte> message)
    {
        bool any = _received.TryDequeue(out var frame);
        message = frame;
        return any;
    }

    /// <summary>A received <see cref="Module"/> message's frame (copied: the message is valid during its dispatch only).</summary>
    public void Enqueue(ReadOnlySpan<byte> frame)
    {
        if (!_closed) _received.Enqueue(frame.ToArray());
    }

    public void Dispose()
    {
        _closed = true;
        _received.Clear();
    }
}
