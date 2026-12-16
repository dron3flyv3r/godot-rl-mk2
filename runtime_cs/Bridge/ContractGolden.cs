using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>
/// Test helper for the C#↔GDScript parity test: every <see cref="GdMirrorAttribute"/> section of the loaded
/// assemblies (<see cref="Mirrors.All"/>) as an Array of <c>{cs, script, member, names}</c>, names in GDScript
/// spelling mapped to their values, so <c>tests/godot/test_contract_parity.gd</c> can compare them with the
/// scripts without reading internal C#. Loaded by path from that test only.
/// </summary>
public partial class ContractGolden : RefCounted
{
    public Godot.Collections.Array Names()
    {
        var sections = new Godot.Collections.Array();
        foreach (var section in Mirrors.All)
        {
            var names = new Godot.Collections.Dictionary();
            foreach (var (name, value) in section.Names) names[name] = value;
            sections.Add(new Godot.Collections.Dictionary
            {
                ["cs"] = section.CsType.FullName ?? section.CsType.Name,
                ["script"] = section.Script,
                ["member"] = section.Member,
                ["names"] = names,
            });
        }
        return sections;
    }
}
