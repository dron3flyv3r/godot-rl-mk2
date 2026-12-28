@tool
extends "res://addons/godot_rl/editor/ui/table_cell.gd"
## How values are spread, small enough for a row of a table. Preloaded, no class_name.

const HistogramResult := preload("res://addons/godot_rl/editor/tools/results/histogram_result.gd")

const MARGIN_LINES := 0.12
const COUNTS_BETWEEN := " "

var _counts := PackedFloat32Array()
var _warned := PackedInt32Array()


## `tree`: the tree of a Histogram result.
func _init(tree: Dictionary) -> void:
	_counts = tree[HistogramResult.RLKeys.COUNTS]
	_warned = PackedInt32Array(tree.get(HistogramResult.RLKeys.WARNED_BINS, []))


func is_drawn() -> bool:
	return true


## A bin's bar inside `area`: the tallest is as high as it.
func bar_rect(area: Rect2, bin: int) -> Rect2:
	var most := 0.0
	for count in _counts:
		most = maxf(most, count)
	var width := area.size.x / _counts.size()
	var height := area.size.y * _counts[bin] / most if most > 0.0 else 0.0
	if _counts[bin] > 0.0:
		height = maxf(height, 1.0)
	return Rect2(area.position.x + width * bin, area.end.y - height, maxf(width - 1.0, 1.0), height)


func draw(control: Control, area: Rect2) -> void:
	var track := area.grow(-RLTheme.line_height(control, MARGIN_LINES))
	control.draw_rect(track, RLTheme.field(control))
	for bin in _counts.size():
		if _counts[bin] > 0.0:
			control.draw_rect(bar_rect(track, bin), RLTheme.warning(control) if _warned.has(bin) else RLTheme.run(control, 0))


func exported() -> Variant:
	return COUNTS_BETWEEN.join(Array(_counts).map(func(count: float) -> String: return str(int(count))))
