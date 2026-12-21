using Godot;
using GodotRL.Discovery;

namespace GodotRL.Stopping;

/// <summary>
/// Every name <see cref="RuleCondition"/> uses to reach an <c>RLStopRule</c> (rl_stop_rule.gd) and fill its
/// <c>RLTrainingProgress</c> (rl_training_progress.gd).
/// </summary>
[GdMirror("res://addons/godot_rl/training/Stopping/stop_rule_contract.gd", Member = "")]
internal static class StopRuleContract
{
    public const string RuleScript = "res://addons/godot_rl/training/Stopping/rl_stop_rule.gd";
    public const string ProgressScript = "res://addons/godot_rl/training/Stopping/rl_training_progress.gd";

    /// <summary>The rule's method: why training should end, or "".</summary>
    public static readonly StringName StopReason = "_stop_reason";

    /// <summary>The progress fields.</summary>
    public static readonly StringName Behavior = "behavior", Steps = "steps", TotalSteps = "total_steps", Updates = "updates",
        ElapsedSeconds = "elapsed_seconds", HasReward = "has_reward", Reward = "reward", BestReward = "best_reward",
        FromEvaluation = "from_evaluation", Episodes = "episodes", SuccessRate = "success_rate", Lesson = "lesson",
        LessonCount = "lesson_count", InFinalLesson = "in_final_lesson", Preflight = "preflight";
}
