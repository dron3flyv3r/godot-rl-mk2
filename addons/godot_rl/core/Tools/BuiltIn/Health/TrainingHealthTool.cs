using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GodotRL.Discovery;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Follows a run and says in plain words what looks wrong, the worst first, with the charts behind it.</summary>
[RLTool("training_health", Name = "Training health", Summary = "Signs that a run is going wrong", Group = typeof(Inspect))]
public sealed class TrainingHealthTool : RLTool
{
    [Input(Follow = true)] public required TrainingRun Training { get; init; }
    [Option(Min = 5, Max = 500, Help = "How many of the newest points of a chart count as now. The start of the run is as many.")]
    public int Window { get; set; } = 50;

    protected internal override Task Run(ToolRun run)
    {
        var history = new HealthHistory(Training, Window);
        HealthFinding[] found = [.. Catalog<HealthCheck>.All.Select(check => (Check: check, Reading: check.Read(history)))
            .Where(finding => finding.Reading is not null)
            .Select(finding => new HealthFinding(finding.Check, finding.Reading!))
            .OrderByDescending(finding => finding.Reading.Level)];
        run.Show(new Column([HealthPage.Summary(found), .. HealthPage.Cards(found)]));
        return Task.CompletedTask;
    }
}
