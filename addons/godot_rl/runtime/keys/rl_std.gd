@tool
class_name RLStd
extends RefCounted
## The names GodotRL itself uses, as constants: its metrics, its settings and its two reward sources, step_penalty
## and unlabeled.
##
## Twin of GodotRL.Keys.Std, also read by a network script's _heads(). Same names as C#;
## tests/godot/keys/test_keys.gd compares them with a golden the C# tests write.

class RLMetrics:
	const EPISODE_REWARD := &"episode/reward"
	const SUCCESS_RATE := &"episode/success_rate"
	const EPISODE_LENGTH := &"episode/length"
	const FAILURE_RATE := &"episode/failure_rate"
	const EVAL_REWARD := &"eval/reward"
	const EVAL_LENGTH := &"eval/length"
	const LESSON := &"curriculum/lesson"
	const POLICY_LOSS := &"train/policy_loss"
	const VALUE_LOSS := &"train/value_loss"
	const ENTROPY := &"train/entropy"
	const EXPLAINED_VARIANCE := &"train/explained_variance"
	const APPROX_KL := &"train/approx_kl"
	const CLIP_FRACTION := &"train/clip_fraction"
	const GRAD_NORM := &"train/grad_norm"
	const ACTION_STD := &"train/action_std"
	const BUFFER_SIZE := &"train/buffer_size"
	const STEPS_PER_SECOND := &"perf/steps_per_second"
	const UPDATE_SECONDS := &"perf/update_seconds"


class RLSettings:
	const TEMPERATURE := &"temperature"
	const TEMPERATURE_DEFAULT := 1.0
	const TEMPERATURE_MIN := 0.01
	const TEMPERATURE_MAX := 10.0


class RLRewards:
	const UNLABELED := &"unlabeled"
	const STEP_PENALTY := &"step_penalty"


## The heads an algorithm asks a network for, as RLHeadMap keys in a network script's _heads(): the standard ones
## (C# RLStd.RLHeads) and the ones an algorithm adds (SAC's twin Q, C# Sac.Q2).
class RLHeads:
	static var POLICY := RLHead.named(&"policy")
	static var VALUE := RLHead.named(&"value")
	static var Q := RLHead.named(&"q")
	static var Q2 := RLHead.named(&"q2")
