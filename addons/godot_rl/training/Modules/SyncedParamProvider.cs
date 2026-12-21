using Godot;
using GodotRL.Curriculum;

namespace GodotRL;

/// <summary>
/// A <see cref="ParamProvider"/> whose setting is decided where training happens: <paramref name="decided"/> is its synced
/// key's value as of the last version boundary (<see cref="RunSetup.RegisterParamProvider{T}"/>), so every process that
/// runs the scene draws under the same setting.
/// </summary>
public delegate ParamDraw SyncedParamProvider<in T>(T decided, Node agent, ArenaReset reset, Godot.Collections.Dictionary values);
