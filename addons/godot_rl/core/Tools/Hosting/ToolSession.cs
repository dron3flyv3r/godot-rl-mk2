using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>
/// One open tool: loads its inputs, runs it, runs it again after changes, one call at a time. No Godot: the editor's page, a test and a
/// script use it alike. The methods return at once; the work happens on a background task. It keeps no timer and no thread of its own.
/// </summary>
/// <remarks>
/// The methods here only note what is wanted and cancel what is out of date, under the lock. The other half of the class does the work,
/// on one task that ends when nothing is wanted. The tool's and the kinds' code never runs under the lock.
/// </remarks>
public sealed partial class ToolSession : IDisposable
{
    static readonly JsonElement NullValue = JsonSerializer.SerializeToElement<string?>(null);

    readonly Lock _gate = new();
    readonly ToolSubject _subject;
    readonly ToolSessionOptions _options;
    readonly Dictionary<string, IReadOnlyList<string>> _choices = [];
    readonly Dictionary<string, OptionEdit> _edits = [];
    volatile ToolState _state = new(0, ToolPhase.Loading);

    /// <summary>Opens the tool: it starts to load and run.</summary>
    public ToolSession(RLToolKind kind, ToolSubject subject, ToolSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(subject);
        Kind = kind;
        _subject = subject;
        _options = options ?? new ToolSessionOptions();
        foreach (var input in kind.Schema.Inputs)
            if (_options.Saved.TryGetValue(input.Name, out var saved) && KeysIn(saved) is { } keys) _choices[input.Name] = keys;
        foreach (var option in kind.Schema.Options)
            if (_options.Saved.TryGetValue(option.Name, out var saved)) _edits[option.Name] = new OptionEdit(saved.Clone(), FromUser: false);
        lock (_gate) OpenAgain();
    }

    public RLToolKind Kind { get; }
    internal string ProjectFolder => _options.ProjectFolder ?? Environment.CurrentDirectory;
    public ToolState State => _state;

    /// <summary>What can be chosen, as of the last look at the subject; empty until the first one.</summary>
    public IReadOnlyList<ToolCandidate> InputCandidates(ToolInputEntry input)
    {
        lock (_gate) return PlannedOf(input)?.Offered ?? [];
    }

    /// <summary>The keys in use: the chosen ones, or what the tool took by itself.</summary>
    public IReadOnlyList<string> ChosenInputs(ToolInputEntry input)
    {
        lock (_gate)
            return _planIsCurrent && PlannedOf(input) is { } planned
                ? planned.Chosen.Select(candidate => candidate.Key).ToArray()
                : _choices.GetValueOrDefault(input.Name, []);
    }

    /// <summary>
    /// Loads the tool again with these, also when they are the ones it has. None is a choice for an optional input. An action that was
    /// pressed but has not started is forgotten: it was meant for the inputs before.
    /// </summary>
    public void ChooseInputs(ToolInputEntry input, IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(input);
        var chosen = keys.ToArray();
        lock (_gate)
        {
            if (_closed) return;
            _choices[input.Name] = chosen;
            _action = null;
            if (_current is { Kind: not ToolCallKind.Action }) _current.Cancel();
            OpenAgain();
        }
    }

    /// <summary>What can be chosen for the loaded inputs; empty until they are.</summary>
    public IReadOnlyList<ToolCandidate> OptionCandidates(ToolOptionEntry option)
    {
        lock (_gate) return _optionCandidates.GetValueOrDefault(option.Name, []);
    }

    /// <summary>
    /// Whether the page shows the option for these inputs. A tool that arranges its options shows none until it has, so that none
    /// comes and goes; while other inputs load, what it said last stays.
    /// </summary>
    public bool IsOnPage(ToolOptionEntry option)
    {
        ArgumentNullException.ThrowIfNull(option);
        if (option.Attribute.Hidden || option.Kind.Control == ToolOptionControl.None) return false;
        lock (_gate) return _leftOut is { } leftOut ? !leftOut.Contains(option.Name) : !Kind.Schema.ArrangesOptions;
    }

    /// <summary>The value last asked for, else the one in use; null until the tool is loaded for the first time.</summary>
    public JsonElement? OptionValue(ToolOptionEntry option)
    {
        lock (_gate)
            return _edits.TryGetValue(option.Name, out var edit) ? edit.Value : _settings.TryGetValue(option.Name, out var setting) ? setting.Json : null;
    }

    /// <summary>
    /// <see cref="OptionValue"/> as the tool's property would hold it, for own views. While a value is asked for that does not fit, the one
    /// in use; null when there is none.
    /// </summary>
    public object? OptionSetting(ToolOptionEntry option)
    {
        ArgumentNullException.ThrowIfNull(option);
        OptionEdit? edit;
        object? inUse;
        lock (_gate)
        {
            edit = _edits.GetValueOrDefault(option.Name);
            inUse = _settings.GetValueOrDefault(option.Name)?.Value;
        }
        return edit is not null && _state.Inputs is { } inputs && ToolOptionCheck.TryRead(option, edit.Value, inputs.Loaded, new DiagnosticList(), out object? asked)
            ? asked : inUse;
    }

