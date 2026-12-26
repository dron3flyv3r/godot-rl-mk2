using System.Runtime.CompilerServices;
using Godot;
using GodotRL.NN.Networks;

namespace GodotRL.Bridge;

/// <summary>
/// Tells <see cref="SourcePaths"/> how to find the project's folder, so traced C# layers name their files res://. It must
/// not call Godot itself: an exported game loads this assembly before Godot's C# side is ready, and would crash.
/// </summary>
internal static class ProjectSourcePaths
{
#pragma warning disable CA2255 // the game assembly is the application here
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install() => SourcePaths.UseProject(() => ProjectSettings.GlobalizePath(SourcePaths.ProjectPrefix));
}
