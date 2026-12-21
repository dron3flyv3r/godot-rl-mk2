using System.Runtime.CompilerServices;
using Godot;
using GodotRL.NN.Networks;

namespace GodotRL.Bridge;

/// <summary>Names the project's folder for <see cref="SourcePaths"/> when the game assembly loads, so traced C# layers name their files res://.</summary>
internal static class ProjectSourcePaths
{
#pragma warning disable CA2255 // the game assembly is the application here
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install() => SourcePaths.UseProject(ProjectSettings.GlobalizePath(SourcePaths.ProjectPrefix));
}
