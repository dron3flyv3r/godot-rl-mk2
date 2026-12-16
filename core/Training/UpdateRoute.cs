using System;
using GodotRL.Distributed;

namespace GodotRL.Training;

/// <summary>
/// What a host does with a session's steps each tick: train here (<see cref="LocalRoute"/>), ship them to a learner
/// and load the policies it sends back (a worker), or take workers' steps and train on them (a learner). The
/// Academy asks its modules for one route per run (one answer, scene scope) and calls it for every session; the
/// distributed feature adds its routes as new files.
/// </summary>
[Exclusive("route the steps of each session", ExclusiveScope.Scene)]
public interface IUpdateRoute
{
    ProcessRole Role { get; }
    /// <summary>Module traffic across processes; goes into every session's <c>SessionOptions.Messages</c>.</summary>
    ModuleRouter Messages { get; }
    /// <summary>A session was built (a learner attaches its channels for that behavior).</summary>
    void Open(TrainingSession session);
    /// <summary>Once per physics tick per active session, after every agent ticked.</summary>
    void Poll(TrainingSession session);
    /// <summary>The session ended.</summary>
    void Close(TrainingSession session);
}

/// <summary>One process: <c>session.UpdateIfReady()</c> each tick; module traffic comes back to this process's handlers.</summary>
public sealed class LocalRoute : IUpdateRoute
{
    public ProcessRole Role => ProcessRole.Local;
    public ModuleRouter Messages { get; } = new(ProcessRole.Local);
    public void Open(TrainingSession session) { }
    public void Poll(TrainingSession session) => session.UpdateIfReady();
    public void Close(TrainingSession session) { }
}
