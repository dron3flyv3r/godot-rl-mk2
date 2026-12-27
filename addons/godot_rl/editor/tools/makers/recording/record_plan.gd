@tool
extends RLPlan
## What the Record dialog does when confirmed, as data: run a scene with a model and write what its agents see. Preloaded, no class_name.

const ModelLaunches := preload("res://addons/godot_rl/editor/common/model_launches.gd")
const RecordingFile := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_file.gd")
const RLRecordingJob := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_job.gd")

const NO_SCENE := "No scene of this project has an agent with the behavior %s. Choose the scene to record."
const NO_NAMED_SCENE := "Choose the scene to record."
const SCENE_GONE := "%s cannot be opened."
const MODEL_GONE := "This model cannot be read. Choose another."
const GAME_RUNS := "A game is running. Stop it to record."

## Why this editor cannot start a game with C#; empty when it can.
var editor_problem := ""
var is_game_running := false
var scene := ""
## The model file, and what it says; null when it cannot be read.
var model := ""
var header: RLModelHeader
var behavior := ""
var steps := 0
var is_window_needed := false
var shows_window := false
## At the speed the game is played at, to watch it.
var is_slow := false
var runs_folder := ""
## What was started, after perform().
var job: RLRecordingJob


func problem() -> String:
	if not editor_problem.is_empty():
		return editor_problem
	if header == null:
		return MODEL_GONE
	if scene.is_empty():
		return NO_SCENE % behavior if not behavior.is_empty() else NO_NAMED_SCENE
	if not ResourceLoader.exists(scene, "PackedScene"):
		return SCENE_GONE % scene.get_file()
	return GAME_RUNS if is_game_running else ""


func has_window() -> bool:
	return shows_window or is_slow or is_window_needed


## About how large the file will be.
func file_bytes() -> int:
	return steps * RecordingFile.step_bytes(header) if header != null else 0


## A game that does not start is told by the job, on the page that asked for the recording.
func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	job = RLRecordingJob.new()
	var file := RecordingFile.new_path(runs_folder, scene)
	job.start(context, ModelLaunches.recording(scene, model, behavior, steps, file, is_slow), file, steps, not has_window())
	return []
