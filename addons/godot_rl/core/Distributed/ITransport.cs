namespace GodotRL.Distributed;

/// <summary>Seam: opens channels (learner listens, worker connects). The endpoint's form belongs to the transport.</summary>
public interface ITransport
{
    IChannelListener Listen(string endpoint);
    IMessageChannel Connect(string endpoint);
}
