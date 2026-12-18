using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>The worker's handler of what the learner sends; every message goes to its <see cref="WorkerClient"/>.</summary>
internal sealed class LearnerPeer(WorkerClient client) : WireHandler
{
    public override void On(in Welcome message) => client.OnWelcome(message);
    public override void On(in Refused message) => client.OnRefused(message);
    public override void On(in SpecAnswer message) => client.OnSpecAnswer(message);
    public override void On(in Weights message) => client.OnWeights(message);
    public override void On(in Synced message) => client.Synced.Receive(message);
    public override void On(in Heartbeat message) { }
    public override void On(in Stop message) => client.OnStop(message);
    public override void On(in Module message) => client.OnModule(message);
}
