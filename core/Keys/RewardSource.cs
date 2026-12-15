namespace GodotRL.Keys;

/// <summary>Where a reward came from; totals per source reach the episode summary as <c>reward/&lt;name&gt;</c>.</summary>
public sealed class RewardSource : Key
{
    public RewardSource(string name, string? label = null) : base(name, label) =>
        Metric = Metric.Derived("reward/" + name, MetricGroup.Reward, MetricFormat.Number, Reduce.Mean, Label);

    public Metric Metric { get; }

    /// <summary>Prototypes only; plugin code, samples and guides declare their sources once.</summary>
    public static implicit operator RewardSource(string name) => new(name);
}
