using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One or more answers for one action in the form that reads best: arrows for two values, bars for one answer, else a table.</summary>
static class ActionResult
{
    const int Direction = 2;

    public static Result Of(ExplainedOutput output, params IReadOnlyList<ActionAnswer> answers) =>
        !output.IsChoice && output.Size == Direction ? ArrowsOf(output, answers)
        : answers.Count == 1 ? new Bars(ActionWords.PartsOf(output), answers[0].Values, output.IsChoice ? MetricFormat.Percent : MetricFormat.Number)
        : TableOf(output, answers);

    static Arrows ArrowsOf(ExplainedOutput output, IReadOnlyList<ActionAnswer> answers)
    {
        var range = output.Action.Branch.Range;
        float side = Math.Max(Math.Abs(range.Low), Math.Abs(range.High));
        return new Arrows([.. answers.Select(answer => new Arrow(answer.Label, answer.Values[0], answer.Values[1], answer.Tone))])
        {
            Reach = side > 0 ? side * MathF.Sqrt(Direction) : null,
        };
    }

    static Table TableOf(ExplainedOutput output, IReadOnlyList<ActionAnswer> answers)
    {
        var parts = ActionWords.PartsOf(output);
        var columns = answers.Select(answer => (answer.Label, (Func<int, object>)(part => output.IsChoice ? ActionWords.PercentOf(answer.Values[part]) : answer.Values[part])));
        return new Table<int>([.. Enumerable.Range(0, parts.Count)], [(output.Action.Label, part => parts[part]), .. columns]);
    }
}
