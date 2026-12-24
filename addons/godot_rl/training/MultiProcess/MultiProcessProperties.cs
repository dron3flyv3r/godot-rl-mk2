using Godot;
using GodotRL.Discovery;

namespace GodotRL.MultiProcess;

/// <summary>The names the editor (the Inspector's Layout block, the Train menu) reads from an <c>RLMultiProcess</c> node, which GDScript repeats.</summary>
[GdMirror("res://addons/godot_rl/editor/launcher/multi_process_node.gd", Member = "RLProperties")]
public static class MultiProcessProperties
{
    public static readonly StringName Class = "RLMultiProcess", Workers = "Workers", WorkerCount = "WorkerCount",
        CopiesPerWorker = "CopiesPerWorker", CopyCount = "CopyCount", Sync = "Sync", PreviewDuringUpdate = "PreviewDuringUpdate",
        PolicyLag = "PolicyLag", AllowLargerUpdates = "AllowLargerUpdates";
}
