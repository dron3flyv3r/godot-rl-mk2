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

    /// <summary>
    /// Game code declares keys of this kind under plain names (rewards, game metrics, observation keys); every
    /// other kind declared outside the plugin carries a dotted owner (<c>lab.rnd/bonus</c>).
    /// </summary>
    internal virtual bool IsGameFacing => false;

    /// <summary>Keys built from this one (<c>knob/&lt;name&gt;</c>, <c>head/&lt;name&gt;</c>), indexed beside it.</summary>
    internal virtual Key[] DerivedKeys => [];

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

    /// <summary>The first path segment names an owner (<c>lab.rnd/bonus</c>, <c>lab.q</c>).</summary>
    public static bool HasOwner(string name)
    {
        int slash = name.IndexOf('/');
        return (slash < 0 ? name : name[..slash]).Contains('.');
    }

    /// <summary>Words of a member name, each capitalized: <c>jump_height</c> and <c>JumpHeight</c> give "Jump Height".</summary>
    public static string WordsOf(string memberName)
    {
        var b = new StringBuilder(memberName.Length + 4);
        bool startWord = true;
        for (int i = 0; i < memberName.Length; i++)
        {
            char c = memberName[i];
            if (c == '_')
            {
                startWord = true;
                continue;
            }
            bool upperAfterLower = char.IsUpper(c) && i > 0 && (char.IsLower(memberName[i - 1]) || char.IsDigit(memberName[i - 1]));
            if ((startWord || upperAfterLower) && b.Length > 0) b.Append(' ');
            b.Append(startWord || upperAfterLower ? char.ToUpperInvariant(c) : c);
            startWord = false;
        }
        return b.ToString();
    }

    /// <summary>The words of a member name as they stand in a sentence that starts with them: <c>MostNeeded</c> gives "Most needed". An acronym stays one.</summary>
    public static string PhraseOf(string memberName)
    {
        string[] words = WordsOf(memberName).Split(' ');
        for (int i = 1; i < words.Length; i++)
            if (words[i].Length > 1 && !char.IsUpper(words[i][1])) words[i] = words[i].ToLowerInvariant();
        return string.Join(' ', words);
    }

    /// <summary><c>JumpHeight</c> → <c>jump_height</c>; an acronym stays one word (<c>MaxKL</c> → <c>max_kl</c>).</summary>
    public static string SnakeOf(string memberName)
    {
        var b = new StringBuilder(memberName.Length + 4);
        for (int i = 0; i < memberName.Length; i++)
        {
            char c = memberName[i];
            if (char.IsUpper(c))
            {
                bool afterLower = i > 0 && (char.IsLower(memberName[i - 1]) || char.IsDigit(memberName[i - 1]));
                bool acronymEnd = i > 0 && char.IsUpper(memberName[i - 1]) && i + 1 < memberName.Length && char.IsLower(memberName[i + 1]);
                if ((afterLower || acronymEnd) && b.Length > 0 && b[^1] != '_') b.Append('_');
                b.Append(char.ToLowerInvariant(c));
            }
            else b.Append(c);
        }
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
