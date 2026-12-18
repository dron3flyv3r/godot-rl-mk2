namespace GodotRL.Distributed.Layout;

/// <summary>
/// What a calibrated layout is valid for: the scene, the hash of its behaviors' signatures, this machine's core count and
/// the plugin version. A cached layout with another key is stale.
/// </summary>
public readonly record struct LayoutKey(string Scene, string SignatureHash, int Cores, string PluginVersion);
