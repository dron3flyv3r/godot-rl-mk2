using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>A metric that at least one of the tool's runs has.</summary>
public sealed class MetricOptionKind : ChoiceOptionKind<Metric>
{
    public override string Id => "metric";
    public override string Label => "Metric";

    protected override IEnumerable<Metric> Choices(ToolOptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return OfAll(context.Inputs.OfType<TrainingRun>().Select(run => run.Metrics));
    }

    protected override string KeyOf(Metric value) => value.Name;
    protected override string LabelOf(Metric value) => value.Label;

    /// <summary>A declared metric stays chosen while the shown runs have not recorded it.</summary>
    protected override Metric? Known(string key) => KeyIndex.Find<Metric>(key);

    internal static IEnumerable<Metric> OfAll(IEnumerable<IReadOnlyList<Metric>> runs) => runs.SelectMany(metrics => metrics).Distinct();
}
