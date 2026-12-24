@tool
extends HFlowContainer
## The row of stat tiles above the charts of a run that trains here: one StatTile per RLRunStat found, in order, each exactly
## width_chars() characters of its value font wide (a value too long for it ends in an ellipsis, its tooltip whole), so
## a growing number never moves the tiles beside it. Shown only while the game this editor follows trains the run; a
## tile only while its stat is relevant.
## Tiles are made once and then only their text changes. Preloaded, no class_name.

const RunStats := preload("res://addons/godot_rl/editor/runs/stats/run_stats.gd")
const RLStatTile := preload("res://addons/godot_rl/editor/ui/stat_tile.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

## The width of a character the tiles are measured in.
const SAMPLE_CHARACTER := "0"

var stats: Array[RLRunStat] = RunStats.create_all()
## One tile per stat, in the same order.
var tiles: Array[RLStatTile] = []


func _init() -> void:
	visible = false
	for stat in stats:
		var tile := RLStatTile.new(stat.label())
		tile.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		for label: Label in [tile.value_label(), tile.caption_label()]:
			label.clip_text = true
			label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			label.mouse_filter = Control.MOUSE_FILTER_PASS
		tile.caption_label().tooltip_text = stat.label()
		tile.theme_changed.connect(_fit.bind(tile, stat))
		tiles.append(tile)
		add_child(tile)


## Shows what the game that trains `entry` here reports, or hides the row when none does (or `entry` is null).
func show_entry(entry: RLRunEntry) -> void:
	visible = entry != null and entry.is_trained_here()
	if not visible:
		return
	for i in stats.size():
		tiles[i].visible = stats[i].is_relevant(entry)
		if tiles[i].visible:
			var text := stats[i].value_text(entry)
			tiles[i].set_value(text)
			tiles[i].value_label().tooltip_text = text


## The tile of the stat that is the class `script`; null when there is none.
func tile_of(script: Script) -> RLStatTile:
	for i in stats.size():
		if stats[i].get_script() == script:
			return tiles[i]
	return null


func _fit(tile: RLStatTile, stat: RLRunStat) -> void:
	var value := tile.value_label()
	var width := stat.width_chars() * value.text_width(SAMPLE_CHARACTER) + tile.get_theme_stylebox(&"panel").get_minimum_size().x
	if tile.custom_minimum_size.x != width:
		tile.custom_minimum_size.x = width
