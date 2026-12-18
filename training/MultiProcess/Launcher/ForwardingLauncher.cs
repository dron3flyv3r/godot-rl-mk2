using GodotRL.Distributed.Launch;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>Any launcher, with every worker it starts watched by a <see cref="WorkerOutput"/>.</summary>
public sealed class ForwardingLauncher(IWorkerLauncher inner, WorkerOutput output) : IWorkerLauncher
{
    public bool CanRender => inner.CanRender;

    public IWorkerProcess Launch(WorkerArgs args)
    {
        var process = inner.Launch(args);
        output.Watch(process);
        return process;
    }
}
