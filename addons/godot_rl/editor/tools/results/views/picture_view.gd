@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## One picture under its caption; one of numbers has the colours of its scale under it.

const PictureResult := preload("res://addons/godot_rl/editor/tools/results/picture_result.gd")
const PictureReader := preload("res://addons/godot_rl/editor/tools/results/picture_reader.gd")
const RLPictureFrame := preload("res://addons/godot_rl/editor/ui/picture_frame.gd")
const RLPixelPicture := preload("res://addons/godot_rl/editor/ui/pixel_picture.gd")
const RLColorLegend := preload("res://addons/godot_rl/editor/ui/chart/color_legend.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")

var frame := RLPictureFrame.new()
var legend := RLColorLegend.new()

var _caption := NoteLabel.new()
var _note := NoteLabel.new()


func _init() -> void:
	for text: Label in [_caption, _note]:
		text.add_theme_stylebox_override(&"normal", StyleBoxEmpty.new())
	for control: Control in [_caption, frame, legend, _note]:
		add_child(control)


func _show_tree() -> void:
	var form: Dictionary = tree[PictureResult.RLKeys.PICTURE]
	var picture := PictureReader.picture_of(form)
	frame.show_picture(picture)
	legend.visible = picture.has_values()
	legend.show_scale(NumberText.short(picture.value_range.x), NumberText.short(picture.value_range.y), picture.kind)
	_caption.say(tree[PictureResult.RLKeys.CAPTION])
	_note.say(PictureReader.note_of(form))


## The numbers, a line for each row of pixels; colours have no data to copy.
func csv() -> String:
	var picture: RLPixelPicture = frame.picture
	if not picture.has_values():
		return ""
	return CsvText.of(range(picture.size.y).map(func(row: int) -> Array: return Array(picture.values.slice(row * picture.size.x, (row + 1) * picture.size.x))))


## Still easy to read when small.
func narrowest_em() -> float:
	return NARROWEST_EM * 0.5
