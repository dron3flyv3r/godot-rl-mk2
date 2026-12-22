@tool
# docs: internal
class_name RLTrainMode
extends RLLaunchMode
## Trains the scene's behaviors and writes a run folder (a resume continues one).


func id() -> StringName:
	return &"train"


func label() -> String:
	return "Training"


func writes_run() -> bool:
	return true
