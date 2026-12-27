using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace GodotRL.Tools;

/// <summary>One button of <see cref="Choices"/>: a label, and a note in a colour of its own ("success").</summary>
public sealed record Choice(string Label, string Note = "", TextTone Tone = TextTone.Normal);

/// <summary>A row of buttons of which one is chosen; it scrolls sideways when there are many.</summary>
public sealed record Choices(IReadOnlyList<Choice> Items) : Result, IPickable
{
    ItemPick? Pick { get; init; }

    public string? PickedOption => Pick?.Option;
    public int PickCount => Items.Count;
    public object? PickedValue(int item) => Pick?.ValueOf(item);
    public object? ChosenValue => Pick?.Chosen;

    /// <summary>A click on a button sets <paramref name="option"/> (<c>() =&gt; Episode</c>), and the tool runs again. <paramref name="value"/> gets the button's place, from 0.</summary>
    public Choices Picks<TValue>(Expression<Func<TValue>> option, Func<int, TValue> value) => this with { Pick = ItemPick.Of(option, value) };
}
