@tool
extends "res://addons/godot_rl/editor/tools/results/pickable_view.gd"
## A line of buttons of which one is chosen; it scrolls sideways when it is longer than the page is wide.

const ChoicesResult := preload("res://addons/godot_rl/editor/tools/results/choices_result.gd")
const ToneColor := preload("res://addons/godot_rl/editor/tools/results/tone_color.gd")
const RLChoiceRow := preload("res://addons/godot_rl/editor/ui/choice_row.gd")
const RLSideScroll := preload("res://addons/godot_rl/editor/ui/side_scroll.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const NO_CHOICES := "Nothing to choose."

var row := RLChoiceRow.new()
var scroll := RLSideScroll.new(row)

var _note := NoteLabel.new()


func _init() -> void:
	row.picked.connect(_on_picked)
	add_child(scroll)
	add_child(_note)


func _show_tree() -> void:
	var labels: Array = tree[ChoicesResult.RLKeys.LABELS]
	_show_choices()
	_note.say(NO_CHOICES if labels.is_empty() else "")
	picker.take(tree, labels + tree[ChoicesResult.RLKeys.NOTES])
	row.clickable = picker.can_pick()
	if row.chosen != picker.chosen:
		row.chosen = picker.chosen
		row.reveal_soon(picker.chosen)


func csv() -> String:
	var lines := [["label", "note"]]
	for i in row.item_count():
		lines.append([tree[ChoicesResult.RLKeys.LABELS][i], tree[ChoicesResult.RLKeys.NOTES][i]])
	return CsvText.of(lines) if lines.size() > 1 else ""


func look_like(other: VBoxContainer) -> void:
	row.chosen = other.row.chosen
	scroll.set_deferred(&"scroll_horizontal", other.scroll.scroll_horizontal)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and not tree.is_empty():
		_show_choices()


func _show_choices() -> void:
	row.show_choices(PackedStringArray(tree[ChoicesResult.RLKeys.LABELS]), PackedStringArray(tree[ChoicesResult.RLKeys.NOTES]),
			ToneColor.of_all(self, tree[ChoicesResult.RLKeys.TONES], RLTheme.dim_text(self)))
