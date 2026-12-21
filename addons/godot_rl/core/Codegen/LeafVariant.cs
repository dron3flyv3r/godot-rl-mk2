using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GodotRL.Codegen;

/// <summary>One leaf of a <see cref="LeafTemplate"/>: its placeholder values, <c>class</c> and <c>base</c> always among them.</summary>
public sealed partial class LeafVariant(IReadOnlyDictionary<string, string> values)
{
    public IReadOnlyDictionary<string, string> Values { get; } = values;
    public string ClassName => Values[LeafTemplate.ClassKey];
    public string BaseName => Values[LeafTemplate.BaseKey];

    /// <summary>The GDScript file name: <c>RLAgent3D</c> → <c>rl_agent_3d.gd</c>, <c>RLRewardArea2D</c> → <c>rl_reward_area_2d.gd</c>.</summary>
    public string GdFileName => string.Join('_', WordPattern().Matches(ClassName).Select(m => m.Value.ToLowerInvariant())) + ".gd";

    /// <summary>The C# file name: the class name.</summary>
    public string CsFileName => ClassName + ".cs";

    /// <summary>An acronym before a capitalized word, a capitalized or lower word, or digits with their unit (<c>3D</c>).</summary>
    [GeneratedRegex("[A-Z]+(?=[A-Z][a-z])|[A-Z]?[a-z]+|[0-9]+[A-Z]*|[A-Z]+")]
    private static partial Regex WordPattern();
}
