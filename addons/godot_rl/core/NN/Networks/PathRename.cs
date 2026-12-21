namespace GodotRL.NN.Networks;

/// <summary>A <see cref="Rename"/> once traced: module path to module path, the form a model loader applies.</summary>
public sealed record PathRename(string From, string To);
