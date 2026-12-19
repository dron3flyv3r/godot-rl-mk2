@tool
class_name RLLiveWorkersSection
extends RLLiveSection
## The workers of a multi-process run: the layout and where it came from (with Recalibrate, and Fix this layout, which writes
## the run's layout into the RLMultiProcess node as Fixed numbers), a row per worker (copies, state, steps per second,
## policy version, restarts), the round or the learner's update, what Auto's step floor held back, what a restart dropped and a
## worker that gave up. While the layout is measured it shows the trials so far instead. Shown only for a run with workers;
## everything it says is worded by WorkerWords from the run's RLRunWorkers.

const WorkerWords := preload("res://addons/godot_rl/editor/live/worker_words.gd")
const TextTable := preload("res://addons/godot_rl/editor/live/text_table.gd")
const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const WorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")
const WorkersScene := preload("res://addons/godot_rl/editor/launcher/workers_scene.gd")
const MultiProcessNode := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd")

## More rows than this end in "… n more".
const MAX_ROWS := 8
const RECALIBRATE := "Recalibrate"
const RECALIBRATE_HINT := "Measure the layout again before the next run. The run that goes now keeps its layout."
const ALLOW_LARGER := "Allow larger updates"
const ALLOW_LARGER_HINT := "Selects the RLMultiProcess node: turn Allow Larger Updates on there."
const NO_NODE_HINT := "The open scene is not the one that trains, so its RLMultiProcess node cannot be selected."
const FIX_NO_NODE_HINT := "Open the scene that trains (%s) to write this layout into its RLMultiProcess node."
const BEST := "best so far"
const MEASURING := "measuring…"
const FAILED := "failed"
const SHOW_OUTPUT := "Show Output"
const SHOW_OUTPUT_HINT := "Opens the editor's Output panel, where the worker's last lines are printed as \"worker n: …\"."
const NO_OUTPUT_HINT := "This editor has no Output panel to open: look for the \"worker n: …\" lines in the Output panel."

var layout_label: Label
var recalibrate_button: Button
var fix_button: Button
var origin_label: Label
var status_label: Label
var trials: TextTable
var trials_note: Label
var floor_box: InfoBox
var allow_larger_button: Button
var table: TextTable
var more_label: Label
var round_label: Label
var notes_box: InfoBox
var show_output_button: Button

var _context: RLEditorContext
var _choice: RefCounted
## The layout Fix this layout writes: [workers, copies] of the run shown, or empty.
var _shown_layout: Array[int] = []


func title() -> String:
	return "Workers"


func order() -> int:
	return 20


func icon_name() -> StringName:
	return &"Groups"


func is_relevant(run: LiveRun) -> bool:
	return (run.section(RLRunWorkers) as RLRunWorkers).has_workers()


func build(context: RLEditorContext) -> Control:
	layout_label = Label.new()
	recalibrate_button = Button.new()
	fix_button = Button.new()
	origin_label = Label.new()
	status_label = Label.new()
	trials = TextTable.new(PackedStringArray(["Layout", "Steps/s", "vs 1 process"]), [1, 2])
	trials_note = Label.new()
	floor_box = InfoBox.new()
	allow_larger_button = Button.new()
	table = TextTable.new(PackedStringArray(["#", "Copies", "State", "Steps/s", "Policy", "Restarts"]), [0, 1, 3, 4, 5])
	more_label = Label.new()
	round_label = Label.new()
	notes_box = InfoBox.new()
	show_output_button = Button.new()
	_context = context
	_choice = WorkersChoice.of(context)
	var column := VBoxContainer.new()
	var top := HBoxContainer.new()
	layout_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	layout_label.clip_text = true
	layout_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	top.add_child(layout_label)
	recalibrate_button.text = RECALIBRATE
	recalibrate_button.toggle_mode = true
	recalibrate_button.tooltip_text = RECALIBRATE_HINT
	recalibrate_button.toggled.connect(func(pressed: bool) -> void: _choice.recalibrate = pressed)
	_choice.changed.connect(_sync_recalibrate)
	top.add_child(recalibrate_button)
	fix_button.text = MultiProcessNode.FIX_LAYOUT
	fix_button.pressed.connect(_fix_layout)
	top.add_child(fix_button)
	column.add_child(top)
	column.add_child(origin_label)
	column.add_child(status_label)
	column.add_child(trials)
	trials_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(trials_note)
	column.add_child(floor_box)
	allow_larger_button.text = ALLOW_LARGER
	allow_larger_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	allow_larger_button.pressed.connect(_select_node)
	column.add_child(allow_larger_button)
	column.add_child(table)
	column.add_child(more_label)
	round_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(round_label)
	column.add_child(notes_box)
	show_output_button.text = SHOW_OUTPUT
	show_output_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	show_output_button.pressed.connect(_show_output)
	column.add_child(show_output_button)
	_sync_recalibrate()
	return column


