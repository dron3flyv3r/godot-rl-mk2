using System.Text.Json;
using GodotRL.Data;
using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// The <c>update_size</c> section of a session whose trainer has an update size (<see cref="IUpdateSize"/>): Steps per
/// update, the per-agent floor and how it is set, the agents counted, and the steps an update actually uses. Absent for
/// a trainer without it. Read in GDScript by <c>rl_run_update_size.gd</c>.
/// </summary>
public sealed class RunUpdateSize : TrainingCallback, IRunSection
{
    public const string Section = "update_size";
    public static readonly RunSectionKey SectionKey = new(Section);

    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_update_size.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunUpdateSize.Section, StepsPerUpdate = "steps_per_update", FloorMode = "floor_mode",
            Floor = "floor", Agents = "agents", UsedPerUpdate = "used_per_update";
    }

    IUpdateSize? _size;

    public RunSectionKey Key => SectionKey;

    public override void OnTrainingStarted(TrainingContext ctx) => _size = ctx.Get<IUpdateSize>();

    public void Write(Utf8JsonWriter json)
    {
        if (_size is not { } size) return;
        json.WriteNumber(Keys.StepsPerUpdate, size.StepsPerUpdate);
        json.WriteString(Keys.FloorMode, RunFolder.IdOf(size.FloorMode));
        json.WriteNumber(Keys.Floor, size.MinStepsPerAgent);
        json.WriteNumber(Keys.Agents, size.Agents);
        json.WriteNumber(Keys.UsedPerUpdate, size.UsedPerUpdate);
    }
}
