@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Stands in for a result of a kind this editor has no view for. Preloaded, no class_name.

const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const TEXT := "This result cannot be shown here (%s)."
const NO_KIND := "no kind"


func _show_tree() -> void:
	if get_child_count() == 0:
		add_child(NoteLabel.new(TEXT % (kind if not kind.is_empty() else NO_KIND)))
