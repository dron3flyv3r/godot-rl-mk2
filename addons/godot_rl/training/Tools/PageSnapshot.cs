using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Godot.Collections;

namespace GodotRL.Tools;

/// <summary>All that a page shows of a session at one moment. Only what the page lists is in it.</summary>
sealed class PageSnapshot
{
    readonly ToolSession _session;
    readonly (ToolInputEntry Entry, IReadOnlyList<ToolCandidate> Candidates, IReadOnlyList<string> Chosen)[] _inputs;
    readonly (ToolOptionEntry Entry, IReadOnlyList<ToolCandidate> Candidates, JsonElement? Value)[] _options;

    PageSnapshot(ToolSession session)
    {
        _session = session;
        // First: a change after this gives another version, so the next look sees it.
        State = session.State;
        var schema = session.Kind.Schema;
        _inputs = [.. schema.Inputs.Where(input => input.Kind.HasPicker).Select(input => (input, session.InputCandidates(input), session.ChosenInputs(input)))];
        _options = [.. schema.Options.Where(HasControl).Select(option => (option, session.OptionCandidates(option), session.OptionValue(option)))];
    }

    public ToolState State { get; }

    public static PageSnapshot Of(ToolSession session) => new(session);

    public bool IsSameAs(PageSnapshot? other) =>
        other is not null && other.State.Version == State.Version
        && _inputs.Zip(other._inputs).All(pair => ReferenceEquals(pair.First.Candidates, pair.Second.Candidates) && pair.First.Chosen.SequenceEqual(pair.Second.Chosen))
        && _options.Zip(other._options).All(pair => ReferenceEquals(pair.First.Candidates, pair.Second.Candidates) && IsSame(pair.First.Value, pair.Second.Value));

    public Array Inputs() => ArrayOf(
        from input in _inputs
        select new Dictionary
        {
            [OpenToolHandle.Keys.Name] = input.Entry.Name,
            [OpenToolHandle.Keys.Label] = input.Entry.Label,
            [OpenToolHandle.Keys.Kind] = input.Entry.Kind.Id,
            [OpenToolHandle.Keys.Candidates] = Candidates(input.Candidates),
            [OpenToolHandle.Keys.Chosen] = new Array(input.Chosen.Select(key => Variant.From(key))),
            [OpenToolHandle.Keys.IsList] = input.Entry.IsList,
            [OpenToolHandle.Keys.IsOptional] = input.Entry.IsOptional,
        });

    public Array Options() => ArrayOf(_options.Select(option => Option(option.Entry, option.Candidates, option.Value)));

    public Array Actions() => ArrayOf(_session.Kind.Schema.Actions.Select(action => new Dictionary
    {
        [OpenToolHandle.Keys.Name] = action.Name,
        [OpenToolHandle.Keys.Label] = action.Label,
    }));

    static Dictionary Option(ToolOptionEntry entry, IReadOnlyList<ToolCandidate> candidates, JsonElement? value)
    {
        var limits = entry.Attribute;
        var form = new Dictionary
        {
            [OpenToolHandle.Keys.Name] = entry.Name,
            [OpenToolHandle.Keys.Label] = entry.Label,
            [OpenToolHandle.Keys.Control] = entry.Kind.Control.ToString().ToSnakeCase(),
            [OpenToolHandle.Keys.Value] = ValueOf(entry, value),
            [OpenToolHandle.Keys.Candidates] = Candidates(candidates),
            [OpenToolHandle.Keys.IsWhole] = entry.Kind.IsWhole,
            [OpenToolHandle.Keys.IsOptional] = entry.IsOptional,
            [OpenToolHandle.Keys.Help] = limits.Help ?? "",
        };
        if (double.IsFinite(limits.Min)) form[OpenToolHandle.Keys.Min] = limits.Min;
        if (double.IsFinite(limits.Max)) form[OpenToolHandle.Keys.Max] = limits.Max;
        return form;
    }

    /// <summary>JSON writes 2.0 as 2; the page's control for a float gets a float.</summary>
    static Variant ValueOf(ToolOptionEntry entry, JsonElement? value) => value switch
    {
        null => default,
        { ValueKind: JsonValueKind.Number } number when !entry.Kind.IsWhole => number.GetDouble(),
        { } json => JsonValue.ToGodot(json),
    };

    static bool HasControl(ToolOptionEntry option) => !option.Attribute.Hidden && option.Kind.Control != ToolOptionControl.None;

    static bool IsSame(JsonElement? one, JsonElement? other) => one is { } a && other is { } b ? JsonElement.DeepEquals(a, b) : one is null && other is null;

    static Array Candidates(IReadOnlyList<ToolCandidate> candidates) =>
        ArrayOf(candidates.Select(c => new Dictionary { [OpenToolHandle.Keys.Key] = c.Key, [OpenToolHandle.Keys.Label] = c.Label }));

    static Array ArrayOf(IEnumerable<Dictionary> forms) => new(forms.Select(form => (Variant)form));
}
