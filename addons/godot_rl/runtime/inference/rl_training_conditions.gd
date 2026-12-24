@tool
class_name RLTrainingConditions
extends Resource
## How often the model decided while it was trained, which is how often it should decide when it plays.
##
## Header key "training".

## Physics ticks between two decisions.
@export var decision_period := 1
## Whether the agents repeated their last action on the ticks between decisions.
@export var repeat_actions := false
## Physics ticks in a second of game time.
@export var physics_ticks_per_second := 60
## The agents decided only when the game asked, so they had no steady rate.
@export var on_request := false


# docs: internal
## From the header's "training" object; a problem fails the reader (BAD_HEADER).
static func read(data: Dictionary, reader: RLModelHeader.RLJsonReader) -> RLTrainingConditions:
	var conditions := RLTrainingConditions.new()
	conditions.decision_period = reader.whole(data, "decision_period", "training.decision_period")
	conditions.physics_ticks_per_second = reader.whole(data, "physics_ticks_per_second", "training.physics_ticks_per_second")
	var repeat: Variant = data.get("repeat_actions")
	if not repeat is bool:
		reader.fail("training.repeat_actions", "Expected true or false, got %s." % [repeat])
	else:
		conditions.repeat_actions = repeat
	conditions.on_request = data.get("on_request", false) == true
	if not reader.failed and conditions.decision_period < 1:
		reader.fail("training.decision_period", "A decision period is at least 1.")
	if not reader.failed and conditions.physics_ticks_per_second < 1:
		reader.fail("training.physics_ticks_per_second", "A physics tick rate is at least 1 per second.")
	return conditions


## How many decisions a second the model was trained at: 4 ticks at 60 per second give 15. It says nothing when `on_request` is on.
func decisions_per_second() -> float:
	return float(physics_ticks_per_second) / decision_period


## The warning for playing the model at the decision period `period`, or only when the game asks (`asked`); null when it matches.
## `model_path` names the model in the warning.
func mismatch_with(period: int, model_path: String, asked := false) -> RLDiagnostic:
	if asked == on_request and (asked or period == decision_period):
		return null
	return RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, RLModel.DECISION_PERIOD_DIFFERS, model_path,
			"The model was trained deciding %s; this agent decides %s, so it may act poorly."
			% [_rate(decision_period, on_request), _rate(period, asked)])


static func _rate(period: int, asked: bool) -> String:
	return "when the game asks" if asked else "every %d physics tick(s)" % period
