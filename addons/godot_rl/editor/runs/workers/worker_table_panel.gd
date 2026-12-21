@tool
extends ScrollContainer
## The body of the Workers card of the Workers tab (RLWorkerTableCard): every worker in a full-width table (copies,
## state, steps per second, policy version, restarts). A view too narrow for the table scrolls it sideways rather than
## widening the screen. Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const TextTable := preload("res://addons/godot_rl/editor/runs/live/text_table.gd")

const HEADERS := ["Worker", "Copies", "State", "Steps/s", "Policy", "Restarts"]
const NUMERIC: Array[int] = [0, 1, 3, 4, 5]

var table: TextTable


func _init() -> void:
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	table = TextTable.new(PackedStringArray(HEADERS), NUMERIC)
	table.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(table)


func show_entry(entry: RunEntry) -> void:
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	var rows: Array[TextTable.Row] = []
	for row in workers.rows:
		rows.append(TextTable.Row.of(PackedStringArray([str(row.id), WorkerWords.copies(row), WorkerWords.phase(row, workers),
				WorkerWords.steps_per_second(row), WorkerWords.policy(row, workers), WorkerWords.restarts(row)]), _tone_of(row)))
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
