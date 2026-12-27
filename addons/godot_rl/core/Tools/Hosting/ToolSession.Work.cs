using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public sealed partial class ToolSession
{
    const string CancelledReason = "Cancelled.";

    /// <summary>The background task; null when nothing is wanted.</summary>
    Task? _work;
    ToolCall? _current;
    bool _closed;
    /// <summary>The user cancelled: nothing starts before the next change.</summary>
    bool _paused;

    bool _inputsChanged;
    bool _lookWanted;
    /// <summary>A look found that followed inputs grew, or that a missing input is there now.</summary>
    InputPlan? _refresh;
    /// <summary>What is shown is not of the inputs and options as they are now; true until a run ends that was not cancelled.</summary>
    bool _runWanted;
    ToolActionEntry? _action;

    /// <summary>The last look at the subject, for the pickers; <see cref="_loadedPlan"/> is the one the tool was loaded from.</summary>
    InputPlan? _plan;
    InputPlan? _loadedPlan;
    /// <summary>Whether <see cref="_plan"/> was made from the choices as they are now.</summary>
    bool _planIsCurrent;
    bool _inputMissing;
    long _lookedAt;
    /// <summary>Kept until the next set is loaded, so inputs that stay the same are not loaded again.</summary>
    IReadOnlyList<IReadOnlyList<LoadedInput>> _loaded = [];
    OpenTool? _open;
    int _openings;
    IReadOnlyDictionary<string, IReadOnlyList<ToolCandidate>> _optionCandidates = new Dictionary<string, IReadOnlyList<ToolCandidate>>();
    IReadOnlyDictionary<string, OptionSetting> _settings = new Dictionary<string, OptionSetting>();
    IReadOnlyList<Diagnostic> _refusedOptions = [];
    /// <summary>The names of the options the tool last left out of its page; null until it said so, when it does.</summary>
    IReadOnlySet<string>? _leftOut;
    /// <summary>What went wrong in the last action: shown until the next one, also when the tool ran again since.</summary>
    IReadOnlyList<Diagnostic> _actionProblems = [];

    /// <summary>Changes the state for what <paramref name="call"/> shows; ignored when it is cancelled or over.</summary>
    internal void Update(ToolCall call, Func<ToolState, ToolState> change)
    {
        lock (_gate)
            if (IsCurrent(call)) Publish(change(_state));
    }

    bool IsBusy => _state.Phase is ToolPhase.Loading or ToolPhase.Running or ToolPhase.Acting;

    bool HasChangesToTakeIn => _inputsChanged || (_runWanted && _state.Phase != ToolPhase.Unavailable);

    bool IsCurrent(ToolCall call) => !_closed && _current == call && !call.IsCancelled;

    void Publish(ToolState next) => _state = next with { Version = _state.Version + 1 };

    void OpenAgain()
    {
        _inputsChanged = true;
        _planIsCurrent = false;
        Wake();
    }

    void Wake()
    {
        _paused = false;
        _work ??= Task.Run(Work);
    }

    void LetGo()
    {
        _open = null;
        _loaded = [];
        _refresh = null;
        _action = null;
    }

    async Task Work()
    {
        var step = Next();
        while (step is var (call, work))
        {
            Exception? thrown = null;
            try { await work(call); }
            catch (Exception e) { thrown = e; }
            var forgotten = thrown is null && !call.IsCancelled ? call.Forgotten() : [];
            await call.End();
            var failure = thrown is null || call.IsCancelled ? null : ToolFailure.Of(thrown, Kind);
            step = NextAfter(call, failure, forgotten);
        }
    }

    /// <summary>In one go, so no other thread sees a call that is over in a phase that says it runs.</summary>
    ToolStep? NextAfter(ToolCall call, ToolFailure? failure, IReadOnlyList<Diagnostic> forgotten)
    {
        lock (_gate)
        {
            Ended(call, failure, forgotten);
            return Next();
        }
    }

    sealed record ToolStep(ToolCall Call, Func<ToolCall, Task> Work);

    ToolStep? Next()
    {
        lock (_gate)
        {
            var next = _closed || _paused ? null : Wanted();
            _current = next?.Call;
            if (next is null)
            {
                if (!_closed && (IsBusy || (_paused && HasChangesToTakeIn)))
                    Publish(_state with { Phase = ToolPhase.Done, Reason = _paused ? CancelledReason : "" });
                _work = null;
            }
            return next;
        }
    }

    ToolStep? Wanted()
    {
        bool toolWanted = _runWanted || _action is not null;
        if (_inputsChanged || (_open is null && toolWanted)) return BeginOpen();
        if (_refresh is { } plan) return BeginRefresh(plan);
        if (_lookWanted) return BeginLook();
        if (!toolWanted || _open is not { } open) return null;
        if (!open.Availability.IsReady)
        {
            _runWanted = false;
            _action = null;
            return null;
        }
        if (!open.IsPrepared) return BeginPrepare(open);
        return _action is { } action ? BeginAction(open, action) : BeginRun(open);
    }

    ToolStep BeginOpen()
    {
        _inputsChanged = false;
        _lookWanted = false;
        _refresh = null;
        _open = null;
        _loadedPlan = null;
        Start(ToolPhase.Loading);
        return new ToolStep(new ToolCall(this, ToolCallKind.Open), Open);
    }

    ToolStep BeginRefresh(InputPlan plan)
    {
        _refresh = null;
        return new ToolStep(new ToolCall(this, ToolCallKind.Open), call => Refresh(call, plan));
    }

    ToolStep BeginLook()
    {
        _lookWanted = false;
        _lookedAt = _options.Clock.GetTimestamp();
        return new ToolStep(new ToolCall(this, ToolCallKind.Look), Look);
    }

    ToolStep BeginPrepare(OpenTool open)
    {
        Start(ToolPhase.Running);
        return new ToolStep(new ToolCall(this, ToolCallKind.Prepare), async call =>
        {
            await open.Prepare(call);
            if (call.IsCancelled) return;
            open.Arrange();
            open.IsPrepared = true;
            lock (_gate)
                if (IsCurrent(call)) TakeArrangement(open);
        });
    }

    ToolStep BeginRun(OpenTool open)
    {
        Start(ToolPhase.Running);
        return new ToolStep(new ToolCall(this, ToolCallKind.Run), async call =>
        {
            if (!ApplyOptions(call, open)) return;
            await open.Run(call);
            call.IsRunToEnd = true;
        });
    }

    ToolStep BeginAction(OpenTool open, ToolActionEntry action)
    {
        _action = null;
        _actionProblems = [];
        Start(ToolPhase.Acting);
        Publish(_state with { ActionShown = null });
        return new ToolStep(new ToolCall(this, ToolCallKind.Action), async call =>
        {
            if (ApplyOptions(call, open)) await open.Press(action, call);
        });
    }

    void Start(ToolPhase phase) =>
        Publish(_state with { Phase = phase, Reason = "", MissingInput = null, Fraction = 0, ProgressText = "", Problems = CurrentProblems() });

    async Task Open(ToolCall call)
    {
        lock (_gate) _lookedAt = _options.Clock.GetTimestamp();
        var plan = PlanInputs();
        var missing = plan.Missing();
        lock (_gate)
        {
            if (!IsCurrent(call)) return;
            _plan = plan;
            _planIsCurrent = true;
            _inputMissing = missing is not null;
            if (missing is not null)
            {
                _loaded = [];
                _runWanted = false;
                _action = null;
                BecomeUnavailable(missing.Reason, missing.Entry);
                Publish(_state with { Inputs = null });
                return;
            }
        }
        Take(call, plan, await plan.Load(call.Cancellation));
    }

    /// <summary>
    /// Loads what grew. A file that is just being written may not load: the tool stays as it was, and a later look tries again. A tool
    /// that waited for a missing input has nothing to stay with, so it says why the input does not load.
    /// </summary>
    async Task Refresh(ToolCall call, InputPlan plan)
    {
        bool hasTool;
        ToolInputs? grownFrom;
        lock (_gate)
        {
            hasTool = !_inputMissing;
            grownFrom = _state.Inputs;
        }
        IReadOnlyList<IReadOnlyList<LoadedInput>> loaded;
        try { loaded = await plan.Load(call.Cancellation); }
        catch (Exception) when (hasTool) { return; }
        Take(call, plan, loaded, grownFrom);
    }

    /// <summary>Makes the tool object for the loaded inputs the session's. <paramref name="grownFrom"/>: the inputs these are a later state of.</summary>
    void Take(ToolCall call, InputPlan plan, IReadOnlyList<IReadOnlyList<LoadedInput>> loaded, ToolInputs? grownFrom = null)
    {
        lock (_gate)
        {
            if (!IsCurrent(call)) return;
            _loaded = loaded;
            _loadedPlan = plan;
            _inputMissing = false;
            _open = null;
        }
        var open = OpenWith(call, loaded);
        if (open.Availability.IsReady) FitOptions(call, open);
        lock (_gate)
        {
            if (!IsCurrent(call)) return;
            _open = open;
            _optionCandidates = open.OptionCandidates;
            if (open.Availability.Reason is { } reason)
            {
                BecomeUnavailable(reason);
                Publish(_state with { Inputs = null });
                return;
            }
            Publish(_state with { Inputs = open.InputsOf(grownFrom?.Opening ?? ++_openings) });
            _runWanted = true;
        }
    }

    OpenTool OpenWith(ToolCall call, IReadOnlyList<IReadOnlyList<LoadedInput>> loaded)
    {
        var reports = new InputReports(loaded.SelectMany(values => values).Select(input => input.Diagnostics));
        try { return new OpenTool(Kind.Schema, loaded, reports); }
        catch
        {
            call.OpeningReports = reports.TakeNew();
            throw;
        }
    }

    Task Look(ToolCall call)
    {
        InputPlan plan;
        bool isComplete;
        try
        {
            plan = PlanInputs();
            isComplete = plan.Missing() is null;
        }
        catch (Exception) { return Task.CompletedTask; }
        lock (_gate)
        {
            if (!IsCurrent(call)) return Task.CompletedTask;
            bool offersOthers = !Offers(plan).SequenceEqual(Offers(_plan));
            _plan = plan;
            _planIsCurrent = true;
            if (offersOthers) Publish(_state);
            if (isComplete && (_inputMissing || plan.HasGrownSince(_loadedPlan))) _refresh = plan;
        }
        return Task.CompletedTask;
    }

    InputPlan PlanInputs()
    {
        Dictionary<string, IReadOnlyList<string>> choices;
        lock (_gate) choices = new(_choices);
        return InputPlan.Of(Kind, _subject, choices);
    }

    static IEnumerable<(string, ToolCandidate)> Offers(InputPlan? plan) =>
        plan?.Inputs.SelectMany(input => input.Offered.Select(candidate => (input.Entry.Name, candidate))) ?? [];

    void TakeArrangement(OpenTool open)
    {
        _leftOut = open.LeftOut;
        Publish(_state);
    }

    /// <summary>Sets the tool's option properties; false when the call is out of date or an option has no value.</summary>
    bool ApplyOptions(ToolCall call, OpenTool open)
    {
        if (FitOptions(call, open) is not { } options) return false;
        if (options.MissingReason(open.LeftOut) is { } reason)
        {
            lock (_gate)
                if (IsCurrent(call)) BecomeUnavailable(reason);
            return false;
        }
        open.SetOptions(options);
        return true;
    }

    /// <summary>Settles the asked values against the loaded inputs; null when the call is out of date.</summary>
    OptionSet? FitOptions(ToolCall call, OpenTool open)
    {
        Dictionary<string, OptionEdit> edits;
        IReadOnlyDictionary<string, OptionSetting> before;
        lock (_gate)
        {
            edits = new(_edits);
            before = _settings;
        }
        var options = open.Fit(edits, before);
        lock (_gate)
        {
            if (!IsCurrent(call)) return null;
            foreach (var (name, edit) in edits)
                if (ReferenceEquals(_edits.GetValueOrDefault(name), edit)) _edits.Remove(name);
            _settings = options.Settings.ToDictionary(setting => setting.Entry.Name);
            if (edits.Count > 0) _refusedOptions = options.Refused;
            Publish(_state with { Problems = CurrentProblems(open) });
        }
        return options;
    }

    void Ended(ToolCall call, ToolFailure? failure, IReadOnlyList<Diagnostic> forgotten)
    {
        if (_closed) return;
        bool isAction = call.Kind == ToolCallKind.Action;
        var reported = _open?.TakeReports(call.Kind, forgotten) ?? [];
        if (isAction) _actionProblems = reported;
        if (call.Kind == ToolCallKind.Run) _runWanted = call.IsCancelled;
        if (call.IsCancelled)
        {
            _runWanted |= isAction;
            if (call.Kind == ToolCallKind.Prepare) _open = null;
        }
        else if (failure is not null) Fail(call, failure);
        else if (isAction) _runWanted |= _state.Phase == ToolPhase.Acting;
        else if (call.Kind == ToolCallKind.Run && _state.Phase == ToolPhase.Running) Publish(_state with { Phase = ToolPhase.Done, Problems = CurrentProblems() });
    }

    /// <summary>
    /// A failed action does not run the tool again by itself, so its reason stays to be read; a run that was wanted before it still comes.
    /// </summary>
    void Fail(ToolCall call, ToolFailure failure)
    {
        var problems = CurrentProblems().Union(call.OpeningReports).Union(failure.Problems).ToArray();
        if (call.Kind == ToolCallKind.Action) _actionProblems = _actionProblems.Union(failure.Problems).ToArray();
        else _action = null;
        if (call.Kind is ToolCallKind.Open or ToolCallKind.Prepare)
        {
            _open = null;
            _runWanted = false;
            Publish(_state with { Shown = null, Inputs = null });
        }
        Publish(_state with { Phase = ToolPhase.Failed, Reason = failure.Reason, Problems = problems });
    }

    void BecomeUnavailable(string reason, ToolInputEntry? missing = null) =>
        Publish(_state with { Phase = ToolPhase.Unavailable, Reason = reason, MissingInput = missing, Shown = null, Problems = CurrentProblems() });

    IReadOnlyList<Diagnostic> CurrentProblems(OpenTool? open = null) =>
        [.. (open ?? _open)?.Problems ?? [], .. _refusedOptions, .. _actionProblems];
}
