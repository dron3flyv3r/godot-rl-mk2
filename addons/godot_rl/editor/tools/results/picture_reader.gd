@tool
extends RefCounted
## Reads the pictures of a result. Preloaded, no class_name.

const RLHeatmapResult := preload("res://addons/godot_rl/editor/tools/results/heatmap_result.gd")
const PictureData := preload("res://addons/godot_rl/editor/tools/results/picture_data.gd")
const RLPixelPicture := preload("res://addons/godot_rl/editor/ui/pixel_picture.gd")
const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")

const SCALES := {RLHeatmapResult.RLColorScale.SEQUENTIAL: RLColorScale.RLKind.SEQUENTIAL, RLHeatmapResult.RLColorScale.DIVERGING: RLColorScale.RLKind.DIVERGING}


static func picture_of(form: Dictionary) -> RLPixelPicture:
	var picture := RLPixelPicture.new()
	picture.size = Vector2i(int(form[PictureData.RLKeys.WIDTH]), int(form[PictureData.RLKeys.HEIGHT]))
	if form.has(PictureData.RLKeys.PIXELS):
		picture.pixels = form[PictureData.RLKeys.PIXELS]
	else:
		picture.values = form[PictureData.RLKeys.VALUES]
		picture.kind = SCALES[form[PictureData.RLKeys.SCALE] as RLHeatmapResult.RLColorScale]
		picture.has_less = form.get(PictureData.RLKeys.HAS_LESS, false)
		picture.has_more = form.get(PictureData.RLKeys.HAS_MORE, false)
		picture.value_range = Vector2(float(form[PictureData.RLKeys.LOW]), float(form[PictureData.RLKeys.HIGH]))
	var line: Array = form.get(PictureData.RLKeys.OUTLINE, [])
	if not line.is_empty():
		picture.outline = Rect2i(int(line[1]), int(line[0]), int(line[3]), int(line[2]))
	return picture


static func note_of(form: Dictionary) -> String:
	return form.get(PictureData.RLKeys.NOTE, "")
