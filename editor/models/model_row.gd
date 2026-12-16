@tool
extends "res://addons/godot_rl/editor/ui/run_row.gd"
## A model in the Models page's list: its name and a dim detail. A model a run kept shows the run's colour square (not
## clickable here, and following the editor theme); a project model has none. Preloaded, no class_name.

var run_index := -1


func _init() -> void:
	super()
	swatch.visible = false
	swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE


func set_model(title: String, detail: String) -> void:
	name_label.text = title
	if detail_label.text != detail:
		detail_label.text = detail


## The run colour of the run at `index` (RLTheme.run) in front of the name.
func show_run_colour(index: int) -> void:
	run_index = index
	swatch.visible = true
	_update_colour()


func _update_colour() -> void:
	if run_index >= 0 and is_inside_tree():
		swatch.color = RLTheme.run(self, run_index)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_ENTER_TREE:
		_update_colour()
