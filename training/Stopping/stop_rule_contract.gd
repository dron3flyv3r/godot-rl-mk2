extends RefCounted
## Every name the C# node RLStopByRule uses to reach an RLStopRule and fill its RLTrainingProgress.
## training/Stopping/StopRuleContract.cs holds the same names. Preloaded, no class_name.

## The rule's base script and the progress it reads.
const RULE_SCRIPT := "res://addons/godot_rl/training/Stopping/rl_stop_rule.gd"
const PROGRESS_SCRIPT := "res://addons/godot_rl/training/Stopping/rl_training_progress.gd"

## The rule's method: why training should end, or "".
const STOP_REASON := &"_stop_reason"

## The progress fields.
const BEHAVIOR := &"behavior"
const STEPS := &"steps"
const TOTAL_STEPS := &"total_steps"
const UPDATES := &"updates"
const ELAPSED_SECONDS := &"elapsed_seconds"
const HAS_REWARD := &"has_reward"
const REWARD := &"reward"
const BEST_REWARD := &"best_reward"
const FROM_EVALUATION := &"from_evaluation"
const EPISODES := &"episodes"
const SUCCESS_RATE := &"success_rate"
const LESSON := &"lesson"
const LESSON_COUNT := &"lesson_count"
const IN_FINAL_LESSON := &"in_final_lesson"
const PREFLIGHT := &"preflight"
