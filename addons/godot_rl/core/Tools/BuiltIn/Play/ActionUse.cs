using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the models did, one card for each action: how often each choice was made, or how the values are spread.</summary>
sealed class ActionUse(IReadOnlyList<PlayedEpisodes> all)
{
    /// <summary>A value this close to its limit, as a share of the range, is at it.</summary>
    const float NearLimit = 0.001f;

    const string Title = "How often each action was used";

    ActionSpec Actions => all[0].Recording.Actions;

    /// <summary>None when the recorded agents do not have the same actions: there is nothing to put side by side.</summary>
    public IReadOnlyList<Card> Cards() =>
        all.Any(played => !HasSameActions(played.Recording.Actions)) ? [new Card(Title, new Text("The agents of these recordings have different actions."))]
        : [.. Actions.Branches.Select((branch, i) => CardOf(new ActionRef(i, branch)))];

    bool HasSameActions(ActionSpec other) => other.Branches.Count == Actions.Branches.Count && other.Branches.Zip(Actions.Branches).All(pair => IsSame(pair.First, pair.Second));

    static bool IsSame(ActionBranch one, ActionBranch other) => (one.Name, one.Kind, one.Size, one.Range) == (other.Name, other.Kind, other.Size, other.Range);

    Card CardOf(ActionRef action) => action.Branch.Kind == ActionBranchKind.Discrete
        ? new Card(TitleOf(action, Title), ChoicesOf(action)) { Hint = "share of the steps" }
        : new Card(TitleOf(action, "What the actions were"), ValuesOf(action)) { Hint = "over all steps" };

    string TitleOf(ActionRef action, string title) => Actions.Branches.Count == 1 ? title : $"{title}: {action.Label}";

    Result ChoicesOf(ActionRef action)
    {
        string[] choices = [.. Enumerable.Range(0, action.Branch.Size).Select(choice => ActionWords.ChoiceOf(action, choice))];
        return all.Count == 1 ? new Bars(choices, SharesOf(all[0], action), MetricFormat.Percent)
            : new BarGroups(choices, [.. all.Select(played => new BarSeries(played.Name, SharesOf(played, action)))], MetricFormat.Percent);
    }

    static float[] SharesOf(PlayedEpisodes played, ActionRef action)
    {
        int place = SlotOf(played, action).Value;
        var counts = new int[action.Branch.Size];
        foreach (var step in played.Recording.Steps) counts[Math.Clamp((int)step.Action[place], 0, counts.Length - 1)]++;
        return Array.ConvertAll(counts, count => (float)count / played.Recording.Steps.Count);
    }

    Table ValuesOf(ActionRef action)
    {
        var rows = Enumerable.Range(0, action.Branch.Size).SelectMany(part => all.Select(played => (Name: PartOf(action, part), played.Name, Use: ValueUse.Of(ValuesIn(played, action, part), action.Branch.Range, NearLimit)))).ToArray();
        return new Table<(string Part, string Model, ValueUse Use)>(rows, [
            ("Action", row => row.Part),
            .. all.Count == 1 ? [] : ((string, Func<(string Part, string Model, ValueUse Use), object>)[])[("Model", row => row.Model)],
            ("Mean", row => row.Use.Mean), ("Spread", row => row.Use.Spread),
            ("At its limit", row => new TableCell(row.Use.AtLimit, TextTone.Normal, MetricFormat.Percent)),
        ]);
    }

    static string PartOf(ActionRef action, int part) => action.Branch.Size == 1 ? action.Label : $"{action.Label}/{part}";

    static float[] ValuesIn(PlayedEpisodes played, ActionRef action, int part)
    {
        int place = SlotOf(played, action).Value + part;
        return [.. played.Recording.Steps.Select(step => step.Action[place])];
    }

    static BranchSlot SlotOf(PlayedEpisodes played, ActionRef action) => played.Recording.Actions.Layout.Slots[action.Index];
}
