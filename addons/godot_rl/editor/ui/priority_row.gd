@tool
extends Container
## Children left to right, as an HBoxContainer, but when the row is narrow the ones on the left keep their text: each
## child starts at its minimum width and the room left is handed out in child order, each child getting up to its
## natural width (a label's whole text; any other control its minimum), so a later label elides first. What is left
## after that goes to the children that expand. Children are centred vertically. It asks for the sum of the minimum
## widths. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


func _get_minimum_size() -> Vector2:
	var shown := _shown()
	var minimum := Vector2(_gaps(shown), 0.0)
	for control in shown:
		var own := control.get_combined_minimum_size()
		minimum.x += own.x
		minimum.y = maxf(minimum.y, own.y)
	return minimum


## The width each shown child gets at `width`, in child order.
func widths_at(width: float) -> PackedFloat32Array:
	var shown := _shown()
	var widths := PackedFloat32Array()
	var room := width - _gaps(shown)
	for control in shown:
		widths.append(control.get_combined_minimum_size().x)
		room -= widths[widths.size() - 1]
	for i in shown.size():
		var grow := clampf(natural_width(shown[i]) - widths[i], 0.0, maxf(room, 0.0))
		widths[i] += grow
		room -= grow
	var expanding := shown.filter(func(control: Control) -> bool: return control.size_flags_horizontal & Control.SIZE_EXPAND)
	for i in shown.size():
		if room > 0.0 and expanding.has(shown[i]):
			widths[i] += room / expanding.size()
	return widths


## The width `control` takes when there is room: a label's whole text, any other control its minimum.
static func natural_width(control: Control) -> float:
	var minimum := control.get_combined_minimum_size().x
	var label := control as Label
	return maxf(minimum, RLTheme.label_width(label, label.text)) if label != null else minimum


func _notification(what: int) -> void:
	if what == NOTIFICATION_SORT_CHILDREN:
		_sort()


func _sort() -> void:
	var shown := _shown()
	var widths := widths_at(size.x)
	var x := 0.0
	for i in shown.size():
		var height := shown[i].get_combined_minimum_size().y
		fit_child_in_rect(shown[i], Rect2(x, (size.y - height) * 0.5, widths[i], height))
		x += widths[i] + _gap()


func _shown() -> Array[Control]:
	var shown: Array[Control] = []
	for child in get_children():
		var control := child as Control
		if control != null and control.visible and not control.top_level:
			shown.append(control)
	return shown


func _gaps(shown: Array[Control]) -> float:
	return _gap() * maxi(shown.size() - 1, 0)


func _gap() -> float:
	return get_theme_constant(&"separation", &"HBoxContainer")
