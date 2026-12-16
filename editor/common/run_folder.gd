@tool
extends RefCounted
## One behavior's run folder, read for the editor: run.json (its status, the "run" description, the "progress" and
## any other section a callback wrote), the models (latest, best, best and completed per lesson), the checkpoints
## and the metrics file. The file names and keys are the C# RunFolder's. open() returns null for a folder without
## run.json; reload() reads run.json again. Preloaded, no class_name.

const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

const MODEL := "model.rlmodel"
const BEST := "best.rlmodel"
const METRICS := "metrics.bin"
const CHECKPOINTS := "checkpoints"
const RUN_JSON := "run.json"
const RUN_STATE := "checkpoints/run_state.rlckpt"
const MODEL_EXTENSION := ".rlmodel"
const BEST_OF_STAGE_PREFIX := "best_stage_"
const STAGE_COMPLETE_PREFIX := "stage_"
const STAGE_COMPLETE_SUFFIX := "_complete"
const CHECKPOINT_PREFIX := "update_"
const CHECKPOINT_EXTENSION := ".rlckpt"

enum RunStatus { RUNNING, FINISHED, STOPPED, FAILED }


class StatusKeys:
	const STATUS := "status"
	const UPDATED := "updated"
	const FINISH_REASON := "finish_reason"
	const FINISHED_BY := "finished_by"
	const FINISHED_BY_TYPE := "finished_by_type"
	const FINISHED_DETAIL := "finished_detail"


class RunKeys:
	const SECTION := "run"
	const NAME := "name"
	const BEHAVIOR := "behavior"
	const SCENE := "scene"
	const SEED := "seed"
	const STARTED := "started"
	const ALGORITHM := "algorithm"
	const ALGORITHM_LABEL := "algorithm_label"
	const ALGORITHM_SETTINGS := "algorithm_settings"


class ProgressKeys:
	const SECTION := "progress"
	const STEPS := "steps"
	const BUDGET := "budget"
	const UPDATES := "updates"
	const EPISODES := "episodes"
	const ELAPSED_SECONDS := "elapsed_seconds"
	const STEPS_PER_SECOND := "steps_per_second"
	const REWARD := "reward"
	const BEST_REWARD := "best_reward"
	const BEST_STEP := "best_step"
	const LESSON := "lesson"
	const LESSONS := "lessons"


var path := ""
var status: RunStatus = RunStatus.RUNNING
## When run.json was last written (ISO 8601, UTC).
var updated := ""
## A SessionStatus.FinishKind once the run ended, else null.
var finish_reason: Variant = null
var finished_by := ""
var finished_detail := ""

var run_name := ""
var behavior := ""
var scene := ""
var seed: Variant = null
var started := ""
## The algorithm's id ("ppo"), label ("PPO") and every setting, as its schema wrote them.
var algorithm := ""
var algorithm_label := ""
var algorithm_settings := {}

var steps := 0
var budget: Variant = null
var updates := 0
var episodes := 0
var elapsed_seconds := 0.0
var steps_per_second: Variant = null
var reward: Variant = null
var best_reward: Variant = null
var best_step := 0
var lesson: Variant = null
var lessons := 0

var _json := {}


static func open(folder: String) -> RefCounted:
	if not FileAccess.file_exists(folder.path_join(RUN_JSON)):
		return null
	var run: RefCounted = load("res://addons/godot_rl/editor/common/run_folder.gd").new()
	run.path = folder
	return run if run.reload() else null


## Reads run.json again; false when it cannot be read (it is replaced atomically, so this is rare).
func reload() -> bool:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path.path_join(RUN_JSON)))
	if not data is Dictionary:
		return false
	_json = data
	status = _enum_of(RunStatus, _json.get(StatusKeys.STATUS, ""), RunStatus.RUNNING)
	updated = _text(_json, StatusKeys.UPDATED, "")
	finish_reason = _enum_of(SessionStatus.FinishKind, _json[StatusKeys.FINISH_REASON], null) if _json.has(StatusKeys.FINISH_REASON) else null
	finished_by = _text(_json, StatusKeys.FINISHED_BY, "")
	finished_detail = _text(_json, StatusKeys.FINISHED_DETAIL, "")
	var run := section(RunKeys.SECTION)
	run_name = _text(run, RunKeys.NAME, path.get_base_dir().get_file())
	behavior = _text(run, RunKeys.BEHAVIOR, path.get_file())
	scene = _text(run, RunKeys.SCENE, "")
	seed = _whole_or_null(run.get(RunKeys.SEED))
	started = _text(run, RunKeys.STARTED, "")
	algorithm = _text(run, RunKeys.ALGORITHM, "")
	algorithm_label = _text(run, RunKeys.ALGORITHM_LABEL, algorithm)
	algorithm_settings = run.get(RunKeys.ALGORITHM_SETTINGS, {})
	var progress := section(ProgressKeys.SECTION)
	steps = int(progress.get(ProgressKeys.STEPS, 0))
	budget = _whole_or_null(progress.get(ProgressKeys.BUDGET))
	updates = int(progress.get(ProgressKeys.UPDATES, 0))
	episodes = int(progress.get(ProgressKeys.EPISODES, 0))
	elapsed_seconds = float(progress.get(ProgressKeys.ELAPSED_SECONDS, 0.0))
	steps_per_second = progress.get(ProgressKeys.STEPS_PER_SECOND)
	reward = progress.get(ProgressKeys.REWARD)
	best_reward = progress.get(ProgressKeys.BEST_REWARD)
	best_step = int(progress.get(ProgressKeys.BEST_STEP, 0))
	lesson = _whole_or_null(progress.get(ProgressKeys.LESSON))
	lessons = int(progress.get(ProgressKeys.LESSONS, 0))
	return true


