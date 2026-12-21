namespace GodotRL.Actions;

/// <summary>The built-in head kinds, found by the catalog through these fields.</summary>
public static class BuiltinHeads
{
    public static readonly CategoricalHead Categorical = new();
    public static readonly GaussianHead Gaussian = new();
}