func show_run(run: LiveRun) -> void:
	var workers: RLRunWorkers = run.section(RLRunWorkers)
	var size: RLRunUpdateSize = run.section(RLRunUpdateSize)
	var calibrating := workers.calibrating
	_text(layout_label, WorkerWords.layout(workers) if not calibrating else "")
	layout_label.tooltip_text = layout_label.text
	recalibrate_button.visible = not calibrating
	_show_fix(run, workers)
	_text(origin_label, WorkerWords.origin(workers) if not calibrating else "")
	for label in [origin_label, trials_note, more_label, round_label]:
		_tint(label, RLTheme.dim_text(label))
	_show_status(workers)
	_show_trials(workers)
	_show_floor(workers, size)
	_show_table(workers)
	_show_round(workers)
	_show_notes(workers)


func _show_fix(run: LiveRun, workers: RLRunWorkers) -> void:
	var known := not workers.calibrating and workers.workers != null and workers.copies != null
	fix_button.visible = known
	_shown_layout.clear()
	if not known:
		return
	_shown_layout.append_array([int(workers.workers), int(workers.copies)])
	var scene := run.description().scene
	var refusal := MultiProcessNode.fix_refusal(_node_of(scene), FIX_NO_NODE_HINT % scene)
	fix_button.disabled = not refusal.is_empty()
	fix_button.tooltip_text = MultiProcessNode.FIX_LAYOUT_HINT if refusal.is_empty() else refusal


## The RLMultiProcess node of the edited scene when it is `scene`, the one the run trains; else null.
func _node_of(scene: String) -> Node:
	return WorkersScene.find_in_edited(_context) if not scene.is_empty() and scene == _context.edited_scene_path() else null


func _show_status(workers: RLRunWorkers) -> void:
	var text := ""
	if workers.calibrating:
		text = WorkerWords.SEPARATOR.join([WorkerWords.calibrating(workers), RunText.duration(workers.elapsed)])
	elif workers.updating:
		text = WorkerWords.round_line(workers)
	_text(status_label, text)
	_tint(status_label, RLTheme.accent(status_label))


func _show_trials(workers: RLRunWorkers) -> void:
	trials.visible = workers.calibrating
	trials_note.visible = workers.calibrating
	if not workers.calibrating:
		return
	var best := 0
	for i in workers.results.size():
		if workers.results[i].speedup > workers.results[best].speedup:
			best = i
	var rows: Array[TextTable.Row] = []
	for i in workers.results.size():
		var result := workers.results[i]
		var layout := WorkerWords.trial_layout(result.workers, result.copies)
		if not result.failure.is_empty():
			rows.append(TextTable.Row.of(PackedStringArray([layout + WorkerWords.SEPARATOR + FAILED, WorkerWords.NONE, ""]),
					TextTable.Tone.WARNING))
			continue
		if i == best:
			layout += WorkerWords.SEPARATOR + BEST
		rows.append(TextTable.Row.of(PackedStringArray([layout, WorkerWords.rate(result.steps_per_second),
				WorkerWords.speedup(result.speedup)]), TextTable.Tone.ACCENT if i == best else TextTable.Tone.NORMAL))
	if workers.measuring.size() == 2:
		rows.append(TextTable.Row.of(PackedStringArray([
				WorkerWords.trial_layout(workers.measuring[0], workers.measuring[1]) + WorkerWords.SEPARATOR + MEASURING,
				WorkerWords.NONE, ""]), TextTable.Tone.DIM))
	trials.set_rows(rows)
	_text(trials_note, "Training starts with the best layout. It is kept for this scene on this machine until the agents, sensors or network change.")


