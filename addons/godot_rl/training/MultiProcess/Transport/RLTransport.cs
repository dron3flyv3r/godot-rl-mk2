using Godot;
using GodotRL.Distributed;

namespace GodotRL;

/// <summary>
/// How the learner and its workers talk: the <c>Transport</c> resource of <c>RLMultiProcess</c>. Subclass it to add one.
/// <para>A new transport is a new leaf that builds an <see cref="ITransport"/>; empty on the node means
/// <see cref="RLTcpTransport"/>.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLTransport : Resource
{
    /// <summary>Return the <c>ITransport</c> the learner listens with and workers connect with.</summary>
    protected internal abstract ITransport CreateTransport();

    /// <summary>The address the learner listens on, in the form your transport reads.</summary>
    protected internal abstract string ListenEndpoint { get; }

    /// <summary>The address Auto's trial runs listen on while the learner holds its own. The same as <c>ListenEndpoint</c> unless you override it.</summary>
    protected internal virtual string TrialEndpoint => ListenEndpoint;
}
