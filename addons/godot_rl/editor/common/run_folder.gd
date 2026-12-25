@tool
extends RefCounted
## One behavior's run folder, read for the editor: run.json (its status and its sections, read typed with
## section(RLRunProgress) and the like), the models (latest, best, best and completed per lesson), the checkpoints
## and the metrics file. The file names and keys are the C# RunFolder's. open() returns null for a folder without
## run.json; reload() reads run.json again. A run whose run.json says it is running but has not been written for
## RLLiveness.SILENCE_SECONDS died without saying so: it is interrupted, not live. Preloaded, no class_name.

const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const RLRunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunModelKinds := preload("res://addons/godot_rl/editor/common/run_model_kinds.gd")
const RLRunSections := preload("res://addons/godot_rl/runtime/training/sections/run_sections.gd")

const MODEL := "model.rlmodel"
const BEST := "best.rlmodel"
const METRICS := "metrics.bin"
const CHECKPOINTS := "checkpoints"
const RUN_JSON := "run.json"
const RUN_STATE := "checkpoints/run_state.rlckpt"
## A folder per long-term checkpoint, named by the seconds the run had trained.
const LONG_TERM := "checkpoints/long_term"
const MODEL_EXTENSION := ".rlmodel"
const BEST_OF_STAGE_PREFIX := "best_stage_"
const STAGE_COMPLETE_PREFIX := "stage_"
const STAGE_COMPLETE_SUFFIX := "_complete"
const CHECKPOINT_PREFIX := "update_"
const CHECKPOINT_EXTENSION := ".rlckpt"

enum RLRunStatus { RUNNING, FINISHED, STOPPED, FAILED }


class RLStatusKeys:
	const STATUS := "status"
	const UPDATED := "updated"
	const FINISH_REASON := "finish_reason"
	const FINISHED_BY := "finished_by"
	const FINISHED_BY_TYPE := "finished_by_type"
	const FINISHED_DETAIL := "finished_detail"


## How the editor tells a live run from one whose game died: a reading rule of the editor's own, not mirrored in C#
## (the C# RunFolder rewrites run.json after every update).
class RLLiveness:
	const SILENCE_SECONDS := 120.0


var path := ""
var status: RLRunStatus = RLRunStatus.RUNNING
## When run.json was last written (ISO 8601, UTC).
var updated := ""
## A RLSessionStatus.FinishKind once the run ended, else null.
var finish_reason: Variant = null
var finished_by := ""
var finished_detail := ""

## The run's name (its run folder's name when it has none), its behavior (the folder's name when unknown) and the
## scene it trained, from the "run" section.
var run_name := ""
## The run's name as a list shows it: the run library sets it (RunNames.shorten_all, over all its runs); a folder read
## on its own shows its whole name.
var short_name := ""
var behavior := ""
var scene := ""
## How many times run.json read differently from the time before: what changed it is read again.
var reads_changed := 0

var _json := {}
var _sections: RLRunSections


static func open(folder: String) -> RefCounted:
	if not FileAccess.file_exists(folder.path_join(RUN_JSON)):
		return null
	var run: RefCounted = load("res://addons/godot_rl/editor/common/run_folder.gd").new()
	run.path = folder
	return run if run.reload() else null


## Whether `other`'s run.json read the same as this one's.
func reads_like(other: RefCounted) -> bool:
	return other._json == _json


## Reads run.json again; false when it cannot be read (it is replaced atomically, so this is rare).
func reload() -> bool:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path.path_join(RUN_JSON)))
	if not data is Dictionary:
		return false
	if data != _json:
		reads_changed += 1
	_json = data
	status = _enum_of(RLRunStatus, _json.get(RLStatusKeys.STATUS, ""), RLRunStatus.RUNNING)
	updated = _text(_json, RLStatusKeys.UPDATED, "")
	finish_reason = _enum_of(RLSessionStatus.FinishKind, _json[RLStatusKeys.FINISH_REASON], null) if _json.has(RLStatusKeys.FINISH_REASON) else null
	finished_by = _text(_json, RLStatusKeys.FINISHED_BY, "")
	finished_detail = _text(_json, RLStatusKeys.FINISHED_DETAIL, "")
	_sections = RLRunSections.new(_json)
	var description: RLRunDescription = section(RLRunDescription)
	run_name = description.run_name if not description.run_name.is_empty() else path.get_base_dir().get_file()
	if short_name.is_empty():
		short_name = run_name
	behavior = description.behavior if not description.behavior.is_empty() else path.get_file()
	scene = description.scene
	return true


