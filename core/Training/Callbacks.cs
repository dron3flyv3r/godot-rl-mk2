using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>Where a single-answer contract must have one answer.</summary>
public enum ExclusiveScope : byte { Behavior, Scene }

/// <summary>Marks a single-answer interface: two callbacks or modules answering it is a diagnostic.</summary>
[AttributeUsage(AttributeTargets.Interface)]
public sealed class ExclusiveAttribute(string what, ExclusiveScope scope = ExclusiveScope.Behavior) : Attribute
{
    public string What { get; } = what;
    public ExclusiveScope Scope { get; } = scope;
}

/// <summary>A hook into a session. Override only the hooks you need; others cost nothing.</summary>
public abstract class TrainingCallback
{
    public virtual void OnTrainingStarted(TrainingContext ctx) { }
    /// <summary>The place to change knobs.</summary>
    public virtual void BeforeUpdate(TrainingContext ctx) { }
    public virtual void AfterUpdate(in UpdateInfo update, TrainingContext ctx) { }
    public virtual void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) { }
    public virtual void OnMetrics(MetricFrame frame, TrainingContext ctx) { }
    public virtual void OnProgress(in ProgressReading progress, TrainingContext ctx) { }
    public virtual void OnStageChanged(StageRef stage, TrainingContext ctx) { }
    /// <summary>After a checkpoint file was written (the Academy writes its run state beside it).</summary>
    public virtual void OnCheckpoint(int update, string path, TrainingContext ctx) { }
    /// <summary>About once a second of wall time, never during an update.</summary>
    public virtual void OnPoll(TrainingContext ctx) { }
    /// <summary>
    /// Before the session writes a model file (the run's model, a best model, a stage's completion model, the final
    /// one): add header metadata keys (a curriculum writes its lesson). Starts empty for every file.
    /// </summary>
    public virtual void OnExport(IDictionary<string, string> metadata, TrainingContext ctx) { }
    public virtual void OnFinished(FinishReason why, TrainingContext ctx) { }
}

/// <summary>
/// Callbacks in order, one array per overridden hook; checks exclusive contracts once.
/// <para>A callback that throws: with <see cref="ErrorPolicy.Throw"/> the run ends <see cref="FinishKind.Failed"/>
/// with <see cref="FinishReason.CallbackFailed"/> naming the callback's label; with <see cref="ErrorPolicy.Collect"/>
/// (and in preflight) the problem goes to <see cref="Collected"/> and the dispatch goes on. Problems in
/// <c>OnFinished</c> are logged (or collected), never rethrown.</para>
/// </summary>
public sealed class CallbackList : IEnumerable<TrainingCallback>
{
    public static readonly DiagnosticCode ExclusiveConflict = new("training.exclusive_conflict");

    public CallbackList(ErrorPolicy policy, DiagnosticList? collected = null)
    {
        Policy = policy;
        Collected = collected ?? new DiagnosticList();
    }

    public ErrorPolicy Policy { get; }
    public DiagnosticList Collected { get; }
    readonly List<(TrainingCallback Callback, string Label)> _items = new();
    Entry[][]? _byHook;

    /// <summary>Label: "StopAtReward (RLStopAtReward)"; defaults to the type name.</summary>
    public void Add(TrainingCallback callback, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _items.Add((callback, label ?? callback.GetType().Name));
        _byHook = null;
    }

    /// <summary>
    /// Two callbacks answering one <see cref="ExclusiveAttribute"/> interface is <see cref="ExclusiveConflict"/>. Also
    /// builds the per-hook arrays (the one reflection pass per callback type).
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

/// <summary>One per session, reused across calls; reads through to the session.</summary>
public sealed class TrainingContext
{
    readonly TrainingSession _session;
    ModuleRouter? _localMessages;
    CallbackList.Entry? _current;

    internal TrainingContext(TrainingSession session) => _session = session;

    public string Behavior => _session.Behavior;
    public TrainingClock Clock => _session.Clock;
    /// <summary>The run's step budget; <see cref="long.MaxValue"/> when it has none.</summary>
    public long StepBudget => _session.Options.TotalSteps ?? long.MaxValue;
    public TimeSpan Elapsed => _session.Elapsed;
    public bool IsPreflight => _session.IsPreflight;
    public StageRef Stage => _session.Options.Curriculum?.Stage ?? StageRef.None;
    public int StageCount => _session.Options.Curriculum?.StageCount ?? 0;
    /// <summary>No curriculum, or no stages: always true.</summary>
    public bool IsInFinalStage(StageRef stage) =>
        _session.Options.Curriculum is not { StageCount: > 0 } driver || driver.IsFinalStage(stage);
    /// <summary>The current stage's recent episodes.</summary>
    public EpisodeWindow Episodes => _session.ProgressWindow;
    public ProgressReading? LastProgress => _session.LastProgress;
    public TrainedPolicy Policy => _session.Policy;

    public KnobControl<T> Knob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> =>
        TryKnob(knob) ?? throw DiagnosticException.Of(KnobSet.NotOffered, knob.Name,
            $"{_session.Trainer?.GetType().Name ?? "The trainer"} offers no knob '{knob.Name}'.");

    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => _session.Trainer?.TryKnob(knob);
    public LossGroup? TryLossGroup(LossGroupKey key) => _session.Trainer?.TryLossGroup(key);
    /// <summary>Module traffic across processes (<see cref="SessionOptions.Messages"/>; a local router in one process).</summary>
    public ModuleRouter Messages => _session.Options.Messages ?? (_localMessages ??= new ModuleRouter(ProcessRole.Local));
    /// <summary>The run folder; null when the session writes nothing (an outside logger writes next to the run here).</summary>
    public Session.RunFolder? Folder => IsPreflight ? null : _session.Options.Folder;
    /// <summary>A metric for the next update's frame (no table version: it never feeds a curriculum).</summary>
    public void Record(Metric metric, float value) => _session.Record(metric, value, TableVersion.None);
    /// <summary>Ends the run; <c>By</c> is the calling callback's label.</summary>
    public void Finish(FinishKind kind, string detail = "") =>
        _session.RequestFinish(new FinishReason(kind, detail, _current?.Label, _current?.Callback.GetType().Name));
    public void RequestCheckpoint() => _session.RequestCheckpoint();

    internal bool IsLive => _session.IsActive;
    internal ErrorPolicy Errors => IsPreflight ? ErrorPolicy.Collect : _session.Callbacks.Policy;
    internal void Enter(CallbackList.Entry entry) => _current = entry;
    internal void Leave() => _current = null;

    internal void FailedBy(CallbackList.Entry entry, Diagnostic problem) =>
        _session.Finish(new FinishReason(FinishKind.Failed, problem.ToString(), entry.Label, entry.Callback.GetType().Name));
}
