@tool
extends Control
## Matches won, drawn and lost as one bar, each part as wide as its share, with its percentage where there is room; the
## tooltip counts them. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const HEIGHT_LINES := 1.0
const MIN_WIDTH_LINES := 6.0
const PART_ALPHA := 0.55

var results := RLRunMatches.RLResults.new()


func _init() -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_SHRINK_CENTER


func show_results(next: RLRunMatches.RLResults) -> void:
	results = next
	tooltip_text = "Won %d, draw %d, lost %d" % [next.won, next.draw, next.lost] if next.total() > 0 else "No matches yet"
	queue_redraw()


## The share of each part in percent: won, draw, lost.
func shares() -> PackedInt32Array:
	var total := maxi(results.total(), 1)
	return PackedInt32Array([roundi(100.0 * results.won / total), roundi(100.0 * results.draw / total), roundi(100.0 * results.lost / total)])


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size = Vector2(RLTheme.line_height(self, MIN_WIDTH_LINES), RLTheme.line_height(self, HEIGHT_LINES))


func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), RLTheme.field(self))
	if results.total() == 0:
		return
	var counts := [results.won, results.draw, results.lost]
	var colors := [RLTheme.success(self), RLTheme.dim_text(self), RLTheme.error(self)]
	var x := 0.0
	for i in counts.size():
		var width: float = size.x * counts[i] / results.total()
		draw_rect(Rect2(x, 0.0, width, size.y), Color(colors[i], PART_ALPHA))
		_draw_share(x, width, str(shares()[i]))
		x += width


func _draw_share(x: float, width: float, text: String) -> void:
	var font := RLTheme.font(self)
	var font_size := RLTheme.font_size(self)
	var text_width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	if text_width + 4.0 > width:
		return
	var baseline := (size.y - font.get_height(font_size)) * 0.5 + font.get_ascent(font_size)
	draw_string(font, Vector2(x + (width - text_width) * 0.5, baseline), text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, RLTheme.text(self))
