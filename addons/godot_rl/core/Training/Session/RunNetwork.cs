using System;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Policies;

namespace GodotRL.Training.Session;

/// <summary>
/// The network a session trains, written as the <c>network</c> section: its hash (the policy signature's) and its whole
/// graph as canonical JSON with every node's info (module path, stream, part, source line), heads and critics included.
/// Left empty while the session has no graph policy (a factory that failed, or a policy written as code).
/// </summary>
public sealed class RunNetwork(TrainingSession session) : IRunSection
{
    public const string Section = "network";

    /// <summary>The keys of the <c>network</c> section.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_network.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunNetwork.Section, Hash = "hash", Graph = "graph";
    }

    public static readonly RunSectionKey SectionKey = new(Section);

    readonly TrainingSession _session = session ?? throw new ArgumentNullException(nameof(session));

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (_session.Trainer?.Get<GraphPolicy>() is not { } policy) return;
        json.WriteString(Keys.Hash, policy.Graph.Hash());
        json.WritePropertyName(Keys.Graph);
        policy.Network.Graph.WriteJson(json);
    }
}
