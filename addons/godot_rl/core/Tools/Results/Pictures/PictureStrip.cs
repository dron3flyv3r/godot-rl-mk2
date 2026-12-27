using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>Small pictures beside each other. Those of numbers share one range of colours, unless they have a <see cref="Picture.Range"/> of their own.</summary>
public sealed record PictureStrip(IReadOnlyList<PictureItem> Items) : Result, IPickable
{
    public StripLayout Layout { get; init; } = StripLayout.Row;
    /// <summary>How each <see cref="PictureItem.Value"/> reads.</summary>
    public MetricFormat Format { get; init; } = MetricFormat.Number;
    /// <summary>A bar under each picture, as long as its value beside the largest one.</summary>
    public bool HasBars { get; init; }

    ItemPick? Pick { get; init; }

    public string? PickedOption => Pick?.Option;
    public int PickCount => Items.Count;
    public object? PickedValue(int item) => Pick?.ValueOf(item);
    public object? ChosenValue => Pick?.Chosen;

    /// <summary>A click on a picture sets <paramref name="option"/> (<c>() =&gt; Filter</c>), and the tool runs again. <paramref name="value"/> gets the picture's place, from 0.</summary>
    public PictureStrip Picks<TValue>(Expression<Func<TValue>> option, Func<int, TValue> value) => this with { Pick = ItemPick.Of(option, value) };
}
