@tool
extends RLPlan
## What the Play against dialog does when confirmed, as data: launch a scene with a saved version (or a listed opponent) on one
## side, and you or the newest agents on the others. Nothing is trained or changed. Preloaded, no class_name.

const RLSceneSides := preload("res://addons/godot_rl/editor/common/scene_sides.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

## Error: The match could not be started from the editor.
## Fix: Stop the game that is running, then play again.
const NOT_STARTED := &"play_against.not_started"

enum Rival { YOU, NEWEST }

var run_path := ""
var scene := ""
var sides: Array[RLSceneSides.RLSceneSide] = []
## The behaviors the opponent plays, and the folder of their models in the run; empty for the game's own heuristic.
var behaviors := PackedStringArray()
var folder := ""
## Which of the sides the opponent plays; -1 for none.
var side := -1
var rival := Rival.YOU


func problem() -> String:
	if not ResourceLoader.exists(scene):
		return "Choose the scene to play."
	if sides.size() < 2:
		return "This scene shows no two sides. Choose the scene of one match, with its agents in it."
	if side < 0:
		return "No side of this scene is played by %s." % " + ".join(behaviors)
	for path: String in _opponent().model_paths.values():
		if not FileAccess.file_exists(path):
			return "%s is not there any more. A run that trains replaces its oldest versions." % path.get_file()
	if rival == Rival.NEWEST and players().size() < 2:
		return "The run has saved no model of the newest agent yet."
	return ""


func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	if EditorLaunches.start(context, RLLaunchRequest.play_sides(scene, players()), false):
		return []
	return [RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NOT_STARTED, scene, "The match could not start.")]


## Who plays each side: the opponent, on the first other side you (when you play), and the newest agents on the rest. A side
## the run did not train plays as its behaviors say.
func players() -> Array[RLSidePlayer]:
	var made: Array[RLSidePlayer] = []
	var you_are_in := rival == Rival.NEWEST
	for i in sides.size():
		if i == side:
			made.append(_opponent())
		elif not you_are_in:
			you_are_in = true
			made.append(RLSidePlayer.heuristic(sides[i].name))
		else:
			var newest := _newest_models(sides[i])
			if not newest.is_empty():
				made.append(RLSidePlayer.with_models(sides[i].name, newest))
	return made


func _opponent() -> RLSidePlayer:
	var paths: Dictionary[String, String] = {}
	for behavior in behaviors if not folder.is_empty() else PackedStringArray():
		paths[behavior] = run_path.path_join(folder).path_join(behavior + RLRunFolder.MODEL_EXTENSION)
	return RLSidePlayer.with_models(sides[side].name, paths)


## The newest model of each behavior of `of_side` the run trained.
func _newest_models(of_side: RLSceneSides.RLSceneSide) -> Dictionary[String, String]:
	var paths: Dictionary[String, String] = {}
	for behavior in of_side.behaviors if not of_side.behaviors.is_empty() else DirAccess.get_directories_at(run_path):
		var model := run_path.path_join(behavior).path_join("model" + RLRunFolder.MODEL_EXTENSION)
		if FileAccess.file_exists(model):
			paths[behavior] = model
	return paths
