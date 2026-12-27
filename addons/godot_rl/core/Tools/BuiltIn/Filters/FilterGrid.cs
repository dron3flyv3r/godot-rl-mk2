using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Every filter's answer to one picture, to pick one from.</summary>
sealed record FilterGrid(FilterAnswers Answers, UnitAblation? Needed, FilterOrder Order, ExplainedOutput Output)
{
    /// <summary>By number while it is not known how much each is needed.</summary>
    public IReadOnlyList<int> Filters { get; } = Order == FilterOrder.MostNeeded && Needed is not null ? Needed.MostNeeded : [.. Enumerable.Range(0, Answers.Count)];

    public Card Of(Expression<Func<int?>> option) =>
        new($"{Answers.Count} {(Answers.Count == 1 ? "filter" : "filters")}", new Column([
            new PictureStrip([.. Filters.Select(filter => new PictureItem(Answers[filter], $"Filter {filter}") { Value = Needed?.Changes[filter] })])
            {
                Layout = StripLayout.Grid,
                HasBars = Needed is not null,
                Format = Output.IsChoice ? MetricFormat.Percent : MetricFormat.Number,
            }.Picks(option, item => Filters[item]),
            new Text(Needed is null ? "Working out how much each filter is needed…" : Meaning),
        ])) { Hint = "each one's answer" };

    string Meaning => Output.IsChoice
        ? $"The number and bar: how often {Output.Action.Label} would be another choice when that filter is switched off, on average."
        : $"The number and bar: how much {Output.Action.Label} changes on average when that filter is switched off.";
}
