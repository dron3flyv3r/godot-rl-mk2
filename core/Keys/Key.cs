using System;
using System.Text;

namespace GodotRL.Keys;

/// <summary>
/// Base of every named thing that crosses a component boundary. The name is the one string used in
/// files, on the wire and in GDScript; keys compare by concrete type and name.
/// </summary>
public abstract class Key : IEquatable<Key>
{
    readonly int _hash;

    protected Key(string name, string? label) : this(name, label, KeyNameRules.Path) { }

    private protected Key(string name, string? label, KeyNameRules rules)
    {
        if (rules != KeyNameRules.Derived) KeyName.Check(name, rules);
        Name = name;
        Label = string.IsNullOrEmpty(label) ? KeyName.LabelOf(name) : label;
        _hash = HashCode.Combine(GetType(), name);
    }

    public string Name { get; }
    public string Label { get; }

    public bool Equals(Key? other) =>
        ReferenceEquals(this, other) || (other is not null && other.GetType() == GetType() && other.Name == Name);

    public sealed override bool Equals(object? obj) => obj is Key k && Equals(k);
    public sealed override int GetHashCode() => _hash;
    public override string ToString() => Name;
}

/// <summary>How a key name is split into segments.</summary>
internal enum KeyNameRules
{
    /// <summary><c>train/policy_loss</c>, <c>lab.rnd/bonus</c>: segments by '/', a dotted owner first.</summary>
    Path,
    /// <summary><c>agent.unknown_mode</c>, <c>lab.dqn.continuous_branch</c>: segments by '.'.</summary>
    Code,
    /// <summary>
    /// A name built from another key's checked name (<c>head/lab.q</c>, <c>knob/lab.epsilon</c>): the source
    /// name was checked, so the dotted owner may sit after the prefix.
    /// </summary>
    Derived,
}

internal static class KeyName
{
    public static void Check(string name, KeyNameRules rules)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0) throw new ArgumentException("A key name must not be empty.", nameof(name));
        char separator = rules == KeyNameRules.Path ? '/' : '.';
        var segments = name.Split(separator);
        for (int s = 0; s < segments.Length; s++)
        {
            string segment = segments[s];
            if (segment.Length == 0) throw Bad(name, "has an empty segment");
            if (rules == KeyNameRules.Path && s == 0 && segment.Contains('.'))
            {
                foreach (var part in segment.Split('.'))
                    if (!IsSnake(part)) throw Bad(name, "has an owner that is not snake_case");
                continue;
            }
            if (!IsSnake(segment)) throw Bad(name, "is not lowercase snake_case");
        }
    }

    public static string LabelOf(string name)
    {
        int cut = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('.'));
        string last = name[(cut + 1)..].Replace('_', ' ');
        if (last.Length == 0) return name;
        var b = new StringBuilder(last);
        b[0] = char.ToUpperInvariant(b[0]);
        return b.ToString();
    }

    static bool IsSnake(string part)
    {
        if (part.Length == 0 || !(part[0] is >= 'a' and <= 'z' || part[0] is >= '0' and <= '9')) return false;
        foreach (char c in part)
            if (!(c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '_')) return false;
        return true;
    }

    static ArgumentException Bad(string name, string why) => new($"Key name '{name}' {why}.", nameof(name));
}
