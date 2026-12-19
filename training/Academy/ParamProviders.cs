using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// The run's per-episode draws: one provider per behavior (from the setups covering it), behind a single
/// dispatching Callable in Engine meta (<c>RLContract.Meta.ParamProvider</c>) that GDScript agents call after their
/// environment reset. An agent whose behavior no provider covers draws <see cref="ParamDraw.None"/>.
/// <para>A provider draws where the scene runs, so on a learner a provider of a module placed only where training
/// happens is <see cref="NotWhereSceneRuns"/>: the workers, which play every training episode, would draw nothing.</para>
/// </summary>
internal sealed class ParamProviders
{
    public static readonly DiagnosticCode NotWhereSceneRuns = new("multiprocess.provider_not_on_workers", Severity.Warning,
        "An Academy module draws episode parameters, but it runs only where training happens, so the workers' episodes draw none.",
        "Override the module's Placement with Everywhere (decide where training happens, draw where the scene runs) or Scene, and publish what it decides as a synced value.");

    readonly IReadOnlyList<ModuleRun> _modules;
    readonly DiagnosticList _diagnostics;
    readonly Dictionary<string, ParamProvider?> _byBehavior = new();
    Callable _installed;

    public ParamProviders(IReadOnlyList<ModuleRun> modules, DiagnosticList diagnostics)
    {
        _modules = modules;
        _diagnostics = diagnostics;
    }

    /// <summary>Whether any module registered a provider.</summary>
    public bool Any
    {
        get
        {
            foreach (var run in _modules)
                if (run.Setup.ParamProvider is not null) return true;
            return false;
        }
    }

    /// <summary>Puts the dispatching Callable in Engine meta when any provider exists, and checks where each one draws.</summary>
    public void Install()
    {
        if (!Any) return;
        CheckPlacement();
        _installed = Callable.From<Node, Node?, Godot.Collections.Dictionary>(Draw);
        Engine.Singleton.SetMeta(RLContract.Meta.ParamProvider, _installed);
    }

    void CheckPlacement()
    {
        foreach (var (module, setup) in _modules)
            if (setup.ParamProvider is not null && setup.Role == ProcessRole.Learner
                && module.Placement.PresenceIn(ProcessRole.Worker, SceneDrive.Collect) == ModulePresence.Absent)
                _diagnostics.Warn(NotWhereSceneRuns, module.Name,
                    $"{module.Name} draws episode parameters but is placed {module.Placement}, so it does not run on the workers and their episodes draw none.");
    }

    /// <summary>Removes the Callable, only when the slot still holds this run's.</summary>
    public void Remove()
    {
        if (!Engine.Singleton.HasMeta(RLContract.Meta.ParamProvider)) return;
        if (Engine.Singleton.GetMeta(RLContract.Meta.ParamProvider).AsCallable().Equals(_installed))
            Engine.Singleton.RemoveMeta(RLContract.Meta.ParamProvider);
    }

    /// <summary>
    /// One episode's draw for the agent node <paramref name="agent"/> under <paramref name="environment"/> (null outside
    /// an arena), under <c>RLContract.ParamDraw</c> keys.
    /// </summary>
    public Godot.Collections.Dictionary Draw(Node agent, Node? environment)
    {
        var values = new Godot.Collections.Dictionary();
        var draw = BehaviorOf(agent) is { } behavior && ProviderOf(behavior) is { } provider
            ? provider(agent, ResetOf(agent, environment), values)
            : ParamDraw.None;
        return new Godot.Collections.Dictionary
        {
            [RLContract.ParamDraw.Stage] = draw.Stage.Index,
            [RLContract.ParamDraw.TableVersion] = draw.Version.ToWire(),
            [RLContract.ParamDraw.Label] = draw.Label,
            [RLContract.ParamDraw.Revisit] = draw.Revisit,
            [RLContract.ParamDraw.Values] = values,
        };
    }

    /// <summary>The provider for the behavior named <paramref name="behavior"/> (a behavior's identity is its name).</summary>
    ParamProvider? ProviderOf(string behavior)
    {
        if (_byBehavior.TryGetValue(behavior, out var known)) return known;
        ParamProvider? provider = null;
        string? by = null;
        foreach (var (module, setup) in _modules)
        {
            if (setup.ParamProvider is null || !setup.Covers(behavior)) continue;
            if (provider is null)
            {
                provider = setup.ParamProvider;
                by = module.Name;
            }
            else
            {
                var problem = new Diagnostic(Severity.Error, CallbackList.ExclusiveConflict, module.Name,
                    $"Both {by} and {module.Name} draw episode parameters for behavior '{behavior}'; keep one of them.");
                _diagnostics.Add(problem);
                RLLog.Report(problem);
            }
        }
        return _byBehavior[behavior] = provider;
    }

    static ArenaReset ResetOf(Node agent, Node? environment)
    {
        if (environment is not null)
            return new ArenaReset(environment.GetInstanceId(), environment.Call(RLContract.Arena.ResetIndex).AsInt64());
        var core = agent.HasMethod(RLContract.Agent.Core) ? agent.Call(RLContract.Agent.Core).AsGodotObject() : null;
        return new ArenaReset(agent.GetInstanceId(), core?.Call(RLContract.Core.EpisodeCount).AsInt64() ?? 0);
    }

    static string? BehaviorOf(Node agent)
    {
        if (!agent.HasMethod(RLContract.Agent.Core)) return null;
        var core = agent.Call(RLContract.Agent.Core).AsGodotObject();
        return core?.Call(RLContract.Core.Behavior).AsGodotObject() is Resource behavior ? new BehaviorRef(behavior).Name : null;
    }
}
