@tool
extends "res://addons/godot_rl/editor/tools/results/pickable_view.gd"
## Small pictures in a line that scrolls sideways, or in as many lines as they need. Pictures of numbers have the colours of their
## scale under them.

const RLStripResult := preload("res://addons/godot_rl/editor/tools/results/picture_strip_result.gd")
const PictureReader := preload("res://addons/godot_rl/editor/tools/results/picture_reader.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")
const RLPictureGrid := preload("res://addons/godot_rl/editor/ui/picture_grid.gd")
const RLPixelPicture := preload("res://addons/godot_rl/editor/ui/pixel_picture.gd")
const RLSideScroll := preload("res://addons/godot_rl/editor/ui/side_scroll.gd")
const RLColorLegend := preload("res://addons/godot_rl/editor/ui/chart/color_legend.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")

const NO_PICTURES := "No pictures."

var grid := RLPictureGrid.new()
var scroll := RLSideScroll.new(grid)
var legend := RLColorLegend.new()

var _items := []
var _note := NoteLabel.new()


func _init() -> void:
	grid.picked.connect(_on_picked)
	for control: Control in [scroll, legend, _note]:
		add_child(control)


func _show_tree() -> void:
	_items = tree[RLStripResult.RLKeys.ITEMS]
	var pictures: Array[RLPixelPicture] = []
	var labels := PackedStringArray()
	var notes := PackedStringArray()
	for item: Dictionary in _items:
		var form: Dictionary = item[RLStripResult.RLKeys.PICTURE]
		pictures.append(PictureReader.picture_of(form))
		labels.append(item[RLStripResult.RLKeys.LABEL])
		var note := PictureReader.note_of(form)
		if not note.is_empty() and not notes.has(note):
			notes.append(note)
	grid.wraps = tree[RLStripResult.RLKeys.LAYOUT] == RLStripResult.RLStripLayout.GRID
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED if grid.wraps else ScrollContainer.SCROLL_MODE_AUTO
	grid.show_pictures(pictures, labels, _value_texts(), _shares())
	_show_legend(pictures)
	_note.say(NO_PICTURES if _items.is_empty() else "\n".join(notes))
	# Without a label each, the pictures themselves tell the items apart.
	picker.take(tree, grid.pictures() if labels.has("") else Array(labels))
	_show_chosen()


func csv() -> String:
	var lines := [["label", "value"]]
	for item: Dictionary in _items:
		if item.has(RLStripResult.RLKeys.VALUE):
			lines.append([item[RLStripResult.RLKeys.LABEL], item[RLStripResult.RLKeys.VALUE]])
	return CsvText.of(lines) if lines.size() > 1 else ""


func look_like(other: VBoxContainer) -> void:
	grid.chosen = other.grid.chosen
	scroll.set_deferred(&"scroll_horizontal", other.scroll.scroll_horizontal)


func _show_chosen() -> void:
	grid.clickable = picker.can_pick()
	if grid.chosen != picker.chosen:
		grid.chosen = picker.chosen
		grid.reveal_soon(picker.chosen)


## How each item's value reads; empty for one without.
func _value_texts() -> PackedStringArray:
	var values := PackedFloat32Array()
	for item: Dictionary in _items:
		values.append(item.get(RLStripResult.RLKeys.VALUE, NAN))
	var texts := ValueText.of_all(values, tree[RLStripResult.RLKeys.FORMAT])
	for i in _items.size():
		texts[i] = texts[i] if _items[i].has(RLStripResult.RLKeys.VALUE) else ""
	return texts


## How long the bar of each item is beside the longest; empty without bars.
func _shares() -> PackedFloat32Array:
	var shares := PackedFloat32Array()
	if not tree[RLStripResult.RLKeys.HAS_BARS]:
		return shares
	var most := 0.0
	for item: Dictionary in _items:
		var value: float = item.get(RLStripResult.RLKeys.VALUE, 0.0)
		most = maxf(most, absf(value)) if is_finite(value) else most
	for item: Dictionary in _items:
		var value: float = item.get(RLStripResult.RLKeys.VALUE, 0.0)
		shares.append(absf(value) / most if is_finite(value) and most > 0.0 else 0.0)
	return shares


## One scale for all pictures of numbers; none when they do not share one.
func _show_legend(pictures: Array[RLPixelPicture]) -> void:
	var first: RLPixelPicture = null
	legend.visible = false
	for picture in pictures:
		if not picture.has_values():
			continue
		if first == null:
			first = picture
		elif picture.value_range != first.value_range or picture.kind != first.kind:
			return
	if first == null:
		return
	var with_less := pictures.filter(func(picture: RLPixelPicture) -> bool: return picture.has_less)
	var with_more := pictures.filter(func(picture: RLPixelPicture) -> bool: return picture.has_more)
	var low: RLPixelPicture = first if with_less.is_empty() else with_less[0]
	var high: RLPixelPicture = first if with_more.is_empty() else with_more[0]
	legend.visible = true
	legend.show_scale(low.low_text(), high.high_text(), first.kind)
