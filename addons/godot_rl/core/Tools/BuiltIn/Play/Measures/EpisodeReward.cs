namespace GodotRL.Tools.BuiltIn;

/// <summary>What an episode earned in all.</summary>
public sealed class EpisodeReward : MeanPlayMeasure
{
    public override string Id => "reward";
    public override string Label => "Reward";
    public override int Order => 20;
    public override string Unit => "per episode";
    public override string More => "More reward";
    public override string Less => "Less reward";

    public override float ValueOf(RecordedEpisode episode) => PlayedEpisodes.RewardOf(episode);
}
