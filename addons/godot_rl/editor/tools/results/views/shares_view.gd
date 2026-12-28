@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Wholes divided into their parts; what each part is stands beside the label.

const SharesResult := preload("res://addons/godot_rl/editor/tools/results/shares_result.gd")
const SharesChart := preload("res://addons/godot_rl/editor/ui/chart/shares_chart.gd")
const ToneColor := preload("res://addons/godot_rl/editor/tools/results/tone_color.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const NO_ROWS := "No values."
const NOTHING := "none"
const PART := "%s %s"

var chart := SharesChart.new()

var _note := NoteLabel.new()


func _init() -> void:
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	_show_shares()
	_note.say(NO_ROWS if tree[SharesResult.RLKeys.ROWS].is_empty() else "")


func csv() -> String:
	var lines := [["label", "part", "count"]]
	for row: Dictionary in tree[SharesResult.RLKeys.ROWS]:
		for part: Dictionary in row[SharesResult.RLKeys.PARTS]:
			lines.append([row[SharesResult.RLKeys.LABEL], part[SharesResult.RLKeys.NAME], part[SharesResult.RLKeys.COUNT]])
	return CsvText.of(lines)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and not tree.is_empty():
		_show_shares()


func _show_shares() -> void:
	var labels := PackedStringArray()
	var sizes: Array[PackedFloat32Array] = []
	var colors: Array[PackedColorArray] = []
	var texts := PackedStringArray()
	for row: Dictionary in tree[SharesResult.RLKeys.ROWS]:
		var parts: Array = row[SharesResult.RLKeys.PARTS]
		labels.append(row[SharesResult.RLKeys.LABEL])
		sizes.append(PackedFloat32Array(parts.map(func(part: Dictionary) -> float: return part[SharesResult.RLKeys.COUNT])))
		colors.append(ToneColor.of_all(self, parts.map(func(part: Dictionary) -> int: return part[SharesResult.RLKeys.TONE]), RLTheme.dim_text(self)))
		texts.append(_text_of(parts))
	chart.show_shares(labels, sizes, colors, texts)


## "45 success, 2 ended": the parts there are any of.
static func _text_of(parts: Array) -> String:
	var texts := PackedStringArray()
	for part: Dictionary in parts:
		if part[SharesResult.RLKeys.COUNT] > 0:
			texts.append(PART % [RunText.count(part[SharesResult.RLKeys.COUNT]), part[SharesResult.RLKeys.NAME]])
	return ", ".join(texts) if not texts.is_empty() else NOTHING
