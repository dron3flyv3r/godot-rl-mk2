@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Several series side by side at every label, with their names above.

const BarGroupsResult := preload("res://addons/godot_rl/editor/tools/results/bar_groups_result.gd")
const BarGroupChart := preload("res://addons/godot_rl/editor/ui/chart/bar_group_chart.gd")
const RLColorKeyRow := preload("res://addons/godot_rl/editor/ui/color_key_row.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")

const NO_BARS := "No values."
const SEPARATOR := " · "

var chart := BarGroupChart.new()
var keys := RLColorKeyRow.new()

var _labels := PackedStringArray()
var _names := PackedStringArray()
var _series: Array[PackedFloat32Array] = []
var _note := NoteLabel.new()


func _init() -> void:
	add_child(keys)
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	_labels = PackedStringArray(tree[BarGroupsResult.RLKeys.LABELS])
	_names.clear()
	_series.clear()
	for one: Dictionary in tree[BarGroupsResult.RLKeys.SERIES]:
		_names.append(one[BarGroupsResult.RLKeys.NAME])
		var values := PackedFloat32Array(one[BarGroupsResult.RLKeys.VALUES])
		for i in range(values.size(), _labels.size()):
			values.append(NAN)
		_series.append(values)
	keys.show_names(_names)
	chart.show_groups(_labels, _series, _texts())
	_note.say(NO_BARS if _labels.is_empty() or _series.is_empty() else "")


func csv() -> String:
	var lines := [["label"] + Array(_names)]
	for i in _labels.size():
		lines.append([_labels[i]] + _series.map(func(values: PackedFloat32Array) -> float: return values[i]))
	return CsvText.of(lines)


## The values at each label, all written alike.
func _texts() -> PackedStringArray:
	var all := PackedFloat32Array()
	for values in _series:
		all.append_array(values.slice(0, _labels.size()))
	var each := ValueText.of_all(all, tree[BarGroupsResult.RLKeys.FORMAT])
	var texts := PackedStringArray()
	for i in _labels.size():
		var at_label := PackedStringArray()
		for series in _series.size():
			at_label.append(each[series * _labels.size() + i])
		texts.append(SEPARATOR.join(at_label))
	return texts
