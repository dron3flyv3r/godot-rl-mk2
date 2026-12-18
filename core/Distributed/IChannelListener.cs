using System;

namespace GodotRL.Distributed;

/// <summary>Seam: accepts worker channels on the learner; never blocks.</summary>
public interface IChannelListener : IDisposable
{
    /// <summary>Where workers connect: the endpoint asked for, with a free port filled in (<c>127.0.0.1:0</c> → <c>127.0.0.1:41873</c>).</summary>
    string Endpoint { get; }
    bool TryAccept(out IMessageChannel? channel);
}
