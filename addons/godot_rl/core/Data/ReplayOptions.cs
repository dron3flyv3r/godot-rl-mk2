using System;

namespace GodotRL.Data;

/// <summary>
/// How a <see cref="Replay"/> fills and when it is ready: it holds <see cref="Capacity"/> steps (the oldest are
/// overwritten), an update waits for <see cref="StepsPerUpdate"/> new steps and, before the first update, for
/// <see cref="WarmupSteps"/> stored steps; it never updates on fewer than <see cref="MinimumRows"/> (a batch).
/// <see cref="SaveContents"/> writes the stored steps into checkpoints (off by default: a large buffer is hundreds of
/// MB); without them a resumed run refills the buffer and skips the warm-up.
/// </summary>
public sealed record ReplayOptions
{
    public int Capacity { get; init; } = 1_000_000;
    public int StepsPerUpdate { get; init; } = 1;
    public int WarmupSteps { get; init; }
    public int MinimumRows { get; init; } = 1;
    public bool SaveContents { get; init; }

    internal void Check()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Capacity, 1, nameof(Capacity));
        ArgumentOutOfRangeException.ThrowIfLessThan(StepsPerUpdate, 1, nameof(StepsPerUpdate));
        ArgumentOutOfRangeException.ThrowIfNegative(WarmupSteps, nameof(WarmupSteps));
        ArgumentOutOfRangeException.ThrowIfLessThan(MinimumRows, 1, nameof(MinimumRows));
        if (MinimumRows > Capacity)
            throw new ArgumentOutOfRangeException(nameof(MinimumRows), MinimumRows, $"A batch of {MinimumRows} rows does not fit in a capacity of {Capacity}.");
    }
}
