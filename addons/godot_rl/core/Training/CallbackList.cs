using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;

namespace GodotRL.Training;

/// <summary>
/// The callbacks of one session, in the order they are called.
/// <para>One array per overridden hook. A callback that throws: with <see cref="ErrorPolicy.Throw"/> the run ends <see cref="FinishKind.Failed"/>
/// with <see cref="FinishReason.CallbackFailed"/> naming the callback's label; with <see cref="ErrorPolicy.Collect"/>
/// (and in preflight) the problem goes to <see cref="Collected"/> and the dispatch goes on. Problems in
/// <c>OnFinished</c> are logged (or collected), never rethrown.</para>
/// </summary>
public sealed class CallbackList : IEnumerable<TrainingCallback>
{
    /// <summary>Two parts both want to do a job only one may do.</summary>
    public static readonly DiagnosticCode ExclusiveConflict = new("training.exclusive_conflict", Severity.Error,
        "Two Academy modules both want to do a job only one may do (for example two curricula for one behavior).",
        "Keep one of the two modules for that behavior.");

    /// <summary>An empty list; <paramref name="policy"/> says whether a throwing callback fails the run.</summary>
    public CallbackList(ErrorPolicy policy, DiagnosticList? collected = null)
    {
        Policy = policy;
        Collected = collected ?? new DiagnosticList();
    }

    /// <summary>What happens when a callback throws.</summary>
    public ErrorPolicy Policy { get; }
    /// <summary>The problems gathered instead of failing the run.</summary>
    public DiagnosticList Collected { get; }
    readonly List<(TrainingCallback Callback, string Label)> _items = new();
    Entry[][]? _byHook;

    /// <summary>Adds a callback; <paramref name="label"/> is its name in the run's record.</summary>
    public void Add(TrainingCallback callback, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _items.Add((callback, label ?? callback.Label));
        _byHook = null;
    }

    /// <summary>
    /// Reports two callbacks that want the same exclusive job.
    /// <para><see cref="ExclusiveConflict"/>. Also builds the per-hook arrays (the one reflection pass per callback type).</para>
    /// </summary>
    public void Check(DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var answered = new Dictionary<Type, string>();
        foreach (var (callback, label) in _items)
            foreach (var contract in ExclusiveContractsOf(callback.GetType()))
            {
                if (answered.TryGetValue(contract, out var first))
                    diagnostics.Error(ExclusiveConflict, label,
                        $"{first} and {label} both {contract.GetCustomAttribute<ExclusiveAttribute>()!.What} ({contract.Name}); keep one.");
                else answered[contract] = label;
            }
        _ = Hooked(Hook.TrainingStarted);
    }

    /// <summary>The first callback implementing <typeparamref name="T"/>, or null (a second one is reported by <see cref="Check"/>).</summary>
    internal T? First<T>() where T : class
    {
        foreach (var (callback, _) in _items)
            if (callback is T found) return found;
        return null;
    }

    internal IReadOnlyList<(TrainingCallback Callback, string Label)> Items => _items;