    /// <summary>
    /// For <see cref="ToolSessionOptions.Saved"/> of a later session: the inputs the user chose and the value of every option. An input the
    /// tool took by itself is left out, so it is taken anew then.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement> Saved()
    {
        lock (_gate)
        {
            var saved = _choices.ToDictionary(choice => choice.Key, choice => JsonSerializer.SerializeToElement(choice.Value));
            foreach (var option in Kind.Schema.Options)
                if (OptionValue(option) is { } value) saved[option.Name] = value;
            return saved;
        }
    }

    public void SetOption(ToolOptionEntry option, JsonElement value)
    {
        ArgumentNullException.ThrowIfNull(option);
        var asked = value.Clone();
        lock (_gate)
        {
            if (_closed || (OptionValue(option) is { } now && JsonElement.DeepEquals(now, asked))) return;
            _edits[option.Name] = new OptionEdit(asked, FromUser: true);
            if (_current is { Kind: ToolCallKind.Run }) _current.Cancel();
            _runWanted = true;
            Wake();
        }
    }

    /// <summary>For own views and picks, which hold the value itself. A number of another type is converted, or refused when that would change it.</summary>
    /// <exception cref="ArgumentException">The option cannot hold a value of this type.</exception>
    public void SetOption(ToolOptionEntry option, object? value)
    {
        ArgumentNullException.ThrowIfNull(option);
        SetOption(option, value switch { null => NullValue, JsonElement json => json, _ => option.Kind.WriteValue(OptionNumber.ToOwnType(option, value)) });
    }

    /// <summary>Starts an action once the tool is loaded and nothing else runs. Does nothing while one runs or the tool is unavailable.</summary>
    public void Press(ToolActionEntry action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            if (_closed || _action is not null || _current is { Kind: ToolCallKind.Action }) return;
            _action = action;
            if (_current is { Kind: ToolCallKind.Run }) _current.Cancel();
            Wake();
        }
    }

    /// <summary>
    /// Stops the running action, after which the tool runs again; or stops loading and running until the next change. A look for growth
    /// goes on: the user does not see it, and following must not end without a word.
    /// </summary>
    public void Cancel()
    {
        lock (_gate)
        {
            if (_closed || _work is null) return;
            _action = null;
            if (_current is { Kind: ToolCallKind.Action }) _current.Cancel();
            else if (IsBusy || HasChangesToTakeIn)
            {
                _current?.Cancel();
                _paused = true;
            }
        }
    }

    /// <summary>Looks for growth of followed inputs, at most once per <see cref="ToolSessionOptions.FollowInterval"/>; the owner calls it often.</summary>
    public void Poll()
    {
        lock (_gate)
        {
            if (_closed || _paused || _work is not null || _options.Clock.GetElapsedTime(_lookedAt) < _options.FollowInterval) return;
            _lookWanted = true;
            Wake();
        }
    }

    /// <summary>Ends when nothing is running or wanted: for a script or a test, which has no page to look at <see cref="State"/> again and again.</summary>
    public async Task WhenIdle()
    {
        while (_work is { } work) await work.ConfigureAwait(false);
    }

    /// <summary>
    /// Cancels and waits; false when the tool did not end in time (its code still runs and keeps the assemblies loaded). The state loses
    /// its results, which may hold the tool, and does not change after that.
    /// </summary>
    public bool Close(TimeSpan patience)
    {
        Task? work;
        lock (_gate)
        {
            if (!_closed)
            {
                var phase = _state.Phase is ToolPhase.Unavailable or ToolPhase.Failed ? _state.Phase : ToolPhase.Done;
                Publish(_state with { Phase = phase, Inputs = null, Shown = null, ActionShown = null });
                _closed = true;
                _current?.Cancel();
                LetGo();
            }
            work = _work;
        }
        return work is null || work.Wait(patience);
    }

    public void Dispose() => Close(TimeSpan.Zero);

    PlannedInput? PlannedOf(ToolInputEntry input) => _plan?.Inputs.FirstOrDefault(planned => planned.Entry.Name == input.Name);

    static IReadOnlyList<string>? KeysIn(JsonElement saved) => saved.ValueKind switch
    {
        JsonValueKind.String => [saved.GetString()!],
        JsonValueKind.Array => saved.EnumerateArray().Where(key => key.ValueKind == JsonValueKind.String).Select(key => key.GetString()!).ToArray(),
        _ => null,
    };
}
