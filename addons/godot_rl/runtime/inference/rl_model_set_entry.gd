@tool
class_name RLModelSetEntry
extends Resource
## One opponent of an `RLModelSet`: a trained model, or one for each behavior of a mixed team, with its rating.

## Warning: An opponent of a model set has no model for this behavior.
## Fix: Export the opponents again from a run that trained the behavior, or add its model to the entry's Models.
const NO_MODEL := &"model_set.no_model"

## The name your game shows, such as "Hard".
@export var label := ""
## How strong it is. Ratings compare only within one training run.
@export var rating := 0.0
## One model; for a team of several behaviors, one for each.
@export var models: Array[RLModel] = []


## The model that plays `behavior`; null when the entry has none. A single model plays any behavior.
func model_for(behavior: RLBehavior) -> RLModel:
	if models.size() == 1:
		return models[0]
	for model in models:
		if model != null and model.header.trained_as() == behavior.get_display_name():
			return model
	RLLog.warn_once(NO_MODEL, "'%s' has no model for the behavior '%s'." % [label, behavior.get_display_name()], resource_path)
	return null
