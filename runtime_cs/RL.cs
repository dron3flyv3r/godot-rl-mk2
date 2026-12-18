using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// C# entry points for game code; the same facade as GDScript's <c>RL</c>. Each call finds the node's agent
/// (the node itself or its nearest agent ancestor) and goes through the agent's <c>_rl_core()</c>.
/// <para>Cost on a GDScript agent: one <c>Call</c> per game call, by name (<c>RLContract.Core.RecordByName</c>,
/// <c>AddRewardByName</c>) with a <c>StringName</c> cached per key on first use, so no GDScript key object is
/// built per call. Calling these every tick for many agents is a per-agent call; batch game metrics where it
/// matters.</para>
/// </summary>
public static class RL
{
    /// <summary><see cref="RngFor"/> met an engine-made node name; the stream key uses the sibling index instead.</summary>
    public static readonly DiagnosticCode AutoNamedNode = new("rl.auto_named_node", Severity.Warning,
        "A node on an agent's path has a name Godot made up (like @Node2D@3), so its random stream follows its position among its siblings.",
        "Give the node a name of your own in the scene tree, so RL.rng_for() keeps the same stream when the scene changes.");

    static readonly ConditionalWeakTable<GodotRL.Keys.Key, StringName> s_names = new();

    /// <summary>Headless training from a test scene: forwards to <see cref="TrainingLoop.Run"/>.</summary>
    public static TrainResult Train(IVectorEnv env, ITrainerFactory trainer, long? totalSteps,
        IEnumerable<TrainingCallback>? callbacks = null) => TrainingLoop.Run(env, trainer, totalSteps, callbacks);

    /// <summary>Adds reward to the agent of <paramref name="node"/> (<c>Std.Rewards.Unlabeled</c> without a source).</summary>
    public static void AddReward(Node node, float amount, RewardSource? source = null) =>
        CoreOf(node)?.Call(RLContract.Core.AddRewardByName, amount, NameOf(source ?? Std.Rewards.Unlabeled));

    /// <summary>Ends the episode of the agent of <paramref name="node"/> at the end of this step.</summary>
    public static void EndEpisode(Node node, EpisodeResult result = EpisodeResult.None) =>
        CoreOf(node)?.Call(RLContract.Core.EndEpisode, (int)result);

    /// <summary>Ends the episode without a terminal outcome (time limit, reset): the value bootstraps.</summary>
    public static void Interrupt(Node node) => CoreOf(node)?.Call(RLContract.Core.Interrupt);

    /// <summary>A game metric (<c>game/…</c>), tagged with the agent's draw version for the curriculum.</summary>
    public static void Record(Node node, Metric metric, float value) =>
        CoreOf(node)?.Call(RLContract.Core.RecordByName, NameOf(metric), (int)metric.Reduce, (int)metric.Format, metric.Label, value);

    /// <summary>The agent node of <paramref name="node"/> (itself or its nearest agent ancestor); null when none.</summary>
    public static Node? AgentOf(Node node)
    {
        for (Node? cursor = node; cursor is not null; cursor = cursor.GetParent())
        {
            if (cursor.HasMethod(RLContract.Agent.Core)) return cursor;
            if (cursor.HasMeta(RLContract.Meta.AgentOfBody)) return cursor.GetMeta(RLContract.Meta.AgentOfBody).AsGodotObject() as Node;
        }
        return null;
    }

    /// <summary>The <c>RLEnvironment</c> above <paramref name="node"/>; null when none.</summary>
    public static Node? EnvironmentOf(Node node)
    {
        for (Node? cursor = node.GetParent(); cursor is not null; cursor = cursor.GetParent())
            if (cursor.GetScript().AsGodotObject() is Script script && Extends(script, RLContract.Scripts.Environment)) return cursor;
        return null;
    }

    /// <summary>This process's role; <see cref="ProcessRole.None"/> without an Academy.</summary>
    public static ProcessRole Role =>
        Engine.Singleton.HasMeta(RLContract.Meta.Role) ? (ProcessRole)Engine.Singleton.GetMeta(RLContract.Meta.Role).AsInt32() : ProcessRole.None;

    /// <summary>
    /// True in a process that only runs the scene for a learner (a worker or a calibration trial), for example to skip
    /// audio or effects there.
    /// </summary>
    public static bool IsWorker => Role is ProcessRole.Worker or ProcessRole.Calibrate;

    /// <summary>The node's reproducible random stream (<c>node/&lt;path&gt;</c> under the run's seed, see <see cref="StreamKey"/>).</summary>
    public static RandomNumberGenerator RngFor(Node node)
    {
        var generator = new RandomNumberGenerator();
        if (!Engine.Singleton.HasMeta(RLContract.Meta.Seed))
        {
            generator.Randomize();
            return generator;
        }
        var run = SeedSequence.Root(Engine.Singleton.GetMeta(RLContract.Meta.Seed).AsInt64());
        generator.Seed = unchecked((ulong)run.Spawn($"node/{StreamKey(node)}").Seed);
        return generator;
    }

    /// <summary>
    /// The node's path with each engine-made name (<c>@Node2D@12</c>, which differs between processes) replaced by
    /// <c>#&lt;sibling index&gt;</c>, which is the same for the same instantiation order. Warns once when it replaces one.
    /// </summary>
    static string StreamKey(Node node)
    {
        string path = node.GetPath();
        if (!path.Contains('@')) return path;
        var segments = new List<string>();
        for (var cursor = node; cursor is not null; cursor = cursor.GetParent())
        {
            string segment = cursor.Name;
            segments.Add(segment.StartsWith('@') ? $"#{cursor.GetIndex()}" : segment);
        }
        segments.Reverse();
        RLLog.WarnOnce(AutoNamedNode, "A node on this path has an engine-made name; its random stream follows its sibling "
                                      + "index instead. Name the node to keep its stream when the scene changes.", path);
        return "/" + string.Join('/', segments);
    }

    static GodotObject? CoreOf(Node node) => AgentOf(node)?.Call(RLContract.Agent.Core).AsGodotObject();

    static StringName NameOf(GodotRL.Keys.Key key) => s_names.GetValue(key, static k => new StringName(k.Name));

    static bool Extends(Script script, string path)
    {
        for (Script? cursor = script; cursor is not null; cursor = cursor.GetBaseScript())
            if (cursor.ResourcePath == path) return true;
        return false;
    }
}
