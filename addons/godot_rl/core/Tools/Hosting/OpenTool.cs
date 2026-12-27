using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>A tool object with one set of inputs. Other inputs get another object, so nothing the tool kept in fields can be out of date.</summary>
sealed class OpenTool
{
    static readonly JsonElement Null = JsonSerializer.SerializeToElement<string?>(null);

    readonly ToolSchema _schema;
    readonly object[] _inputs;
    readonly Dictionary<string, object?> _defaults;
    readonly InputReports _reports;
    IReadOnlyList<Diagnostic> _loadProblems;
    IReadOnlyList<Diagnostic> _prepareProblems = [], _runProblems = [];

    public OpenTool(ToolSchema schema, IReadOnlyList<IReadOnlyList<LoadedInput>> loaded, InputReports reports)
    {
        _schema = schema;
        _inputs = loaded.SelectMany(values => values).Select(input => input.Value).ToArray();
        _reports = reports;
        Tool = (RLTool)Activator.CreateInstance(schema.ToolType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DoNotWrapExceptions, null, null, null)!;
        _defaults = schema.Options.ToDictionary(option => option.Name, option => option.Property.GetValue(Tool));
        foreach (var (entry, values) in schema.Inputs.Zip(loaded)) Set(entry.Property, InputValue(entry, values));
        Availability = Tool.Check();
        OptionCandidates = Availability.IsReady
            ? schema.Options.Where(option => option.Kind.Control == ToolOptionControl.Choice)
                .ToDictionary(option => option.Name, option => option.Kind.CandidatesOf(ContextOf(option)))
            : [];
        var badDefaults = Availability.IsReady ? TakeOutBadDefaults() : [];
        _loadProblems = [.. _reports.TakeNew(), .. badDefaults];
    }

    public RLTool Tool { get; }
    public Availability Availability { get; }
    /// <summary>What opening the tool (loading, checking, reading what can be chosen), preparing and the last run reported.</summary>
    public IReadOnlyList<Diagnostic> Problems => [.. _loadProblems, .. _prepareProblems, .. _runProblems];
    public IReadOnlyDictionary<string, IReadOnlyList<ToolCandidate>> OptionCandidates { get; }
    public bool IsPrepared { get; set; }
    /// <summary>The names of the options the tool left out of its page; none before <see cref="Arrange"/>.</summary>
    public IReadOnlySet<string> LeftOut { get; private set; } = new HashSet<string>();

    /// <summary>For each option the first that fits: the edit, the value it had, the class's default, the first candidate.</summary>
    public OptionSet Fit(IReadOnlyDictionary<string, OptionEdit> edits, IReadOnlyDictionary<string, OptionSetting> before)
    {
        var refused = new DiagnosticList();
        var settings = new List<OptionSetting>();
        foreach (var option in _schema.Options)
        {
            object? value;
            if (edits.TryGetValue(option.Name, out var edit))
            {
                if (ToolOptionCheck.TryRead(option, edit.Value, _inputs, edit.FromUser ? refused : new DiagnosticList(), out value))
                {
                    settings.Add(Setting(option, value));
                    continue;
                }
            }
            settings.Add(Setting(option, before.TryGetValue(option.Name, out var had) && TryRead(option, had.Json, out value) ? value : DefaultOf(option)));
        }
        return new OptionSet(settings, refused.All);
    }

    public ToolInputs InputsOf(int opening) =>
        new(opening, _schema.Inputs.ToDictionary(input => input.Name, input => input.Property.GetValue(Tool)), _inputs);

    public void SetOptions(OptionSet options)
    {
        foreach (var (entry, value, _) in options.Settings) Set(entry.Property, value);
    }

    public void Arrange()
    {
        var form = new OptionForm();
        Tool.Arrange(form);
        LeftOut = form.Hidden;
    }

    public Task Prepare(ToolRun run) => Started(Tool.Prepare(run), nameof(RLTool.Prepare));
    public Task Run(ToolRun run) => Started(Tool.Run(run), nameof(RLTool.Run));
    public Task Press(ToolActionEntry action, ToolRun run) => Started(action.Method.CreateDelegate<Func<ToolRun, Task>>(Tool)(run), action.Name);

    /// <summary>Takes in what the inputs reported during a call that just ended (a storage that could not read its file) and what the author forgot in it, and gives both back.</summary>
    public IReadOnlyList<Diagnostic> TakeReports(ToolCallKind call, IReadOnlyList<Diagnostic> forgotten)
    {
        IReadOnlyList<Diagnostic> reported = [.. _reports.TakeNew(), .. forgotten];
        if (call == ToolCallKind.Open) _loadProblems = [.. _loadProblems, .. reported];
        if (call == ToolCallKind.Prepare) _prepareProblems = reported;
        if (call == ToolCallKind.Run) _runProblems = reported;
        return reported;
    }

    /// <summary>
    /// A class's own value passes the same gate as any other; one that does not is no value. A choice is not reported: what can be
    /// chosen depends on the inputs, so its first candidate stands in.
    /// </summary>
    IReadOnlyList<Diagnostic> TakeOutBadDefaults()
    {
        var bad = new DiagnosticList();
        foreach (var option in _schema.Options.Where(option => option.Kind.Control != ToolOptionControl.Choice))
        {
            if (_defaults[option.Name] is not { } value) continue;
            var faults = new DiagnosticList();
            if (ToolOptionCheck.TryRead(option, option.Kind.WriteValue(value), _inputs, faults, out _)) continue;
            _defaults[option.Name] = null;
            foreach (var fault in faults.All)
                bad.Warn(ToolDeclarationCodes.BadDefault, option.Name, $"The option's own value does not fit: {fault.Message}");
        }
        return bad.All;
    }

    object? DefaultOf(ToolOptionEntry option)
    {
        object? value = _defaults[option.Name];
        if (option.Kind.Control != ToolOptionControl.Choice || (value is null && option.IsOptional)) return value;
        if (value is not null && TryRead(option, option.Kind.WriteValue(value), out object? fitting)) return fitting;
        return OptionCandidates[option.Name] is [var first, ..] && TryRead(option, JsonSerializer.SerializeToElement(first.Key), out object? chosen) ? chosen : null;
    }

    bool TryRead(ToolOptionEntry option, JsonElement json, out object? value) => ToolOptionCheck.TryRead(option, json, _inputs, new DiagnosticList(), out value);

    ToolOptionContext ContextOf(ToolOptionEntry option) => new(option.Property, _inputs);

    static OptionSetting Setting(ToolOptionEntry option, object? value) => new(option, value, value is null ? Null : option.Kind.WriteValue(value));

    static object? InputValue(ToolInputEntry entry, IReadOnlyList<LoadedInput> values)
    {
        if (values.Count == 0) return null;
        if (!entry.IsList) return values[0].Value;
        var list = Array.CreateInstance(entry.Kind.ValueType, values.Count);
        for (int i = 0; i < values.Count; i++) list.SetValue(values[i].Value, i);
        return list;
    }

    Task Started(Task? call, string method) =>
        call ?? throw new InvalidOperationException($"{_schema.ToolType.Name}.{method} returned null instead of a Task.");

    void Set(PropertyInfo property, object? value) => property.SetValue(Tool, value, BindingFlags.DoNotWrapExceptions, null, null, null);
}
