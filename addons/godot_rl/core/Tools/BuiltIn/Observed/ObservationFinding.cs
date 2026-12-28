using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What one check found about values of one observation.</summary>
sealed record ObservationFinding(ObservationCheck Check, ObservationLevel Level, IReadOnlyList<Observed> Found)
{
    /// <summary>The worst first, and then in the order of the observations.</summary>
    public static IReadOnlyList<ObservationFinding> In(IReadOnlyList<Observed> rows) =>
        [.. Catalog<ObservationCheck>.All
            .SelectMany(check => rows.Select(row => (Check: check, Row: row, Level: check.LevelOf(row))))
            .Where(found => found.Level is not null)
            .GroupBy(found => (found.Check, found.Level, found.Row.Observation))
            .Select(group => new ObservationFinding(group.Key.Check, group.Key.Level!.Value, [.. group.Select(found => found.Row)]))
            .OrderByDescending(finding => finding.Level).ThenBy(finding => finding.Found[0].Place)];

    public Text Sentence => new(Check.Say(Found), Level == ObservationLevel.Warning ? TextTone.Warning : TextTone.Normal);
}
