using System;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// Game metrics an <see cref="IVectorEnv"/> recorded during one step, each under the env that recorded it
/// (<see cref="IVectorEnv.TakeMetrics"/>). The <see cref="TrainingLoop"/> reuses one set: adding allocates nothing
/// once its arrays are large enough.
/// </summary>
public sealed class EnvMetrics
{
    int[] _envs = new int[16];
    Metric[] _metrics = new Metric[16];
    float[] _values = new float[16];

    public int Count { get; private set; }

    public (int Env, Metric Metric, float Value) this[int index] =>
        (uint)index < (uint)Count ? (_envs[index], _metrics[index], _values[index]) : throw new ArgumentOutOfRangeException(nameof(index));

    public void Add(int env, Metric metric, float value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(env);
        ArgumentNullException.ThrowIfNull(metric);
        if (Count == _envs.Length) Grow();
        _envs[Count] = env;
        _metrics[Count] = metric;
        _values[Count] = value;
        Count++;
    }

    public void Clear()
    {
        Array.Clear(_metrics, 0, Count);
        Count = 0;
    }

    void Grow()
    {
        int size = _envs.Length * 2;
        Array.Resize(ref _envs, size);
        Array.Resize(ref _metrics, size);
        Array.Resize(ref _values, size);
    }
}
