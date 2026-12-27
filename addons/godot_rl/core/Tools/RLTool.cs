using System.Threading.Tasks;

namespace GodotRL.Tools;

/// <summary>
/// A tool: a function of its <see cref="InputAttribute"/> and <see cref="OptionAttribute"/> properties. The host sets them, then calls
/// <see cref="Run"/>, and calls it again when an option changes or a followed input grows. Calls never overlap, and the properties never
/// change during one. All of them happen on a background thread.
/// </summary>
public abstract class RLTool
{
    /// <summary>Why the tool cannot work with these inputs (no Conv2D layer), or <see cref="Availability.Ready"/>.</summary>
    protected internal virtual Availability Check() => Availability.Ready;

    /// <summary>Heavy work that depends on the inputs only, once per set of inputs; keep it in fields. The options are not set yet.</summary>
    protected internal virtual Task Prepare(ToolRun run) => Task.CompletedTask;

    /// <summary>Leaves options out of the page that mean nothing for these inputs. Called after <see cref="Prepare"/>; the options are not set yet.</summary>
    protected internal virtual void Arrange(OptionForm form) { }

    /// <summary>Computes and shows. No side effects: those belong in a <see cref="ToolActionAttribute"/> method.</summary>
    protected internal abstract Task Run(ToolRun run);
}
