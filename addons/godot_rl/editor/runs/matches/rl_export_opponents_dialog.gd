@tool
class_name RLExportOpponentsDialog
extends RLPlanDialog
## The Export opponents dialog of a run's Matches tab: choose saved versions, name them, and save them as an RLModelSet for the
## game. Confirming performs its ExportOpponentsPlan. Open it with open_for().

const RLExportOpponentsPlan := preload("res://addons/godot_rl/editor/models/export_opponents_plan.gd")
const OpponentLevels := preload("res://addons/godot_rl/editor/models/opponent_levels.gd")
const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

const DEFAULT_LEVELS := 4
## The rows shown before the list scrolls, and the height of one in text lines.
const MAX_ROWS := 11
const ROW_LINES := 1.6
const FOLDER := "res://opponents"
const INTRO := "Choose the versions players can meet in your game. Each keeps its rating."


## A version, and whether it is exported under which label.
class RLRow:
	var version: RLRunSelfPlay.RLVersion
	var check := CheckBox.new()
	var label_edit := LineEdit.new()


var levels_box := SpinBox.new()
var pick_button := Button.new()
var chosen_label := Label.new()
var target_edit := LineEdit.new()
var target_button := Button.new()
## Newest first.
var rows: Array[RLRow] = []

var _run_path := ""
var _behaviors := PackedStringArray()
var _grid := GridContainer.new()
var _scroll := ScrollContainer.new()
var _file_dialog := FileDialog.new()


static func open_for(context_: RLEditorContext, sides: RLRunSides, side: RLRunSides.RLRunSide) -> RLExportOpponentsDialog:
	var dialog := RLExportOpponentsDialog.new(context_)
	dialog._run_path = sides.run_path()
	dialog._behaviors = side.line_up.behaviors
	dialog.target_edit.text = FOLDER.path_join("%s_levels.tres" % RLExportOpponentsPlan.file_part("_".join(side.line_up.behaviors)))
	for i in range(side.line_up.versions.size() - 1, -1, -1):
		dialog._add_version(side.line_up.versions[i])
	dialog.levels_box.max_value = dialog.rows.size()
	dialog.levels_box.value = mini(DEFAULT_LEVELS, dialog.rows.size())
	dialog.pick()
	dialog._scroll.custom_minimum_size.y = RLTheme.line_height(dialog._scroll, minf(dialog.rows.size() + 1, MAX_ROWS) * ROW_LINES)
	dialog.open()
	return dialog


func _init(context_: RLEditorContext = null) -> void:
	super(context_)
	title = "Export opponents"
	ok_button_text = "Export"
	levels_box.min_value = 1
	pick_button.text = "Pick"
	pick_button.pressed.connect(pick)
	var intro := make_heading(INTRO)
	intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_content(intro)
	var levels := HBoxContainer.new()
	var levels_text := Label.new()
	levels_text.text = "levels, evenly spread by rating"
	for control: Control in [levels_box, levels_text, pick_button, chosen_label]:
		levels.add_child(control)
	chosen_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	chosen_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	add_row("Pick", levels)
	_grid.columns = 4
	for caption in ["Version", "Saved at", "Rating", "Label"]:
		var label := make_heading(caption)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		if caption in ["Saved at", "Rating"]:
			label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_grid.add_child(label)
	_grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.add_child(_grid)
	add_content(_scroll)
	var target_box := HBoxContainer.new()
	target_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	target_edit.text_changed.connect(func(_text: String) -> void: _changed())
	target_button.tooltip_text = "Pick a file"
	target_button.pressed.connect(func() -> void: _file_dialog.popup_centered_ratio(0.5))
	target_box.add_child(target_edit)
	target_box.add_child(target_button)
	add_row("Save as", target_box)
	finish_rows()
	_file_dialog.access = FileDialog.ACCESS_RESOURCES
	_file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_file_dialog.add_filter("*.tres", "Resources")
	_file_dialog.file_selected.connect(func(path: String) -> void:
		target_edit.text = path
		_changed())
	add_child(_file_dialog)
	target_button.icon = RLTheme.icon(target_button, &"Folder")


func plan() -> RLPlan:
	var made := RLExportOpponentsPlan.new()
	made.run_path = _run_path
	made.behaviors = _behaviors
	made.target_path = target_edit.text
	for i in range(rows.size() - 1, -1, -1):
		if rows[i].check.button_pressed:
			made.choices.append(RLExportOpponentsPlan.RLExportChoice.new(rows[i].version, rows[i].label_edit.text))
	return made


## Chooses as many versions as levels_box says, clearly different in strength, and names them weakest first.
func pick() -> void:
	var versions: Array[RLRunSelfPlay.RLVersion] = []
	for row in rows:
		versions.append(row.version)
	var picked := OpponentLevels.pick(versions, int(levels_box.value))
	for row in rows:
		var level := picked.find(row.version)
		row.label_edit.text = OpponentLevels.label(level, picked.size()) if level >= 0 else ""
		row.check.set_pressed_no_signal(level >= 0)
		row.label_edit.editable = level >= 0
	_changed()


func _add_version(version: RLRunSelfPlay.RLVersion) -> void:
	var row := RLRow.new()
	row.version = version
	row.check.text = "v%d" % version.id
	row.check.toggled.connect(func(on: bool) -> void:
		row.label_edit.editable = on
		if on and row.label_edit.text.is_empty():
			row.label_edit.text = row.check.text
		_changed())
	row.label_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.label_edit.text_changed.connect(func(_text: String) -> void: _changed())
	var saved_at := RLMonoLabel.new()
	saved_at.text = ChartMath.steps_label(version.step)
	var rating := RLMonoLabel.new()
	rating.text = RunText.count(roundi(version.rating))
	rows.append(row)
	for control: Control in [row.check, saved_at, rating, row.label_edit]:
		_grid.add_child(control)


func _changed() -> void:
	var made := plan() as RLExportOpponentsPlan
	chosen_label.text = "%d of %d chosen" % [made.choices.size(), rows.size()]
	var models := made.choices.size() * _behaviors.size()
	var writes := "Writes one RLModelSet and %d model %s beside it. Works in web exports and without .NET." % [models, "file" if models == 1 else "files"]
	note_label.text = writes + ("\n" + OVERWRITES if not made.replaced_files().is_empty() else "")
	refresh()
