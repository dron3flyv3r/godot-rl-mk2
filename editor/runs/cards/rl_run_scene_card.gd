@tool
class_name RLRunSceneCard
extends RLRunGridCard
## Where a run trained: its scene, its behavior and algorithm, its agents, its workers' layout, how often its agents
## decide, and what in the project plays its models (the behaviors that hold a copy of one). The project is walked for
## that once per run, just after the run is shown.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const ProjectModels := preload("res://addons/godot_rl/editor/runs/project_models.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const ModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")

enum Row { SCENE, BEHAVIOR, AGENTS, WORKERS, DECISIONS, PLAYED_BY }

const CAPTIONS := {
	Row.SCENE: "Scene",
	Row.BEHAVIOR: "Behavior",
	Row.AGENTS: "Agents",
	Row.WORKERS: "Workers",
	Row.DECISIONS: "Decisions",
	Row.PLAYED_BY: "Played by",
}
const ORDER: Array[Row] = [Row.SCENE, Row.BEHAVIOR, Row.AGENTS, Row.WORKERS, Row.DECISIONS, Row.PLAYED_BY]
const NOT_PLAYED := "No behavior plays this run's models yet"
const SEPARATOR := " · "

## The project folder the "Played by" walk reads.
var project_root := "res://"

var _shown: RunEntry
## project root + run key -> the "Played by" text.
var _played_by_of := {}


func title() -> String:
	return "Scene"


func column() -> Column:
	return Column.RIGHT


func order() -> int:
	return 20


func follows_live_run() -> bool:
	return true


func fill(entry: RunEntry) -> void:
	var description: RLRunDescription = EntryReading.section(entry, RLRunDescription)
	var workers: RLRunWorkers = EntryReading.section(entry, RLRunWorkers)
	var size: RLRunUpdateSize = EntryReading.section(entry, RLRunUpdateSize)
	_show_row(Row.SCENE, entry.run.scene)
	_show_row(Row.BEHAVIOR, _behavior_text(entry.run.behavior, description))
	var agents := size.agents if size.agents > 0 else workers.agents
	_show_row(Row.AGENTS, str(agents) if agents > 0 else "")
	_show_row(Row.WORKERS, WorkerWords.layout(workers) if workers.has_workers() and not workers.calibrating else "")
	_show_row(Row.DECISIONS, _decisions_text(EntryReading.section(entry, RLRunShape)))
	if not grid.has_row(CAPTIONS[Row.PLAYED_BY]) or entry != _shown:
		grid.set_value(CAPTIONS[Row.PLAYED_BY], _played_by_of.get(_cache_key(entry), NOT_PLAYED))
	grid.arrange(ORDER, CAPTIONS)
	if entry != _shown:
		_shown = entry
		_fill_played_by.call_deferred(entry)


## The Played by row; filled once the project was walked (tests wait for it).
func played_by_text() -> String:
	return grid.value_of(CAPTIONS[Row.PLAYED_BY])


func _show_row(row: Row, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


func _cache_key(entry: RunEntry) -> String:
	return project_root + entry.key()


## The behaviors in the project that hold a copy of one of the run's models, each with its mode.
func _fill_played_by(entry: RunEntry) -> void:
	if entry != _shown or not grid.is_inside_tree():
		return
	if EntryReading.is_training(entry):
		grid.set_value(CAPTIONS[Row.PLAYED_BY], NOT_PLAYED)
		return
	var key := _cache_key(entry)
	if not _played_by_of.has(key):
		_played_by_of[key] = _played_by(entry.run)
	grid.set_value(CAPTIONS[Row.PLAYED_BY], _played_by_of[key])


func _played_by(run: RunFolder) -> String:
	var copies := ProjectModels.copies_of(run, project_root)
	if copies.is_empty():
		return NOT_PLAYED
	var dependencies := ProjectDependencies.scan(project_root)
	var players := PackedStringArray()
	for copy in copies:
		for user: ModelUser in ModelUsers.of(copy, dependencies):
			if user.is_behavior():
				players.append("%s (%s)" % [user.path.get_file(), user.summary()])
	return ", ".join(players) if not players.is_empty() else NOT_PLAYED


static func _behavior_text(behavior: String, description: RLRunDescription) -> String:
	return behavior + SEPARATOR + description.algorithm_label if not description.algorithm_label.is_empty() else behavior


## "15 per second, every 4 physics ticks"; empty when the run does not say.
static func _decisions_text(shape: RLRunShape) -> String:
	var per_second: Variant = shape.decisions_per_second()
	if per_second == null:
		return ""
	return "%s per second, every %d physics ticks" % [String.num(float(per_second), 1).trim_suffix(".0"), int(shape.decision_period)]
