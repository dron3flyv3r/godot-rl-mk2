using Godot;
using GodotRL.Discovery;

namespace GodotRL.Training.MultiProcess;

/// <summary>The names the Inspector's Layout block reads from an <c>RLMultiProcess</c> node, which GDScript repeats.</summary>
[GdMirror("res://addons/godot_rl/training/MultiProcess/inspector/rl_multi_process_inspector.gd", Member = "Properties")]
public static class MultiProcessProperties
{
    public static readonly StringName Class = "RLMultiProcess", Workers = "Workers", WorkerCount = "WorkerCount",
        CopiesPerWorker = "CopiesPerWorker", CopyCount = "CopyCount", Sync = "Sync", PreviewDuringUpdate = "PreviewDuringUpdate",
        PolicyLag = "PolicyLag";
}
