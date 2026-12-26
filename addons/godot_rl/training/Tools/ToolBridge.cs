using System;
using Godot;
using Godot.Collections;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// The editor's way to the tools: GDScript makes one by this script's path and keeps it in the tree. It closes every open tool before
/// Godot unloads the C# assemblies and says so on both sides of a build. Everything crosses as plain data under <see cref="Keys"/>.
/// </summary>
[Tool]
public partial class ToolBridge : Node, ISerializationListener
{
    [GdMirror("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd", Member = "Toolbox")]
    public static class Keys
    {
        /// <summary>Toolbox: an Array of tools in display order, and an Array of RLDiagnostic forms.</summary>
        public const string Tools = "tools", Problems = "problems";
        /// <summary>A tool. <c>missing</c> is why it cannot open on this subject (its first missing input's reason), or "". <c>source</c> is "" for a tool of the plugin, else where it comes from.</summary>
        public const string Id = "id", Name = "name", Summary = "summary", Group = "group", GroupLabel = "group_label", Missing = "missing", Source = "source",
            RunChart = "run_chart";
    }

    /// <summary>The keys of the Dictionary that says what a page is open on.</summary>
    [GdMirror("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd", Member = "Subject")]
    public static class SubjectKeys
    {
        /// <summary>Absolute paths; "" or absent when there is none. <c>shown_runs</c> is a PackedStringArray of run folders.</summary>
        public const string RunFolder = "run_folder", ModelPath = "model_path", ShownRuns = "shown_runs", RunsFolder = "runs_folder", ProjectFolder = "project_folder";
    }

    /// <summary>On the main thread, just before a build unloads C#: every open tool is closed and its own views are freed. Keep no <see cref="OpenToolHandle"/> after it.</summary>
    [Signal] public delegate void UnloadingEventHandler();

    /// <summary>The new assemblies are in: read the toolbox again and open what was open. <c>stubborn</c> names the tools that did not end in time.</summary>
    [Signal] public delegate void LoadedEventHandler(string[] stubborn);

    public Dictionary Toolbox(Dictionary subject) => throw new NotImplementedException();

    /// <summary>Opens a tool. <paramref name="saved"/> is what <see cref="OpenToolHandle.Saved"/> gave before, or empty. Null for an unknown id.</summary>
    public OpenToolHandle? Open(string toolId, Dictionary subject, Dictionary saved) => throw new NotImplementedException();

    public void OnBeforeSerialize() => throw new NotImplementedException();
    public void OnAfterDeserialize() => throw new NotImplementedException();
}
