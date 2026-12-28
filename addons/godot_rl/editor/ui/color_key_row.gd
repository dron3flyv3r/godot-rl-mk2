@tool
extends HFlowContainer
## The names of the things a chart compares, each beside its colour. Preloaded, no class_name.

const RLColorKey := preload("res://addons/godot_rl/editor/ui/color_key.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const WIDEST_NAME_LINES := 11.0


## One key for each name; the first has the first colour.
func show_names(names: PackedStringArray) -> void:
	while get_child_count() > names.size():
		get_child(get_child_count() - 1).free()
	for i in names.size():
		if i >= get_child_count():
			add_child(RLColorKey.new())
		var key := get_child(i) as RLColorKey
		key.place = i
		key.say(names[i])
	_fit()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_fit.call_deferred()


func _fit() -> void:
	if not is_inside_tree():
		return
	for key: RLColorKey in get_children():
		key.custom_minimum_size.x = minf(key.whole_width(), RLTheme.line_height(self, WIDEST_NAME_LINES))
