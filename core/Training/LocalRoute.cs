using GodotRL.Distributed;

namespace GodotRL.Training;

/// <summary>One process: <c>session.UpdateIfReady()</c> each tick; module traffic comes back to this process's handlers.</summary>
public sealed class LocalRoute : IUpdateRoute
{
    public ProcessRole Role => ProcessRole.Local;
    public ModuleRouter Messages { get; } = new(ProcessRole.Local);
    public void Open(TrainingSession session) { }
    public void Poll(TrainingSession session) => session.UpdateIfReady();
    public void Close(TrainingSession session) { }
}
