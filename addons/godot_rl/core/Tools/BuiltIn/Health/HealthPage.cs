using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The findings as results: one sentence about all, then a card for each, two beside each other.</summary>
static class HealthPage
{
    public static Text Summary(IReadOnlyList<HealthFinding> found)
    {
        int looks = found.Count(finding => finding.NeedsALook);
        if (looks > 0) return new Text(looks == 1 ? "One thing needs a look." : $"{looks} things need a look.", ToneOf(found.Max(finding => finding.Reading.Level)));
        if (found.All(finding => finding.Reading.Level == HealthLevel.TooEarly)) return new Text("Too early to tell. The checks need more training first.");
        return new Text("Nothing looks wrong.", TextTone.Good);
    }

    public static IEnumerable<Result> Cards(IReadOnlyList<HealthFinding> found) =>
        found.Select(CardOf).Chunk(2).Select(pair => pair.Length == 1 ? pair[0] : Result.Row(pair));

    static Result CardOf(HealthFinding finding)
    {
        var (_, reading) = finding;
        var body = new List<Result> { new Text(reading.Meaning, ToneOf(reading.Level)) };
        if (reading.Try.Length > 0) body.Add(new Text(reading.Try));
        if (reading.Lines.Count > 0) body.Add(new LineChart(reading.Lines) { XLabel = "Steps" });
        return new Card(finding.Check.Label, new Column(body));
    }

    static TextTone ToneOf(HealthLevel level) => level switch
    {
        HealthLevel.Good => TextTone.Good,
        HealthLevel.Warning => TextTone.Warning,
        HealthLevel.Problem => TextTone.Problem,
        _ => TextTone.Normal,
    };
}
