@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A labelled bar for each value.

const BarsResult := preload("res://addons/godot_rl/editor/tools/results/bars_result.gd")
const BarChart := preload("res://addons/godot_rl/editor/ui/chart/bar_chart.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")

const NO_BARS := "No values."
const PLUS := "+"

var chart := BarChart.new()

var _labels := PackedStringArray()
var _values := PackedFloat32Array()
var _notes := PackedStringArray()
var _note := NoteLabel.new()


func _init() -> void:
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	_values = tree[BarsResult.RLKeys.VALUES]
	_labels = PackedStringArray(tree[BarsResult.RLKeys.LABELS])
	_notes = PackedStringArray(tree.get(BarsResult.RLKeys.NOTES, []))
	chart.is_signed = tree.has(BarsResult.RLKeys.LOW_TITLE)
	chart.notes = _notes
	chart.label_title = tree.get(BarsResult.RLKeys.LABEL_TITLE, "")
	chart.note_title = tree.get(BarsResult.RLKeys.NOTE_TITLE, "")
	chart.low_title = tree.get(BarsResult.RLKeys.LOW_TITLE, "")
	chart.high_title = tree.get(BarsResult.RLKeys.HIGH_TITLE, "")
	var texts := PackedStringArray()
	for i in _values.size():
		if i >= _labels.size():
			_labels.append(str(i))
		var sign_ := PLUS if chart.is_signed and _values[i] > 0.0 else ""
		texts.append(sign_ + ValueText.of(_values[i], tree[BarsResult.RLKeys.FORMAT]))
	chart.show_bars(_labels, _values, texts)
	_note.say(NO_BARS if _values.is_empty() else "")


func csv() -> String:
	var has_notes := not _notes.is_empty()
	var lines := [["label", "note", "value"] if has_notes else ["label", "value"]]
	for i in _values.size():
		lines.append([_labels[i], _notes[i] if i < _notes.size() else "", _values[i]] if has_notes else [_labels[i], _values[i]])
	return CsvText.of(lines)
