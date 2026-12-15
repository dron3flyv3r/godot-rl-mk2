class_name RLStd
extends RefCounted
## Twin of GodotRL.Keys.Std: the keys GDScript reads or writes. Same names as C#; a test compares them.

class Metrics:
	const EPISODE_REWARD := &"episode/reward"
	const SUCCESS_RATE := &"episode/success_rate"
	const EPISODE_LENGTH := &"episode/length"
	const FAILURE_RATE := &"episode/failure_rate"
	const LESSON := &"curriculum/lesson"


class Settings:
	const TEMPERATURE := &"temperature"
	const TEMPERATURE_DEFAULT := 1.0
	const TEMPERATURE_MIN := 0.01
	const TEMPERATURE_MAX := 10.0


class Rewards:
	const UNLABELED := &"unlabeled"
	const STEP_PENALTY := &"step_penalty"
