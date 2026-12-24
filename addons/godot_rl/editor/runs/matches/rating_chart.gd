@tool
extends "res://addons/godot_rl/editor/ui/chart/rl_chart.gd"
## The rating of each side over the steps, a dot for each saved version at the rating it has now, and a dotted line for each listed
## opponent. Preloaded, no class_name.

const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const LINES := 12.0

## Kept, so the chart knows the lines it draws again: side name and opponent -> its points.
var _data := {}


func _init() -> void:
	super()
	show_raw = false
	smoothing = 0.0


func show_sides(sides: RLRunSides) -> void:
	var lines: Array[RLChartSeries] = []
	for side in sides.with_versions():
		var color := RLTheme.run(self, sides.entry.color_index if sides.sides.size() == 1 else side.index)
		var ratings := side.ratings()
		if ratings == null or ratings.is_empty():
			continue
		lines.append(RLChartSeries.of(side.name, color, ratings))
		lines.append(RLChartSeries.of("saved versions", color, _versions(side), RLChartSeries.RLLine.POINTS))
		for opponent in side.line_up.opponents:
			lines.append(RLChartSeries.of(opponent.name, RLTheme.dim_text(self), _level(side.name, opponent, ratings), RLChartSeries.RLLine.DOTTED))
	show_series(lines)


func _versions(side: RLRunSides.RLRunSide) -> RLMetricSeries:
	var points := _points_of([side.name])
	for version in side.line_up.versions:
		points.append(version.step, 0.0, version.rating)
	return points


## A listed opponent's rating never moves: a level line as long as the side's.
func _level(side: String, opponent: RLRunSelfPlay.RLListedOpponent, ratings: RLMetricSeries) -> RLMetricSeries:
	var points := _points_of([side, opponent.name])
	points.append(ratings.steps[0], ratings.times[0], opponent.rating)
	points.append(ratings.steps[-1], ratings.times[-1], opponent.rating)
	return points


func _points_of(key: Array) -> RLMetricSeries:
	if not _data.has(key):
		_data[key] = RLMetricSeries.new(null)
	_data[key].clear()
	return _data[key]


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size.y = RLTheme.line_height(self, LINES)
