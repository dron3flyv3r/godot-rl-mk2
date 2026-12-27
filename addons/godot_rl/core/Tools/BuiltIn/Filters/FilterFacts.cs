using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What is true of a layer's filters over the whole recording. Slow to work out, so it is kept while the tool is open.</summary>
sealed class FilterFacts(ModelNetwork model, Recording recording)
{
    readonly Dictionary<(string Layer, int Action), UnitAblation> _needed = [];
    readonly Dictionary<string, StrongestPlaces> _places = [];

    /// <summary>How much the action needs each filter; null until it is worked out.</summary>
    public UnitAblation? Needed(LayerRef layer, ActionRef action) => _needed.GetValueOrDefault((layer.Id, action.Index));

    public StrongestPlaces? Places(LayerRef layer) => _places.GetValueOrDefault(layer.Id);

    public void WorkOutNeeded(LayerRef layer, ActionRef action, ToolRun run)
    {
        if (Needed(layer, action) is null)
            _needed[(layer.Id, action.Index)] = UnitAblation.Of(model, layer, action, recording,
                progress: done => run.Report(done, "Switching off one filter after the other"), cancellation: run.Cancellation);
    }

    public void WorkOutPlaces(LayerRef layer, ToolRun run)
    {
        if (Places(layer) is null)
            _places[layer.Id] = StrongestPlaces.In(recording, model, layer,
                progress: done => run.Report(done, "Looking for the strongest places"), cancellation: run.Cancellation);
    }
}
