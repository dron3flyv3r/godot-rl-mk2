@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Directions from one middle.

const ArrowsResult := preload("res://addons/godot_rl/editor/tools/results/arrows_result.gd")
const ToneColor := preload("res://addons/godot_rl/editor/tools/results/tone_color.gd")
const ArrowDial := preload("res://addons/godot_rl/editor/ui/chart/arrow_dial.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const NO_ARROWS := "No directions."

var dial := ArrowDial.new()

var _note := NoteLabel.new()


func _init() -> void:
	add_child(dial)
	add_child(_note)


func _show_tree() -> void:
	_show_arrows()
	_note.say(NO_ARROWS if tree[ArrowsResult.RLKeys.LABELS].is_empty() else "")


func csv() -> String:
	var lines := [["label", "x", "y"]]
	for i: int in tree[ArrowsResult.RLKeys.LABELS].size():
		lines.append([tree[ArrowsResult.RLKeys.LABELS][i], tree[ArrowsResult.RLKeys.X][i], tree[ArrowsResult.RLKeys.Y][i]])
	return CsvText.of(lines)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and not tree.is_empty():
		_show_arrows()


func _show_arrows() -> void:
	var down := -1.0 if tree[ArrowsResult.RLKeys.Y_IS_UP] else 1.0
	var xs := PackedFloat32Array(tree[ArrowsResult.RLKeys.X])
	var ys := PackedFloat32Array(tree[ArrowsResult.RLKeys.Y])
	var numbers := ValueText.of_all(xs + ys, RLMetric.RLMetricFormat.NUMBER)
	var ends := PackedVector2Array()
	var texts := PackedStringArray()
	for i: int in tree[ArrowsResult.RLKeys.LABELS].size():
		ends.append(Vector2(xs[i], ys[i] * down))
		texts.append("%s, %s" % [numbers[i], numbers[xs.size() + i]])
	dial.show_arrows(PackedStringArray(tree[ArrowsResult.RLKeys.LABELS]), ends, texts,
			ToneColor.of_all(self, tree[ArrowsResult.RLKeys.TONES], RLTheme.accent(self)), tree.get(ArrowsResult.RLKeys.REACH, 0.0))


## Still easy to read when small.
func narrowest_em() -> float:
	return NARROWEST_EM * 0.5
