using System.Reflection;

namespace GodotRL.NN.Graphs;

/// <summary>
/// One field of a layer settings record as a graph node holds it: its node key (<c>fn</c> for <c>Op</c>), its property,
/// whether it is always written (a constructor parameter without a default), and its default (null when required).
/// </summary>
public sealed record SettingsField(string Key, PropertyInfo Property, bool Required, object? Default);
