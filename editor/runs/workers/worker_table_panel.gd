@tool
extends VBoxContainer
## The Workers card of the Workers tab: every worker in a full-width table (copies, state, steps per second, policy
## version, restarts), with the round or the learner's update in the header. Preloaded, no class_name.

const LiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const TextTable := preload("res://addons/godot_rl/editor/runs/live/text_table.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")

const HEADING := "Workers"
const HEADERS := ["Worker", "Copies", "State", "Steps/s", "Policy", "Restarts"]
const NUMERIC: Array[int] = [0, 1, 3, 4, 5]

var header: SectionHeader
var table: TextTable


func _init() -> void:
	header = SectionHeader.new(HEADING)
	add_child(header)
	table = TextTable.new(PackedStringArray(HEADERS), NUMERIC)
	add_child(table)


func show_run(run: LiveRun) -> void:
	var workers: RLRunWorkers = run.section(RLRunWorkers)
	visible = not workers.rows.is_empty()
	header.hint = "" if workers.calibrating or workers.rows.is_empty() else WorkerWords.round_line(workers)
	var rows: Array[TextTable.Row] = []
	for row in workers.rows:
		rows.append(TextTable.Row.of(PackedStringArray([str(row.id), WorkerWords.copies(row), WorkerWords.phase(row, workers),
				WorkerWords.steps_per_second(row), WorkerWords.policy(row), WorkerWords.restarts(row)]), _tone_of(row)))
	table.set_rows(rows)


static func _tone_of(row: RLRunWorkers.Worker) -> TextTable.Tone:
	match row.phase:
		RLRunWorkers.Phase.RESTARTING:
			return TextTable.Tone.WARNING
		RLRunWorkers.Phase.GAVE_UP:
			return TextTable.Tone.ERROR
		RLRunWorkers.Phase.WAITING:
			return TextTable.Tone.DIM
	return TextTable.Tone.NORMAL
