@tool
extends RLPlan
## What the Record dialog does when confirmed, as data: run a scene with a model and write what its agents see. Preloaded, no class_name.

const ModelLaunches := preload("res://addons/godot_rl/editor/common/model_launches.gd")
const RecordingSize := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_size.gd")
const RLRecordingJob := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_job.gd")

const NO_DOTNET := "Open this project in the .NET version of Godot to record."
const NOT_BUILT := "The C# project is not built yet. Press Build at the top right of the editor."
const NO_SCENE := "No scene of this project has an agent with the behavior %s. Choose the scene to record."
const NO_NAMED_SCENE := "Choose the scene to record."
const SCENE_GONE := "%s cannot be opened."
const MODEL_GONE := "This model cannot be read. Choose another."
const GAME_RUNS := "A game is running. Stop it to record."

var has_dotnet := true
var is_built := true
var is_game_running := false
var scene := ""
## The model file, and what it says; null when it cannot be read.
var model := ""
var header: RLModelHeader
## The behavior the model was trained as, and whether agents of the scene are known to have it. The model may also play others it fits.
var behavior := ""
var has_behavior := false
## When the recording ends: after so many steps, or, when it is not 0, after so many whole episodes.
var steps := 0
var episodes := 0
var is_window_needed := false
var shows_window := false
## At the speed the game is played at, to watch it.
var is_slow := false
var runs_folder := ""
## What was started, after perform().
var job: RLRecordingJob


func problem() -> String:
	if not has_dotnet:
		return NO_DOTNET
	if not is_built:
		return NOT_BUILT
	if header == null:
		return MODEL_GONE
	if scene.is_empty():
		return NO_SCENE % behavior if not behavior.is_empty() else NO_NAMED_SCENE
	if not ResourceLoader.exists(scene, "PackedScene"):
		return SCENE_GONE % scene.get_file()
	return GAME_RUNS if is_game_running else ""


func has_window() -> bool:
	return shows_window or is_slow or is_window_needed


## About how large `for_steps` steps are in the file.
func bytes_of(for_steps: int) -> int:
	return for_steps * RecordingSize.of_step(header) if header != null else 0


## A game that does not start is told by the job, on the page that asked for the recording.
func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	job = RLRecordingJob.new()
	job.start(context, ModelLaunches.recording(scene, model, _options(), runs_folder), not has_window())
	return []


func _options() -> RLRecordOptions:
	var options := RLRecordOptions.new()
	options.steps = steps
	options.episodes = episodes
	options.behavior = behavior if has_behavior else ""
	options.real_time = is_slow
	return options
