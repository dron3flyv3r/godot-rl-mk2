using System.Security.Cryptography;
using System.Text;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// The one check a host (the learner, a calibration trial's host) makes of a worker's <c>Hello</c>: the protocol, the
/// run's token (compared in fixed time), the build id, and a worker id inside the host's 1..n. Answers the
/// <see cref="Refused"/> to send, or null to admit; what the host does with a seat that is taken is its own rule.
/// </summary>
internal sealed class AdmissionGate
{
    readonly byte[] _token;
    readonly string _buildId;

    public AdmissionGate(string token, string buildId)
    {
        _token = Encoding.UTF8.GetBytes(token);
        _buildId = buildId;
    }

    /// <summary>The refusal for <paramref name="hello"/> by a host of <paramref name="workers"/> workers; null admits it.</summary>
    public Refused? Check(in Hello hello, int workers)
    {
        if (hello.Protocol != WireProtocol.Version)
            return new Refused(RefuseReason.Protocol, $"the learner speaks protocol {WireProtocol.Version}, the worker {hello.Protocol}");
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(hello.Token), _token))
            return new Refused(RefuseReason.Token, "the worker's run token is not this run's");
        if (hello.BuildId != _buildId)
            return new Refused(RefuseReason.Build, $"the learner's build is '{_buildId}', the worker's '{hello.BuildId}'");
        if (hello.Worker < 1 || hello.Worker > workers)
            return new Refused(RefuseReason.Full, $"worker {hello.Worker} is not one of this run's {workers} workers");
        return null;
    }
}
