@tool
extends HFlowContainer
## The row of tiles on top of the Matches tab: the rating, versions and length of the matches of a run whose sides are alike, how often each side
## wins when they are not. Preloaded, no class_name.

const RLStatTile := preload("res://addons/godot_rl/editor/ui/stat_tile.gd")
const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const NO_DATA := "no data"

var tiles: Dictionary[String, RLStatTile] = {}


func show_sides(sides: RLRunSides) -> void:
	var values: Dictionary[String, String] = {}
	if sides.sides.size() == 1:
		_describe(sides, sides.sides[0], values)
	_describe_matches(sides, values)
	if sides.sides.size() > 1:
		_describe_wins(sides, values)
		if not sides.self_play.has_self_play():
			values["Rating"] = NO_DATA
			values["Saved versions"] = NO_DATA
	if values.keys() != tiles.keys():
		_make(values.keys())
	for caption in values:
		tiles[caption].set_value(values[caption])


func _describe(sides: RLRunSides, side: RLRunSides.RLRunSide, values: Dictionary[String, String]) -> void:
	if side.line_up == null:
		values["Rating"] = NO_DATA
		values["Saved versions"] = NO_DATA
		return
	values["Rating"] = RunText.count(roundi(side.line_up.rating))
	values["Best rating"] = _best(side)
	values["Saved versions"] = "%d of %d" % [side.line_up.versions.size(), sides.self_play.pool_size]
	if sides.entry.is_live() and side.line_up.keeps_versions:
		values["Next version"] = "in %s steps" % ChartMath.steps_label(side.line_up.steps_to_next)


func _describe_matches(sides: RLRunSides, values: Dictionary[String, String]) -> void:
	values["Matches"] = RunText.count(sides.matches.count)
	values["Match length"] = "%.1f s" % sides.matches.mean_seconds if sides.matches.mean_seconds != null else NO_DATA


func _describe_wins(sides: RLRunSides, values: Dictionary[String, String]) -> void:
	for side in sides.sides:
		values["%s wins" % side.name] = _percent(side.results.results.won, side.results.results.total())
	var first := sides.sides[0].results.results
	values["Draws"] = _percent(first.draw, first.total())


## "1,492 at 598k", from the chart; "no data" before the first update.
func _best(side: RLRunSides.RLRunSide) -> String:
	var ratings := side.ratings()
	if ratings == null or ratings.is_empty():
		return NO_DATA
	var best := 0
	for i in ratings.size():
		if ratings.values[i] > ratings.values[best]:
			best = i
	return "%s at %s" % [RunText.count(roundi(ratings.values[best])), ChartMath.steps_label(ratings.steps[best])]


static func _percent(part: int, total: int) -> String:
	return "%d %%" % roundi(100.0 * part / total) if total > 0 else NO_DATA


func _make(captions: Array) -> void:
	for tile: RLStatTile in tiles.values():
		remove_child(tile)
		tile.queue_free()
	tiles.clear()
	for caption: String in captions:
		tiles[caption] = RLStatTile.new(caption)
		add_child(tiles[caption])
