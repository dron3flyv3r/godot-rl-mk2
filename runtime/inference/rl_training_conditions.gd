@tool
class_name RLTrainingConditions
extends Resource
## What a model was trained under that changes how it must be played (header key "training"). A model trained at
## decision period 4 and 60 physics ticks per second expects a decision 15 times a second.

## Physics ticks between two decisions.
@export var decision_period := 1
## Whether the agents repeated their last action on the ticks between decisions.
@export var repeat_actions := false
@export var physics_ticks_per_second := 60


## From the header's "training" object; a problem fails the reader (BAD_HEADER).
static func read(data: Dictionary, reader: RLModelHeader.JsonReader) -> RLTrainingConditions:
	var conditions := RLTrainingConditions.new()
	conditions.decision_period = reader.whole(data, "decision_period", "training.decision_period")
	conditions.physics_ticks_per_second = reader.whole(data, "physics_ticks_per_second", "training.physics_ticks_per_second")
	var repeat: Variant = data.get("repeat_actions")
	if not repeat is bool:
		reader.fail("training.repeat_actions", "Expected true or false, got %s." % [repeat])
	else:
		conditions.repeat_actions = repeat
	if not reader.failed and conditions.decision_period < 1:
		reader.fail("training.decision_period", "A decision period is at least 1.")
	if not reader.failed and conditions.physics_ticks_per_second < 1:
		reader.fail("training.physics_ticks_per_second", "A physics tick rate is at least 1 per second.")
	return conditions


func decisions_per_second() -> float:
	return float(physics_ticks_per_second) / decision_period


## The warning for playing a model at `period`, or null when it matches what the model was trained at.
func mismatch_with(period: int, model_path: String) -> RLDiagnostic:
	if period == decision_period:
		return null
	return RLDiagnostic.make(RLDiagnostic.Severity.WARNING, RLModel.DECISION_PERIOD_DIFFERS, model_path,
			"The model was trained deciding every %d physics tick(s); this agent decides every %d, so it may act poorly."
			% [decision_period, period])
