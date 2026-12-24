@tool
class_name RLRunSceneCard
extends RLRunGridCard
## Where a run trained: its scene, its behavior and algorithm, its agents, its workers' layout, how often its agents
## decide, and what in the project plays its models (the behaviors that hold a copy of one). The project
## (context.project_root) is walked for that just after a run is shown, again only once the run was read again (its
## RLRunEntry.revision grew: the runs were refreshed, an action changed files on disk).

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const ProjectModels := preload("res://addons/godot_rl/editor/runs/project_models.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const RLModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")

enum RLRow { SCENE, BEHAVIOR, AGENTS, WORKERS, DECISIONS, PLAYED_BY }

const CAPTIONS := {
	RLRow.SCENE: "Scene",
	RLRow.BEHAVIOR: "Behavior",
	RLRow.AGENTS: "Agents",
	RLRow.WORKERS: "Workers",
	RLRow.DECISIONS: "Decisions",
	RLRow.PLAYED_BY: "Played by",
}
const ORDER: Array[RLRow] = [RLRow.SCENE, RLRow.BEHAVIOR, RLRow.AGENTS, RLRow.WORKERS, RLRow.DECISIONS, RLRow.PLAYED_BY]
const NOT_PLAYED := "No behavior plays this run's models yet"
const SEPARATOR := " · "


## What a walk of the project found for a run as it was then.
class RLPlayedBy:
	var revision := -1
	var project_root := ""
	var text := ""


var _context: RLEditorContext
var _shown: RLRunEntry
var _shown_revision := -1
## Run key -> what the project's last walk for the run found (PlayedBy).
var _played_by_of := {}


func title() -> String:
	return "Scene"


func column() -> RLColumn:
	return RLColumn.RIGHT


func order() -> int:
	return 20


func build_body(context: RLEditorContext) -> Control:
	_context = context
	return super(context)


func show(entry: RLRunEntry) -> void:
	var description: RLRunDescription = entry.section(RLRunDescription)
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	var size: RLRunUpdateSize = entry.section(RLRunUpdateSize)
	_show_row(RLRow.SCENE, entry.run.scene)
	_show_row(RLRow.BEHAVIOR, _behavior_text(entry.run.behavior, description))
	var agents := size.agents if size.agents > 0 else workers.agents
	_show_row(RLRow.AGENTS, str(agents) if agents > 0 else "")
	_show_row(RLRow.WORKERS, WorkerWords.layout(workers) if workers.has_workers() and not workers.calibrating else "")
	_show_row(RLRow.DECISIONS, _decisions_text(entry.section(RLRunShape)))
	if not grid.has_row(CAPTIONS[RLRow.PLAYED_BY]) or entry != _shown:
		grid.set_value(CAPTIONS[RLRow.PLAYED_BY], _cached(entry) if _cached(entry) != null else NOT_PLAYED)
	grid.arrange(ORDER, CAPTIONS)
	if entry != _shown or entry.revision != _shown_revision:
		_shown = entry
		_shown_revision = entry.revision
		_fill_played_by.call_deferred(entry)


## The Played by row; filled once the project was walked (tests wait for it).
func played_by_text() -> String:
	return grid.value_of(CAPTIONS[RLRow.PLAYED_BY])


func _show_row(row: RLRow, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


## The "Played by" text of the project's last walk for `entry` as it is now; null when there is none.
func _cached(entry: RLRunEntry) -> Variant:
	var cached: RLPlayedBy = _played_by_of.get(entry.key())
	if cached != null and cached.revision == entry.revision and cached.project_root == _context.project_root:
		return cached.text
	return null


## The behaviors in the project that hold a copy of one of the run's models, each with its mode.
func _fill_played_by(entry: RLRunEntry) -> void:
	if entry != _shown or not grid.is_inside_tree():
		return
	if entry.is_live():
		grid.set_value(CAPTIONS[RLRow.PLAYED_BY], NOT_PLAYED)
		return
	if _cached(entry) == null:
		var found := RLPlayedBy.new()
		found.revision = entry.revision
		found.project_root = _context.project_root
		found.text = _played_by(entry.run)
		_played_by_of[entry.key()] = found
	grid.set_value(CAPTIONS[RLRow.PLAYED_BY], _cached(entry))


func _played_by(run: RLRunFolder) -> String:
	var copies := ProjectModels.copies_of(run, _context.project_root)
	if copies.is_empty():
		return NOT_PLAYED
	var dependencies := RLProjectDependencies.scan(_context.project_root)
	var players := PackedStringArray()
	for copy in copies:
		for user: RLModelUser in ModelUsers.of(copy, dependencies):
			if user.is_behavior():
				players.append("%s (%s)" % [user.path.get_file(), user.summary()])
	return ", ".join(players) if not players.is_empty() else NOT_PLAYED


static func _behavior_text(behavior: String, description: RLRunDescription) -> String:
	return behavior + SEPARATOR + description.algorithm_label if not description.algorithm_label.is_empty() else behavior


## "15 per second, every 4 physics ticks"; empty when the run does not say.
static func _decisions_text(shape: RLRunShape) -> String:
	if shape.on_request:
		return "when the game asks"
	var per_second: Variant = shape.decisions_per_second()
	if per_second == null:
		return ""
	return "%s per second, every %d physics ticks" % [String.num(float(per_second), 1).trim_suffix(".0"), int(shape.decision_period)]
