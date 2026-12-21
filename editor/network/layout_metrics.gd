@tool
extends RefCounted
## The sizes of the network view's drawing, all following the editor's font size: a box, the gaps between rows and
## columns, an open module's frame. Preloaded, no class_name.

## In font sizes: a box 238 x 52 px at the editor's default 14 px.
const BOX_WIDTH_EM := 17.0
const BOX_HEIGHT_EM := 3.7
const ROW_GAP_EM := 2.6
const COLUMN_GAP_EM := 2.2
const FRAME_PADDING_EM := 1.0
const FRAME_HEADER_EM := 2.0
const MARGIN_EM := 2.0

var font_size := 14
var box_size := Vector2.ZERO
var row_gap := 0.0
var column_gap := 0.0
var frame_padding := 0.0
var frame_header := 0.0
var margin := 0.0


static func for_font_size(size: int) -> RefCounted:
	var metrics: RefCounted = load("res://addons/godot_rl/editor/network/layout_metrics.gd").new()
	metrics.font_size = size
	metrics.box_size = Vector2(roundf(size * BOX_WIDTH_EM), roundf(size * BOX_HEIGHT_EM))
	metrics.row_gap = roundf(size * ROW_GAP_EM)
	metrics.column_gap = roundf(size * COLUMN_GAP_EM)
	metrics.frame_padding = roundf(size * FRAME_PADDING_EM)
	metrics.frame_header = roundf(size * FRAME_HEADER_EM)
	metrics.margin = roundf(size * MARGIN_EM)
	return metrics
