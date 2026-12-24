@tool
extends VBoxContainer
## The body of the Layout card of the Workers tab (RLWorkerLayoutCard): the layout and where it came from, with Recalibrate and Fix this layout (which
## writes the run's layout into the RLMultiProcess node as Fixed numbers); what Auto's step floor held back, with
## Allow larger updates; what a restart dropped and a worker that gave up, with Show Output. While the layout is
## measured it shows the trials so far instead. Everything it says is worded by WorkerWords. Preloaded, no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const RLTextTable := preload("res://addons/godot_rl/editor/runs/live/text_table.gd")
const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLWorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")
const WorkersScene := preload("res://addons/godot_rl/editor/launcher/workers_scene.gd")
const MultiProcessNode := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd")

const RECALIBRATE := "Recalibrate"
const RECALIBRATE_HINT := "Measure the layout again before the next run. The run that goes now keeps its layout."
const ALLOW_LARGER := "Allow larger updates"
const ALLOW_LARGER_HINT := "Selects the RLMultiProcess node: turn Allow Larger Updates on there."
const NO_NODE_HINT := "The open scene is not the one that trains, so its RLMultiProcess node cannot be selected."
const FIX_NO_NODE_HINT := "Open the scene that trains (%s) to write this layout into its RLMultiProcess node."
const BEST := "best so far"
const MEASURING := "measuring…"
const FAILED := "failed"
const TRIALS_NOTE := "Training starts with the best layout. It is kept for this scene on this machine until the agents, sensors or network change."
const SHOW_OUTPUT := "Show Output"
const SHOW_OUTPUT_HINT := "Opens the editor's Output panel, where the worker's last lines are printed as \"worker n: …\"."
const NO_OUTPUT_HINT := "This editor has no Output panel to open: look for the \"worker n: …\" lines in the Output panel."

var layout_label: Label
var recalibrate_button: Button
var fix_button: Button
var origin_label: Label
var status_label: Label
var trials: RLTextTable
var trials_note: Label
var floor_box: RLInfoBox
var allow_larger_button: Button
var notes_box: RLInfoBox
var show_output_button: Button

var _context: RLEditorContext
var _choice: RLWorkersChoice
## The layout Fix this layout writes: [workers, copies] of the run shown, or empty.
var _shown_layout: Array[int] = []


func _init(context: RLEditorContext) -> void:
	_context = context
	_choice = RLWorkersChoice.of(context) as RLWorkersChoice
	var top := HBoxContainer.new()
	layout_label = Label.new()
	layout_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	layout_label.clip_text = true
	layout_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	layout_label.mouse_filter = Control.MOUSE_FILTER_PASS
	top.add_child(layout_label)
	recalibrate_button = Button.new()
	recalibrate_button.text = RECALIBRATE
	recalibrate_button.toggle_mode = true
	recalibrate_button.tooltip_text = RECALIBRATE_HINT
	recalibrate_button.toggled.connect(func(pressed: bool) -> void: _choice.recalibrate = pressed)
	_choice.changed.connect(_sync_recalibrate)
	top.add_child(recalibrate_button)
	fix_button = Button.new()
	fix_button.text = MultiProcessNode.FIX_LAYOUT
	fix_button.pressed.connect(_fix_layout)
	top.add_child(fix_button)
	add_child(top)
	origin_label = Label.new()
	add_child(origin_label)
	status_label = Label.new()
	add_child(status_label)
	trials = RLTextTable.new(PackedStringArray(["Layout", "Steps/s", "vs 1 process"]), [1, 2])
	add_child(trials)
	trials_note = Label.new()
	trials_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(trials_note)
	floor_box = RLInfoBox.new()
	add_child(floor_box)
	allow_larger_button = _side_button(ALLOW_LARGER, _select_node)
	notes_box = RLInfoBox.new()
	add_child(notes_box)
	show_output_button = _side_button(SHOW_OUTPUT, func() -> void: _context.show_output())
	_sync_recalibrate()


func show_entry(entry: RLRunEntry) -> void:
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	var update_size: RLRunUpdateSize = entry.section(RLRunUpdateSize)
	var calibrating := workers.calibrating
	_text(layout_label, WorkerWords.layout(workers) if not calibrating else "")
	layout_label.tooltip_text = layout_label.text
	recalibrate_button.visible = not calibrating
	_show_fix(entry, workers)
	_text(origin_label, WorkerWords.origin(workers) if not calibrating else "")
	for label in [origin_label, trials_note]:
		_tint(label, RLTheme.dim_text(label))
	_show_status(workers)
	_show_trials(workers)
	_show_floor(workers, update_size)
	_show_notes(workers)


func _side_button(text: String, pressed: Callable) -> Button:
	var button := Button.new()
	button.text = text
	button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	button.pressed.connect(pressed)
	add_child(button)
	return button


