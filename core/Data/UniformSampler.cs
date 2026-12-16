using System;
using System.Collections.Generic;
using GodotRL.Seeding;

namespace GodotRL.Data;

/// <summary>
/// <see cref="BatchCount"/> batches of <see cref="BatchSize"/> rows, each row drawn uniformly from the store's rows with
/// replacement (<c>rng.NextInt(count)</c>, in order): one batch per gradient step of an off-policy update.
/// </summary>
public sealed class UniformSampler(int batchSize, int batches) : ISampler<ExperienceStore>
{
    int[] _rows = [];

    public int BatchSize { get; } = batchSize >= 1 ? batchSize : throw new ArgumentOutOfRangeException(nameof(batchSize));
    public int BatchCount { get; } = batches >= 1 ? batches : throw new ArgumentOutOfRangeException(nameof(batches));

    public IEnumerable<BatchPlan> Batches(ExperienceStore store, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(rng);
        if (store.Count == 0) throw new InvalidOperationException("The store holds no rows to sample.");
        if (_rows.Length < BatchSize) _rows = new int[BatchSize];
        return Draw(checked((int)store.Count), rng);
    }

    IEnumerable<BatchPlan> Draw(int count, Rng rng)
    {
        for (int batch = 0; batch < BatchCount; batch++)
        {
            for (int i = 0; i < BatchSize; i++) _rows[i] = rng.NextInt(count);
            yield return new BatchPlan(_rows.AsMemory(0, BatchSize));
        }
    }
}
