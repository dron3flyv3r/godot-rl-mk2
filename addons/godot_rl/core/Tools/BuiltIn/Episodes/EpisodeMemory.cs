using System.Collections.Generic;
using System.Threading;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the model remembered at the steps of a recording; each episode is played once, when it is first asked for.</summary>
sealed class EpisodeMemory(ModelNetwork model, Recording recording)
{
    readonly Dictionary<RecordedEpisode, Tensor?> _known = [];

    /// <summary>[1, state], or null for a model without memory.</summary>
    public Tensor? Before(RecordedStep step, CancellationToken cancellation)
    {
        if (!_known.TryGetValue(step.Episode, out var states)) _known[step.Episode] = states = model.MemoryBefore(step.Episode, recording, cancellation);
        return states?.TakeRows([step.Number - 1]);
    }
}