func _show_fix(entry: RLRunEntry, workers: RLRunWorkers) -> void:
	var known := not workers.calibrating and workers.workers != null and workers.copies != null
	fix_button.visible = known
	_shown_layout.clear()
	if not known:
		return
	_shown_layout.append_array([int(workers.workers), int(workers.copies)])
	var scene := entry.description().scene
	var refusal := MultiProcessNode.fix_refusal(_node_of(scene), FIX_NO_NODE_HINT % scene)
	fix_button.disabled = not refusal.is_empty()
	fix_button.tooltip_text = MultiProcessNode.FIX_LAYOUT_HINT if refusal.is_empty() else refusal


## The RLMultiProcess node of the edited scene when it is `scene`, the one the run trains; else null.
func _node_of(scene: String) -> Node:
	return WorkersScene.find_in_edited(_context) if not scene.is_empty() and scene == _context.edited_scene_path() else null


## Only while the layout is measured: the learner's updates are in the Workers card, so the layout does not jump.
func _show_status(workers: RLRunWorkers) -> void:
	var text := ""
	if workers.calibrating:
		text = WorkerWords.SEPARATOR.join([WorkerWords.calibrating(workers), RunText.duration(workers.elapsed)])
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
	var rows: Array[RLTextTable.RLRow] = []
	for i in workers.results.size():
		var result := workers.results[i]
		var layout := WorkerWords.trial_layout(result.workers, result.copies)
		if not result.failure.is_empty():
			rows.append(RLTextTable.RLRow.of(PackedStringArray([layout + WorkerWords.SEPARATOR + FAILED, WorkerWords.NONE, ""]),
					RLTextTable.RLTone.WARNING))
			continue
		if i == best:
			layout += WorkerWords.SEPARATOR + BEST
		rows.append(RLTextTable.RLRow.of(PackedStringArray([layout, WorkerWords.rate(result.steps_per_second),
				WorkerWords.speedup(result.speedup)]), RLTextTable.RLTone.ACCENT if i == best else RLTextTable.RLTone.NORMAL))
	if workers.measuring.size() == 2:
		rows.append(RLTextTable.RLRow.of(PackedStringArray([
				WorkerWords.trial_layout(workers.measuring[0], workers.measuring[1]) + WorkerWords.SEPARATOR + MEASURING,
				WorkerWords.NONE, ""]), RLTextTable.RLTone.DIM))
	trials.set_rows(rows)
	_text(trials_note, TRIALS_NOTE)


func _show_floor(workers: RLRunWorkers, update_size: RLRunUpdateSize) -> void:
	var note := WorkerWords.floor_note(workers, update_size)
	floor_box.visible = not note.is_empty()
	allow_larger_button.visible = not note.is_empty()
	if note.is_empty():
		return
	floor_box.set_lines([RLInfoBox.RLLine.of(note, RLInfoBox.RLTone.DIM)])
	var node := WorkersScene.find_in_edited(_context)
	allow_larger_button.disabled = node == null
	allow_larger_button.tooltip_text = ALLOW_LARGER_HINT if node != null else NO_NODE_HINT


func _show_notes(workers: RLRunWorkers) -> void:
	var lines: Array[RLInfoBox.RLLine] = []
	for note in WorkerWords.notes(workers):
		lines.append(RLInfoBox.RLLine.of(note, RLInfoBox.RLTone.WARNING))
	var reproducible := WorkerWords.not_reproducible(workers)
	if not reproducible.is_empty():
		lines.append(RLInfoBox.RLLine.of(reproducible, RLInfoBox.RLTone.WARNING))
	var isolation := WorkerWords.isolation(workers)
	if not isolation.is_empty():
		lines.append(RLInfoBox.RLLine.of(isolation, RLInfoBox.RLTone.WARNING if workers.isolation == RLRunWorkers.Isolation.LEAKS else RLInfoBox.RLTone.DIM))
	var gave_up := WorkerWords.gave_up(workers)
	for worker in gave_up:
		lines.append(RLInfoBox.RLLine.of(WorkerWords.gave_up_line(worker), RLInfoBox.RLTone.ERROR))
	if not gave_up.is_empty():
		lines.append(RLInfoBox.RLLine.of(WorkerWords.gave_up_detail(workers), RLInfoBox.RLTone.DIM))
	notes_box.visible = not lines.is_empty()
	notes_box.set_lines(lines)
	show_output_button.visible = not gave_up.is_empty()
	show_output_button.disabled = not _context.has_output_panel()
	show_output_button.tooltip_text = SHOW_OUTPUT_HINT if _context.has_output_panel() else NO_OUTPUT_HINT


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


func _sync_recalibrate() -> void:
	recalibrate_button.set_pressed_no_signal(_choice.recalibrate)


static func _text(label: Label, text: String) -> void:
	if label.text != text:
		label.text = text
	label.visible = not text.is_empty()


static func _tint(label: Label, color: Color) -> void:
	if not label.has_theme_color_override(&"font_color") or label.get_theme_color(&"font_color") != color:
		label.add_theme_color_override(&"font_color", color)
