using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using GodotRL.Distributed;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>
/// Trains against earlier versions of the same agents: a child of <c>RLAcademy</c>. It saves a version now and then, and lets one
/// side of each match play an old one, so an agent cannot forget how to beat what it once learned to beat.
/// <para>It needs an <c>RLEnvironment</c> with two sides or more (<c>RLTeam</c>s, or agents without a team) that ends its matches with
/// <c>end_match()</c>. Each match has a learning side, and the sides take turns at it. The run is judged by a rating from the
/// match results (<see cref="RLEloRating"/>), not by its reward.</para>
/// </summary>
[GlobalClass]
public partial class RLSelfPlay : RLAcademyModule
{
    static readonly SelfPlayRules Defaults = new();

    /// <summary>Steps between two saved versions.</summary>
    [Export(PropertyHint.Range, "1000,1000000,1000,or_greater,suffix:steps")] public int SnapshotEverySteps { get; set; } = 50000;
    /// <summary>How many saved versions are kept. The oldest makes room for a new one.</summary>
    [Export(PropertyHint.Range, "1,50,1,or_greater")] public int PoolSize { get; set; } = 10;
    /// <summary>The chance that the other side plays the newest version too. Both sides learn from such a match.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float PlayLatestRatio { get; set; } = 0.5f;
    /// <summary>Which saved version is met. Empty: each is as likely.</summary>
    [Export] public RLOpponentSampler? Sampler { get; set; }
    /// <summary>Opponents from outside the run: your heuristic, or trained models.</summary>
    [Export] public Godot.Collections.Array<RLOpponent> Opponents { get; set; } = new();

    protected internal override ModulePlacement Placement => ModulePlacement.Everywhere;

    protected internal override void ConfigureRun(RunSetup setup)
    {
        if (SnapshotEverySteps < 1 || PoolSize < 1 || !(PlayLatestRatio is >= 0f and <= 1f))
            setup.Diagnostics.Error(SelfPlayCodes.BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name} needs Snapshot Every Steps and Pool Size of 1 or more, and a Play Latest Ratio from 0 to 1."));
        var opponents = new List<ListedOpponent>();
        for (int i = 0; i < Opponents.Count; i++)
            if (Opponents[i]?.ReadChecked(setup, NameOf(i)) is { } opponent) opponents.Add(opponent);
        var sampler = Sampler is null ? Defaults.Sampler : Sampler.Create(setup);
        var plan = new SelfPlayPlan(Defaults with
        {
            SnapshotEverySteps = SnapshotEverySteps, PoolSize = PoolSize, PlayLatestRatio = PlayLatestRatio, Sampler = sampler ?? Defaults.Sampler,
        }, opponents);
        if (setup.Role.Trains()) setup.State.Add("league", plan.League);
        setup.SelfPlay = plan;
    }

    /// <summary>The resource's own name, else what it is, numbered when there are more of the same.</summary>
    string NameOf(int index)
    {
        if (Opponents[index].ResourceName is { Length: > 0 } name) return name;
        string kind = Opponents[index].KindName;
        return Opponents.Count(other => other?.KindName == kind) == 1 ? kind : $"{kind} {index + 1}";
    }
}
