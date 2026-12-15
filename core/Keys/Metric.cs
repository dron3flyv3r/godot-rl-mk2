namespace GodotRL.Keys;

/// <summary>Where a metric is charted. Mirrored as <c>RLMetric.MetricGroup</c>.</summary>
public enum MetricGroup : byte { Episode = 0, Evaluation = 1, Learning = 2, Reward = 3, Curriculum = 4, Performance = 5, Game = 6 }

/// <summary>How a metric's value is shown. Mirrored as <c>RLMetric.MetricFormat</c>.</summary>
public enum MetricFormat : byte { Number = 0, Percent = 1, Duration = 2, Count = 3 }

/// <summary>How values recorded for one metric at one step combine. Mirrored as <c>RLMetric.Reduce</c>.</summary>
public enum Reduce : byte { Mean = 0, Sum = 1, Last = 2, Min = 3, Max = 4 }

/// <summary>A recorded value; its metadata travels into the metrics header.</summary>
public sealed class Metric : Key
{
    public const string GamePrefix = "game/";

    public Metric(string name, MetricGroup group, MetricFormat format = MetricFormat.Number,
                  Reduce reduce = Reduce.Mean, string? label = null) : this(name, group, format, reduce, label, KeyNameRules.Path) { }

    Metric(string name, MetricGroup group, MetricFormat format, Reduce reduce, string? label, KeyNameRules rules)
        : base(name, label, rules)
    {
        Group = group;
        Format = format;
        Reduce = reduce;
    }

    public MetricGroup Group { get; }
    public MetricFormat Format { get; }
    public Reduce Reduce { get; }

    /// <summary>A game metric, written under <c>game/</c>.</summary>
    public static Metric Game(string name, Reduce reduce = Reduce.Mean, MetricFormat format = MetricFormat.Number,
                              string? label = null)
    {
        KeyName.Check(name, KeyNameRules.Path);
        return new(GamePrefix + name, MetricGroup.Game, format, reduce, label, KeyNameRules.Derived);
    }

    /// <summary>A metric named after another key (<c>knob/&lt;name&gt;</c>, <c>reward/&lt;name&gt;</c>).</summary>
    internal static Metric Derived(string name, MetricGroup group, MetricFormat format, Reduce reduce, string? label) =>
        new(name, group, format, reduce, label, KeyNameRules.Derived);

    /// <summary>Prototypes only; plugin code, samples and guides declare their metrics once.</summary>
    public static implicit operator Metric(string name) => Game(name);
}
