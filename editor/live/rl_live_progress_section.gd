@tool
class_name RLLiveProgressSection
extends RLLiveSection
## How far the run got: a bar over its budget and a tile for each figure (steps, share, speed, updates, the time it ran and
## the time it still needs; while the game is paused its speed and time left say so).

const LiveText := preload("res://addons/godot_rl/editor/live/live_text.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const StatTile := preload("res://addons/godot_rl/editor/ui/stat_tile.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The width of a tile, in text lines.
const TILE_LINES := 8.0
const FRACTION_STEPS := 1000.0

## The controls, made by build().
var bar: ProgressBar
var steps_tile: StatTile
var share_tile: StatTile
var speed_tile: StatTile
var updates_tile: StatTile
var elapsed_tile: StatTile
var left_tile: StatTile


func title() -> String:
	return "Progress"


func order() -> int:
	return 0


func place() -> Place:
	return Place.TOP


func heading() -> String:
	return ""


func build(_context: RLEditorContext) -> Control:
	var column := VBoxContainer.new()
	bar = ProgressBar.new()
	steps_tile = StatTile.new("Steps")
	share_tile = StatTile.new("Done")
	speed_tile = StatTile.new("Speed")
	updates_tile = StatTile.new("Updates")
	elapsed_tile = StatTile.new("Elapsed")
	left_tile = StatTile.new("Time left")
	bar.show_percentage = false
	bar.min_value = 0.0
	bar.max_value = FRACTION_STEPS
	column.add_child(bar)
	var tiles := HFlowContainer.new()
	for tile in [steps_tile, share_tile, speed_tile, updates_tile, elapsed_tile, left_tile]:
		tile.theme_changed.connect(_fit_tile.bind(tile))
		tiles.add_child(tile)
	column.add_child(tiles)
	return column


func show_run(run: LiveRun) -> void:
	var progress := run.progress()
	var done: Variant = progress.fraction_done()
	bar.visible = done != null
	if done != null:
		bar.value = float(done) * FRACTION_STEPS
	steps_tile.set_value(LiveText.steps(progress))
	share_tile.set_value(LiveText.percent(progress))
	var paused := run.paused and run.is_active()
	speed_tile.set_value(ActiveWords.PAUSED if paused else LiveText.speed(progress))
	updates_tile.set_value(RunText.count(progress.updates))
	elapsed_tile.set_value(RunText.duration(progress.elapsed_seconds))
	if paused:
		left_tile.set_value(ActiveWords.PAUSED)
	else:
		left_tile.set_value(LiveText.time_left(progress) if run.is_active() else LiveText.UNKNOWN)


func _fit_tile(tile: Control) -> void:
	var width := RLTheme.line_height(tile, TILE_LINES)
	if tile.custom_minimum_size.x != width:
		tile.custom_minimum_size.x = width
