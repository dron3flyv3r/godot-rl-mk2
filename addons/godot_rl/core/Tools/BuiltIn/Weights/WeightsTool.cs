using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How each layer's weights are spread, and what looks wrong about them. A click on a layer shows its values.</summary>
[RLTool("weights", Name = "Weights", Summary = "How each layer's weights are spread", Group = typeof(Inspect))]
public sealed class WeightsTool : RLTool
{
    IReadOnlyList<ParameterValues> _parameters = [];

    [Input] public required ModelNetwork Model { get; init; }
    [Option] public LayerRef? Layer { get; set; }
    [Option(Min = 0, Max = 1, Label = "Near zero", Help = "A weight closer to zero than this counts as near zero.")]
    public float NearZero { get; set; } = 0.001f;

    protected internal override Availability Check() =>
        Model.Layers.Count > 0 ? Availability.Ready : Availability.No("This model has no layer with trained weights.");

    protected internal override Task Prepare(ToolRun run)
    {
        _parameters = [.. Model.Layers.SelectMany(layer => Model.Weights(layer).Where(p => p.Spec.Trainable).Select(p => new ParameterValues(layer, p)))];
        return Task.CompletedTask;
    }

    protected internal override Task Run(ToolRun run)
    {
        ParameterStats[] all = [.. _parameters.Select(parameter => ParameterStats.Of(parameter, NearZero))];
        var weights = all.Where(stats => !stats.Parameter.IsOffset).ToArray();
        var offsets = all.Where(stats => stats.Parameter.IsOffset).ToArray();
        run.Show(new Column([
            .. WeightFaults.In(all),
            .. Listed("Weights", weights),
            .. Listed("Biases", offsets),
            .. Layer is { } layer ? _parameters.Where(p => p.Layer.Id == layer.Id).Select(ParameterPicture.Of) : [new Text("Click a layer to see its values.")],
        ]));
        return Task.CompletedTask;
    }

    IEnumerable<Result> Listed(string title, ParameterStats[] rows) => rows.Length == 0 ? [] : [new Card(title, TableOf(rows))];

    Table<ParameterStats> TableOf(ParameterStats[] rows) =>
        new Table<ParameterStats>(rows,
            ("Layer", row => row.Parameter.Layer.Label), ("Part", row => row.Parameter.Name), ("Shape", row => row.Parameter.ShapeText), ("Count", row => row.Parameter.Values.Count),
            ("Mean", row => row.Mean), ("Spread", row => row.Spread), ("Largest", row => row.Largest), ("Near zero", row => row.NearZeroText))
        .Picks(() => Layer, row => row.Parameter.Layer);
}
