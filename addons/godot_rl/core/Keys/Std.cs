using GodotRL.Observations;
using GodotRL.Training;

namespace GodotRL.Keys;

/// <summary>Keys shared by more than one owner. No algorithm owns another's keys.</summary>
public static class Std
{
    public static class Columns
    {
        public static readonly StepColumn<float> Observation = StepColumn.OfObservation("observation");
        public static readonly StepColumn<float> Action = StepColumn<float>.SpecWidth("action");
        public static readonly StepColumn<byte> Mask = StepColumn<byte>.SpecWidth("mask");
        public static readonly StepColumn<float> Reward = new("reward");
        public static readonly StepColumn<StepOutcome> Outcome = new("outcome");
        public static readonly StepColumn<int> Agent = new("agent");
        public static readonly StepColumn<int> Source = new("source");
        public static readonly StepColumn<byte> Start = new("start");
        public static readonly StepColumn<float> State = StepColumn<float>.SpecWidth("state");
        public static readonly StepColumn<float> NextObservation = StepColumn.OfObservation("next_observation");
        public static readonly StepColumn<float> FinalObservation = StepColumn.OfObservation("final_observation");
        public static readonly StepColumn<byte> MemoryReset = new("memory_reset");
        public static readonly StepColumn<int> Binding = new("binding");
        public static readonly StepColumn<float> LogProb = new("log_prob");
        public static readonly StepColumn<float> Advantage = new("advantage");
        public static readonly StepColumn<float> Return = new("return");
    }

    public static class Metrics
    {
        public static readonly Metric EpisodeReward = new("episode/reward", MetricGroup.Episode, label: "Episode reward");
        public static readonly Metric SuccessRate = new("episode/success_rate", MetricGroup.Episode, MetricFormat.Percent);
        public static readonly Metric EpisodeLength = new("episode/length", MetricGroup.Episode, MetricFormat.Count);
        public static readonly Metric FailureRate = new("episode/failure_rate", MetricGroup.Episode, MetricFormat.Percent);
        public static readonly Metric EvalReward = new("eval/reward", MetricGroup.Evaluation, label: "Evaluation reward");
        public static readonly Metric EvalLength = new("eval/length", MetricGroup.Evaluation, MetricFormat.Count);
        public static readonly Metric Lesson = new("curriculum/lesson", MetricGroup.Curriculum, MetricFormat.Count, Reduce.Last);
        public static readonly Metric PolicyLoss = new("train/policy_loss", MetricGroup.Learning);
        public static readonly Metric ValueLoss = new("train/value_loss", MetricGroup.Learning);
        public static readonly Metric Entropy = new("train/entropy", MetricGroup.Learning);
        public static readonly Metric ExplainedVariance = new("train/explained_variance", MetricGroup.Learning, reduce: Reduce.Last);
        /// <summary>How far one update moved the policy (PPO and the team algorithms).</summary>
        public static readonly Metric ApproxKl = new("train/approx_kl", MetricGroup.Learning, label: "Approximate KL");
        /// <summary>The share of the samples whose change the clip range held back.</summary>
        public static readonly Metric ClipFraction = new("train/clip_fraction", MetricGroup.Learning, MetricFormat.Percent);
        public static readonly Metric GradNorm = new("train/grad_norm", MetricGroup.Learning, label: "Gradient norm");
        public static readonly Metric ActionStd = new("train/action_std", MetricGroup.Learning, reduce: Reduce.Last);
        public static readonly Metric BufferSize = new("train/buffer_size", MetricGroup.Learning, MetricFormat.Count, Reduce.Last);
        public static readonly Metric StepsPerSecond = new("perf/steps_per_second", MetricGroup.Performance, reduce: Reduce.Last);
        public static readonly Metric UpdateSeconds = new("perf/update_seconds", MetricGroup.Performance, MetricFormat.Duration, Reduce.Last, "Update time");
    }

    public static class Knobs
    {
        public static readonly Knob<float> LearningRate = new("learning_rate", min: 0f, max: 1f);
        public static readonly Knob<float> EntropyCoef = new("entropy_coef", min: 0f, max: 1000f, label: "Entropy coefficient");
    }

    public static class Settings
    {
        public static readonly Setting<float> Temperature = new("temperature", 1f, min: 0.01f, max: 10f);
    }

    public static class Heads
    {
        public static readonly Head Policy = Head.FromActions("policy", exported: true, branch: BranchGroup.Actor);
        public static readonly Head Value = new("value", 1, stored: true, branch: BranchGroup.Critic);
        public static readonly Head Q = new("q", 1, branch: BranchGroup.Critic, extraInputs: [ObservationKey.Action]);
    }

    public static class Rewards
    {
        public static readonly RewardSource Unlabeled = new("unlabeled", label: "Other");
        public static readonly RewardSource StepPenalty = new("step_penalty");
    }
}
