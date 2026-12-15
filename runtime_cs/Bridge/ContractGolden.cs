using System;
using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// Test helper for the C#↔GDScript parity test: every name and mirrored enum value in <see cref="RLContract"/> and
/// the slot enums as a Dictionary (section → name → value), so <c>tests/godot/test_contract_parity.gd</c> can
/// compare it with <c>rl_contract.gd</c> without reading internal C#. Loaded by path from that test only.
/// </summary>
public partial class ContractGolden : RefCounted
{
    public Godot.Collections.Dictionary Names() => throw new NotImplementedException();
}
