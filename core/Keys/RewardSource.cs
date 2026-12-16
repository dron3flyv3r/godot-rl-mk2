namespace GodotRL.Keys;

/// <summary>Where a reward came from; totals per source reach the episode summary as <c>reward/&lt;name&gt;</c>.</summary>
public sealed class RewardSource : Key
{
    public RewardSource(string name, string? label = null) : base(name, label) =>
        Metric = Metric.Derived("reward/" + name, MetricGroup.Reward, MetricFormat.Number, Reduce.Mean, Label);

    public Metric Metric { get; }
    internal override bool IsGameFacing => true;
    internal override Key[] DerivedKeys => [Metric];
}
