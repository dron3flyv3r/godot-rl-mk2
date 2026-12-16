@tool
class_name RLTrainingConditions
extends Resource
## What a model was trained under that changes how it must be played (header key "training"). A model trained at
## decision period 4 expects a decision every 4th physics tick.

## Physics ticks between two decisions.
@export var decision_period := 1


## From the header's "training" object; a problem fails the reader (BAD_HEADER).
static func read(data: Dictionary, reader: RLModelHeader.JsonReader) -> RLTrainingConditions:
	var conditions := RLTrainingConditions.new()
	conditions.decision_period = reader.whole(data, "decision_period", "training.decision_period")
	if not reader.failed and conditions.decision_period < 1:
		reader.fail("training.decision_period", "A decision period is at least 1.")
	return conditions


## The warning for playing a model at `period`, or null when it matches what the model was trained at.
func mismatch_with(period: int, model_path: String) -> RLDiagnostic:
	if period == decision_period:
		return null
	return RLDiagnostic.make(RLDiagnostic.Severity.WARNING, RLModel.DECISION_PERIOD_DIFFERS, model_path,
			"The model was trained deciding every %d physics tick(s); this agent decides every %d, so it may act poorly."
			% [decision_period, period])