## A section of run.json by its name (a callback's own section); empty when absent.
func section(name: String) -> Dictionary:
	var value: Variant = _json.get(name)
	return value if value is Dictionary else {}


func is_running() -> bool:
	return status == RunStatus.RUNNING


## Seconds since run.json was last written; a RUNNING run that has not been written for long has likely died.
func seconds_since_update() -> float:
	if updated.is_empty():
		return INF
	return Time.get_unix_time_from_system() - Time.get_unix_time_from_datetime_string(updated.left(19))


## Every model file the run kept, latest first, then the best, then per lesson in lesson order.
func models() -> Array[RunModel]:
	var found: Array[RunModel] = []
	if FileAccess.file_exists(of(MODEL)):
		found.append(RunModel.new(RunModel.ModelKind.LATEST, of(MODEL)))
	if FileAccess.file_exists(of(BEST)):
		found.append(RunModel.new(RunModel.ModelKind.BEST, of(BEST)))
	var per_lesson: Array[RunModel] = []
	for file in DirAccess.get_files_at(path):
		var number := _number_between(file, BEST_OF_STAGE_PREFIX, MODEL_EXTENSION)
		if number != null:
			per_lesson.append(RunModel.new(RunModel.ModelKind.BEST_OF_LESSON, of(file), number))
			continue
		number = _number_between(file, STAGE_COMPLETE_PREFIX, STAGE_COMPLETE_SUFFIX + MODEL_EXTENSION)
		if number != null:
			per_lesson.append(RunModel.new(RunModel.ModelKind.LESSON_COMPLETE, of(file), number))
	per_lesson.sort_custom(func(a: RunModel, b: RunModel) -> bool:
		return a.lesson < b.lesson or (a.lesson == b.lesson and a.kind < b.kind))
	found.append_array(per_lesson)
	return found


## The checkpoint files, oldest update first.
func checkpoints() -> PackedStringArray:
	var by_update := {}
	var folder := of(CHECKPOINTS)
	if DirAccess.dir_exists_absolute(folder):
		for file in DirAccess.get_files_at(folder):
			var update: Variant = _number_between(file, CHECKPOINT_PREFIX, CHECKPOINT_EXTENSION)
			if update != null:
				by_update[update] = folder.path_join(file)
	var updates_ := by_update.keys()
	updates_.sort()
	var paths := PackedStringArray()
	for update in updates_:
		paths.append(by_update[update])
	return paths


## The newest checkpoint (where a resume continues), or empty.
func newest_checkpoint() -> String:
	var all := checkpoints()
	return all[all.size() - 1] if not all.is_empty() else ""


func metrics_path() -> String:
	return of(METRICS)


func of(name: String) -> String:
	return path.path_join(name)


## The run folder this behavior folder belongs to (what a resume continues).
func run_path() -> String:
	return path.get_base_dir()


static func _number_between(file: String, prefix: String, suffix: String) -> Variant:
	if not file.begins_with(prefix) or not file.ends_with(suffix):
		return null
	var digits := file.substr(prefix.length(), file.length() - prefix.length() - suffix.length())
	return int(digits) if digits.is_valid_int() else null


## A text value of run.json; JSON null (a value left unknown) reads as the fallback.
static func _text(data: Dictionary, key: String, fallback := "") -> String:
	var value: Variant = data.get(key)
	return fallback if value == null else String(value)


static func _whole_or_null(value: Variant) -> Variant:
	return int(value) if value != null else null


## The enum value whose snake_case id (as C# RunFolder.IdOf writes it) is `id`.
static func _enum_of(names: Dictionary, id: Variant, fallback: Variant) -> Variant:
	if id == null:
		return fallback
	var key := String(id).to_upper()
	return names[key] if names.has(key) else fallback
