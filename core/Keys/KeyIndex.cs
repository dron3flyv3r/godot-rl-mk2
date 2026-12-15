using System;
using GodotRL.Diagnostics;

namespace GodotRL.Keys;

/// <summary>
/// The only route from a name back to a declared key, for file readers, wire decoders and the
/// GDScript and editor bridges. Built once by scanning <c>static readonly</c> key fields.
/// </summary>
public static class KeyIndex
{
    public static readonly DiagnosticCode InvalidName = new("key.invalid_name");
    public static readonly DiagnosticCode ConflictingDeclaration = new("key.conflicting_declaration");
    public static readonly DiagnosticCode MissingOwner = new("key.missing_owner");

    public static DiagnosticList Problems => throw new NotImplementedException();

    /// <summary>The declared key of kind <typeparamref name="TKey"/> with this name, or null.</summary>
    public static TKey? Find<TKey>(string name) where TKey : Key => throw new NotImplementedException();

    /// <summary>The declared metric, or an undeclared game metric cached by name.</summary>
    public static Metric ResolveMetric(string name) => throw new NotImplementedException();

    /// <summary>The declared reward source, or an undeclared one cached by name.</summary>
    public static RewardSource ResolveRewardSource(string name) => throw new NotImplementedException();
}