## The section `reader` reads (an RLRunSection script: RLRunDescription, RLRunProgress, RLRunShape or a
## callback's own), filled from run.json.
func section(reader: Script) -> RLRunSection:
	return _sections.of(reader)


## What run.json says; a run that died without saying so says it too (see is_live).
func is_running() -> bool:
	return status == RLRunStatus.RUNNING


## Still training: run.json says so and was written within RLLiveness.SILENCE_SECONDS.
func is_live() -> bool:
	return is_running() and seconds_since_update() < RLLiveness.SILENCE_SECONDS


## Says it is running but stopped writing: its game died without saying so.
func is_interrupted() -> bool:
	return is_running() and not is_live()


## Seconds since run.json was last written.
func seconds_since_update() -> float:
	if updated.is_empty():
		return INF
	return Time.get_unix_time_from_system() - Time.get_unix_time_from_datetime_string(updated.left(19))


## Every model file the run kept: each kind's models, the kinds in their order.
func models() -> Array[RLRunModel]:
	var found: Array[RLRunModel] = []
	for kind in RunModelKinds.all():
		found.append_array(kind.models_in(path))
	return found


## The checkpoint files, oldest update first.
func checkpoints() -> PackedStringArray:
	return checkpoints_in(path)


## The checkpoint files of the behavior folder `behavior_folder`, oldest update first.
static func checkpoints_in(behavior_folder: String) -> PackedStringArray:
	var by_update := {}
	var folder := behavior_folder.path_join(CHECKPOINTS)
	if DirAccess.dir_exists_absolute(folder):
		for file in DirAccess.get_files_at(folder):
			var update: Variant = number_between(file, CHECKPOINT_PREFIX, CHECKPOINT_EXTENSION)
			if update != null:
				by_update[update] = folder.path_join(file)
	var updates_ := by_update.keys()
	updates_.sort()
	var paths := PackedStringArray()
	for update in updates_:
		paths.append(by_update[update])
	return paths


## The folders of the run's long-term checkpoints, newest first; one still being written is left out.
func long_term_folders() -> PackedStringArray:
	var folder := run_path().path_join(LONG_TERM)
	if not DirAccess.dir_exists_absolute(folder):
		return PackedStringArray()
	var trained: Array[int] = []
	for name in DirAccess.get_directories_at(folder):
		if name.is_valid_int():
			trained.append(name.to_int())
	trained.sort()
	trained.reverse()
	return PackedStringArray(trained.map(func(seconds: int) -> String: return folder.path_join(str(seconds))))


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


## The whole number written between [param prefix] and [param suffix] in a file name, or null when there is none.
static func number_between(file: String, prefix: String, suffix: String) -> Variant:
	if not file.begins_with(prefix) or not file.ends_with(suffix):
		return null
	var digits := file.substr(prefix.length(), file.length() - prefix.length() - suffix.length())
	if not digits.is_valid_int():
		return null
	return int(digits)


## A text value of run.json; JSON null (a value left unknown) reads as the fallback.
static func _text(data: Dictionary, key: String, fallback := "") -> String:
	var value: Variant = data.get(key)
	return fallback if value == null else String(value)


## The enum value whose snake_case id (as C# RunFolder.IdOf writes it) is `id`.
static func _enum_of(names: Dictionary, id: Variant, fallback: Variant) -> Variant:
	if id == null:
		return fallback
	var key := String(id).to_upper()
	return names[key] if names.has(key) else fallback
