@tool
extends ScrollContainer
## The body of the Workers card of the Workers tab (RLWorkerTableCard): every worker in a full-width table (copies,
## state, steps per second, policy version, restarts). A view too narrow for the table scrolls it sideways rather than
## widening the screen. Preloaded, no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const RLTextTable := preload("res://addons/godot_rl/editor/runs/live/text_table.gd")

const HEADERS := ["Worker", "Copies", "State", "Steps/s", "Policy", "Restarts"]
const NUMERIC: Array[int] = [0, 1, 3, 4, 5]

var table: RLTextTable


func _init() -> void:
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	table = RLTextTable.new(PackedStringArray(HEADERS), NUMERIC)
	table.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(table)


func show_entry(entry: RLRunEntry) -> void:
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	var rows: Array[RLTextTable.RLRow] = []
	for row in workers.rows:
		rows.append(RLTextTable.RLRow.of(PackedStringArray([str(row.id), WorkerWords.copies(row), WorkerWords.phase(row, workers),
				WorkerWords.steps_per_second(row), WorkerWords.policy(row, workers), WorkerWords.restarts(row)]), _tone_of(row)))
	table.set_rows(rows)


static func _tone_of(row: RLRunWorkers.RLWorker) -> RLTextTable.RLTone:
	match row.phase:
		RLRunWorkers.Phase.RESTARTING:
			return RLTextTable.RLTone.WARNING
		RLRunWorkers.Phase.GAVE_UP:
			return RLTextTable.RLTone.ERROR
		RLRunWorkers.Phase.WAITING:
			return RLTextTable.RLTone.DIM
	return RLTextTable.RLTone.NORMAL