func _show_floor(workers: RLRunWorkers, size: RLRunUpdateSize) -> void:
	var note := WorkerWords.floor_note(workers, size)
	floor_box.visible = not note.is_empty()
	allow_larger_button.visible = not note.is_empty()
	if note.is_empty():
		return
	floor_box.set_lines([InfoBox.Line.of(note, InfoBox.Tone.DIM)])
	var node := WorkersScene.find_in_edited(_context)
	allow_larger_button.disabled = node == null
	allow_larger_button.tooltip_text = ALLOW_LARGER_HINT if node != null else NO_NODE_HINT


func _show_table(workers: RLRunWorkers) -> void:
	table.visible = not workers.rows.is_empty()
	more_label.visible = workers.rows.size() > MAX_ROWS
	if workers.rows.is_empty():
		return
	var rows: Array[TextTable.Row] = []
	for row in workers.rows.slice(0, MAX_ROWS):
		rows.append(TextTable.Row.of(PackedStringArray([str(row.id), WorkerWords.copies(row), WorkerWords.phase(row, workers),
				WorkerWords.steps_per_second(row), WorkerWords.policy(row), WorkerWords.restarts(row)]), _tone_of(row)))
	table.set_rows(rows)
	_text(more_label, "… %d more" % (workers.rows.size() - MAX_ROWS))


func _show_round(workers: RLRunWorkers) -> void:
	var text := "" if workers.calibrating or workers.updating or workers.rows.is_empty() else WorkerWords.round_line(workers)
	round_label.visible = not text.is_empty()
	_text(round_label, text)


func _show_notes(workers: RLRunWorkers) -> void:
	var lines: Array[InfoBox.Line] = []
	for note in WorkerWords.notes(workers):
		lines.append(InfoBox.Line.of(note, InfoBox.Tone.WARNING))
	var reproducible := WorkerWords.not_reproducible(workers)
	if not reproducible.is_empty():
		lines.append(InfoBox.Line.of(reproducible, InfoBox.Tone.WARNING))
	var isolation := WorkerWords.isolation(workers)
	if not isolation.is_empty():
		lines.append(InfoBox.Line.of(isolation, InfoBox.Tone.WARNING if workers.isolation == RLRunWorkers.Isolation.LEAKS else InfoBox.Tone.DIM))
	var gave_up := WorkerWords.gave_up(workers)
	for worker in gave_up:
		lines.append(InfoBox.Line.of(WorkerWords.gave_up_line(worker), InfoBox.Tone.ERROR))
	if not gave_up.is_empty():
		lines.append(InfoBox.Line.of(WorkerWords.gave_up_detail(workers), InfoBox.Tone.DIM))
	notes_box.visible = not lines.is_empty()
	notes_box.set_lines(lines)
	show_output_button.visible = not gave_up.is_empty()
	show_output_button.disabled = not _context.has_output_panel()
	show_output_button.tooltip_text = SHOW_OUTPUT_HINT if _context.has_output_panel() else NO_OUTPUT_HINT


func _tone_of(row: RLRunWorkers.Worker) -> TextTable.Tone:
	match row.phase:
		RLRunWorkers.Phase.RESTARTING:
			return TextTable.Tone.WARNING
		RLRunWorkers.Phase.GAVE_UP:
			return TextTable.Tone.ERROR
		RLRunWorkers.Phase.WAITING:
			return TextTable.Tone.DIM
	return TextTable.Tone.NORMAL


func _select_node() -> void:
	var node := WorkersScene.find_in_edited(_context)
	if node != null:
		_context.edit_node(node)


func _fix_layout() -> void:
	var node := WorkersScene.find_in_edited(_context)
	if node != null and _shown_layout.size() == 2 and not MultiProcessNode.is_fixed(node):
		MultiProcessNode.fix_layout(_context, node, _shown_layout[0], _shown_layout[1])
		fix_button.disabled = true
		fix_button.tooltip_text = MultiProcessNode.ALREADY_FIXED_HINT


func _show_output() -> void:
	_context.show_output()


func _sync_recalibrate() -> void:
	recalibrate_button.set_pressed_no_signal(_choice.recalibrate)


static func _text(label: Label, text: String) -> void:
	if label.text != text:
		label.text = text
	label.visible = not text.is_empty()


static func _tint(label: Label, color: Color) -> void:
	if not label.has_theme_color_override(&"font_color") or label.get_theme_color(&"font_color") != color:
		label.add_theme_color_override(&"font_color", color)
