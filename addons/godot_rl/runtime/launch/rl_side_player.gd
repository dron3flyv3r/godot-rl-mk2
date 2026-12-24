# docs: internal
@tool
class_name RLSidePlayer
extends RefCounted
## Who plays one side of the matches of a launch (`RLLaunchRequest.side_players`): trained models, or your `_heuristic()`.

## Error: A model that should play a side of this launch cannot be read, so its agents act as their behavior says.
## Fix: Choose the version again on the run's Matches tab: a run that still trains replaces its oldest versions.
const UNREADABLE := &"launch.side_model_unreadable"

## The keys of to_dict().
class RLKeys:
	const SIDE := &"side"
	const MODELS := &"models"


## The side it plays: its path below the environment ("Red", "Seeker/Agent").
var side := ""
## The model file of each behavior, by the behavior's name. Empty: the agents obey `_heuristic()`.
var model_paths: Dictionary[String, String] = {}

var _models: Dictionary[String, RLModel] = {}


## A player that obeys the agents' `_heuristic()`: you, when that reads the keys.
static func heuristic(side_: String) -> RLSidePlayer:
	return with_models(side_, {})


## A player with a model file for each behavior of the side, by the behavior's name.
static func with_models(side_: String, paths: Dictionary[String, String]) -> RLSidePlayer:
	var player := RLSidePlayer.new()
	player.side = side_
	player.model_paths = paths
	return player


static func from_dict(data: Dictionary) -> RLSidePlayer:
	return with_models(data[RLKeys.SIDE], Dictionary(data[RLKeys.MODELS], TYPE_STRING, &"", null, TYPE_STRING, &"", null))


func to_dict() -> Dictionary:
	return {RLKeys.SIDE: side, RLKeys.MODELS: Dictionary(model_paths, TYPE_NIL, &"", null, TYPE_NIL, &"", null)}


func is_heuristic() -> bool:
	return model_paths.is_empty()


## The model that plays `behavior`; null when this player has none (reported when its file cannot be read).
func model_for(behavior: String) -> RLModel:
	if not model_paths.has(behavior):
		return null
	if not _models.has(behavior):
		var problems: Array[RLDiagnostic] = []
		var path := model_paths[behavior]
		_models[behavior] = RLModel.load_file(path, problems)
		for problem in problems:
			RLLog.error_once(UNREADABLE, problem.message, path)
	return _models[behavior]