    /// <summary>Enumerates the callbacks in order.</summary>
    public IEnumerator<TrainingCallback> GetEnumerator()
    {
        foreach (var item in _items) yield return item.Callback;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // ---- Dispatch: one loop per hook over the callbacks that override it ----------------------------------------

    internal readonly record struct Entry(TrainingCallback Callback, string Label);

    internal enum Hook { TrainingStarted, BeforeUpdate, AfterUpdate, EpisodeEnded, Metrics, Progress, StageChanged, Checkpoint, Poll, Finished, Export }

    static readonly string[] HookMethods =
    [
        nameof(TrainingCallback.OnTrainingStarted), nameof(TrainingCallback.BeforeUpdate), nameof(TrainingCallback.AfterUpdate),
        nameof(TrainingCallback.OnEpisodeEnded), nameof(TrainingCallback.OnMetrics), nameof(TrainingCallback.OnProgress),
        nameof(TrainingCallback.OnStageChanged), nameof(TrainingCallback.OnCheckpoint), nameof(TrainingCallback.OnPoll),
        nameof(TrainingCallback.OnFinished), nameof(TrainingCallback.OnExport),
    ];

    static readonly ConcurrentDictionary<Type, bool[]> OverridesByType = new();
    static readonly ConcurrentDictionary<Type, Type[]> ExclusiveByType = new();

    Entry[] Hooked(Hook hook)
    {
        if (_byHook is null)
        {
            var lists = new List<Entry>[HookMethods.Length];
            for (int h = 0; h < lists.Length; h++) lists[h] = new();
            foreach (var (callback, label) in _items)
            {
                var overrides = OverridesByType.GetOrAdd(callback.GetType(), OverridesOf);
                for (int h = 0; h < overrides.Length; h++)
                    if (overrides[h]) lists[h].Add(new Entry(callback, label));
            }
            _byHook = Array.ConvertAll(lists, l => l.ToArray());
        }
        return _byHook[(int)hook];
    }

    /// <summary>How many callbacks a hook's dispatch calls.</summary>
    internal int Listening(Hook hook) => Hooked(hook).Length;

    static bool[] OverridesOf(Type type)
    {
        var overrides = new bool[HookMethods.Length];
        for (int h = 0; h < HookMethods.Length; h++)
        {
            var method = type.GetMethod(HookMethods[h], BindingFlags.Public | BindingFlags.Instance);
            overrides[h] = method is not null && method.DeclaringType != typeof(TrainingCallback);
        }
        return overrides;
    }

    static Type[] ExclusiveContractsOf(Type type) => ExclusiveByType.GetOrAdd(type, t =>
        Array.FindAll(t.GetInterfaces(), i => i.IsDefined(typeof(ExclusiveAttribute))));

    internal void TrainingStarted(TrainingContext ctx)
    {
        var items = Hooked(Hook.TrainingStarted);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnTrainingStarted(ctx); }
            catch (Exception e) { Fail(Hook.TrainingStarted, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void BeforeUpdate(TrainingContext ctx)
    {
        var items = Hooked(Hook.BeforeUpdate);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.BeforeUpdate(ctx); }
            catch (Exception e) { Fail(Hook.BeforeUpdate, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        var items = Hooked(Hook.AfterUpdate);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.AfterUpdate(update, ctx); }
            catch (Exception e) { Fail(Hook.AfterUpdate, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void EpisodeEnded(in EpisodeSummary episode, TrainingContext ctx)
    {
        var items = Hooked(Hook.EpisodeEnded);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnEpisodeEnded(episode, ctx); }
            catch (Exception e) { Fail(Hook.EpisodeEnded, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void Metrics(MetricFrame frame, TrainingContext ctx)
    {
        var items = Hooked(Hook.Metrics);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnMetrics(frame, ctx); }
            catch (Exception e) { Fail(Hook.Metrics, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void Progress(in ProgressReading progress, TrainingContext ctx)
    {
        var items = Hooked(Hook.Progress);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnProgress(progress, ctx); }
            catch (Exception e) { Fail(Hook.Progress, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void StageChanged(StageRef stage, TrainingContext ctx)
    {
        var items = Hooked(Hook.StageChanged);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnStageChanged(stage, ctx); }
            catch (Exception e) { Fail(Hook.StageChanged, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void Checkpoint(int update, string path, TrainingContext ctx)
    {
        var items = Hooked(Hook.Checkpoint);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnCheckpoint(update, path, ctx); }
            catch (Exception e) { Fail(Hook.Checkpoint, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    internal void Poll(TrainingContext ctx)
    {
        var items = Hooked(Hook.Poll);
        for (int i = 0; i < items.Length && ctx.IsLive; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnPoll(ctx); }
            catch (Exception e) { Fail(Hook.Poll, items[i], e, ctx); }
            finally { ctx.Leave(); }
        }
    }

    /// <summary>Every callback hears the finish, whatever the others do.</summary>
    internal void Finished(FinishReason why, TrainingContext ctx)
    {
        var items = Hooked(Hook.Finished);
        for (int i = 0; i < items.Length; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnFinished(why, ctx); }
            catch (Exception e)
            {
                var problem = Problem(Hook.Finished, items[i], e);
                if (ctx.Errors == ErrorPolicy.Collect) Collected.Add(problem);
                else RLLog.Report(problem);
            }
            finally { ctx.Leave(); }
        }
    }

    /// <summary>Every callback adds its keys; a problem is logged (or collected), never ends the run mid-write.</summary>
    internal void Export(IDictionary<string, string> metadata, TrainingContext ctx)
    {
        var items = Hooked(Hook.Export);
        for (int i = 0; i < items.Length; i++)
        {
            ctx.Enter(items[i]);
            try { items[i].Callback.OnExport(metadata, ctx); }
            catch (Exception e)
            {
                var problem = Problem(Hook.Export, items[i], e);
                if (ctx.Errors == ErrorPolicy.Collect) Collected.Add(problem);
                else RLLog.Report(problem);
            }
            finally { ctx.Leave(); }
        }
    }

    void Fail(Hook hook, Entry entry, Exception e, TrainingContext ctx)
    {
        var problem = Problem(hook, entry, e);
        if (ctx.Errors == ErrorPolicy.Collect)
        {
            Collected.Add(problem);
            return;
        }
        RLLog.Report(problem);
        ctx.FailedBy(entry, problem);
    }

    static Diagnostic Problem(Hook hook, Entry entry, Exception e) =>
        new(Severity.Error, FinishReason.CallbackFailed, entry.Label, $"{HookMethods[(int)hook]} threw {e.GetType().Name}: {e.Message}");
}
