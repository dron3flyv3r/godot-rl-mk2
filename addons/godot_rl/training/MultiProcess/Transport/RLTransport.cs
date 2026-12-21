using Godot;
using GodotRL.Distributed;

namespace GodotRL;

/// <summary>
/// How learner and workers talk, as an Inspector resource (<c>RLMultiProcess.Transport</c>). A new transport is a new leaf
/// that builds an <see cref="ITransport"/>; empty on the node means <see cref="RLTcpTransport"/>.
/// </summary>
[GlobalClass]
public abstract partial class RLTransport : Resource
{
    /// <summary>The transport both sides use (workers connect with it, the learner listens with it).</summary>
    protected internal abstract ITransport CreateTransport();

    /// <summary>Where the learner listens; a free port is filled in once it does.</summary>
    protected internal abstract string ListenEndpoint { get; }

    /// <summary>Where a calibration trial listens while the learner already listens at <see cref="ListenEndpoint"/>.</summary>
    protected internal virtual string TrialEndpoint => ListenEndpoint;
}
