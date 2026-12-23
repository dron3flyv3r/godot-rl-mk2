using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// A <see cref="WorkerClient"/>'s link to its learner: the shared <see cref="ClientLink"/> (connect, <c>Hello</c>,
/// <c>Welcome</c>, refusal, stop, silence), plus the run's own messages, each handed to the client.
/// </summary>
internal sealed class LearnerPeer(WorkerClient client, ITransport transport, WorkerArgs args, string buildId, TimeSpan heartbeatInterval,
    TimeSpan heartbeatTimeout, TimeProvider clock) : ClientLink(transport, args, buildId, heartbeatInterval, heartbeatTimeout, clock)
{
    public override void On(in SpecAnswer message) => client.OnSpecAnswer(message);
    public override void On(in Weights message) => client.OnWeights(message);
    public override void On(in BehaviorEnded message) => client.OnBehaviorEnded(message);
    public override void On(in Synced message) => client.Synced.Receive(message);
    public override void On(in Module message) => client.OnModule(message);

    protected override void Welcomed(in Welcome message) => client.OnWelcome(message);
    protected override void Exited(int code, string reason) => client.OnExit(code);
}
