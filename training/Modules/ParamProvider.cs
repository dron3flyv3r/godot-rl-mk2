using Godot;
using GodotRL.Curriculum;

namespace GodotRL;

/// <summary>
/// Fills <paramref name="values"/> (field name → value) with one episode's parameters for <paramref name="agent"/>
/// and returns the rest of the draw. The Academy packs both under <c>RLContract.ParamDraw</c> keys for GDScript.
/// <paramref name="reset"/> tells which arena reset the episode begins after: agents with the same one are
/// siblings of one reset (a provider that draws per arena gives them one draw).
/// </summary>
public delegate ParamDraw ParamProvider(Node agent, ArenaReset reset, Godot.Collections.Dictionary values);
