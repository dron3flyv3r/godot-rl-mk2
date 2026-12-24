@tool
extends VBoxContainer
## One side's saved versions, newest first, then its listed opponents: when each was saved, its rating, how the newest agents
## do against it, and a button to play against it. Rows are made again only when other versions are there. Preloaded, no class_name.

const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const RLResultsBar := preload("res://addons/godot_rl/editor/runs/matches/results_bar.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

enum RLColumn { NAME, SAVED_AT, RATING, RESULTS, PLAY }

const HEADERS := {
	RLColumn.NAME: "Version",
	RLColumn.SAVED_AT: "Saved at",
	RLColumn.RATING: "Rating",
	RLColumn.RESULTS: "Newest against it (last 100)",
	RLColumn.PLAY: "",
}
const FIXED := "fixed"

signal play_requested(opponent: RLOpponentCell)
signal export_requested()


## A row: something to play against.
class RLOpponentCell:
	var name := ""
	var saved_at := ""
	var rating := 0.0
	## Relative to the run's folder; empty for the game's own heuristic.
	var folder := ""
	var results: RLRunMatches.RLResults


var header := RLSectionHeader.new()
var export_button := Button.new()
var grid := GridContainer.new()
var opponents: Array[RLOpponentCell] = []


func _init() -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.title_label().size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.title_label().horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
	export_button.text = "Export opponents…"
	export_button.tooltip_text = "Save some of these versions as difficulty levels for your game"
	export_button.pressed.connect(func() -> void: export_requested.emit())
	header.add_tool(export_button)
	add_child(header)
	grid.columns = RLColumn.size()
	for column: RLColumn in HEADERS:
		var label := Label.new()
		label.text = HEADERS[column]
		label.clip_text = column == RLColumn.RESULTS
		label.tooltip_text = HEADERS[column]
		label.mouse_filter = Control.MOUSE_FILTER_PASS
		grid.add_child(label)
	add_child(grid)


func show_side(side: RLRunSides.RLRunSide, title: String, refusal: String) -> void:
	header.title = title
	export_button.disabled = side.line_up.versions.is_empty()
	var next := _opponents_of(side.line_up)
	if next.map(_name_of) != opponents.map(_name_of):
		_make_rows(next.size())
	opponents = next
	for row in opponents.size():
		_show_row(row, opponents[row], refusal)


func cell(row: int, column: RLColumn) -> Control:
	return grid.get_child((row + 1) * RLColumn.size() + column)


static func _name_of(opponent: RLOpponentCell) -> String:
	return opponent.name


static func _opponents_of(line_up: RLRunSelfPlay.RLLineUp) -> Array[RLOpponentCell]:
	var found: Array[RLOpponentCell] = []
	for i in range(line_up.versions.size() - 1, -1, -1):
		var version := line_up.versions[i]
		found.append(_opponent("v%d" % version.id, ChartMath.steps_label(version.step), version.rating, version.folder, version.results))
	for listed in line_up.opponents:
		found.append(_opponent(listed.name, FIXED, listed.rating, listed.folder, listed.results))
	return found


static func _opponent(name_: String, saved_at: String, rating: float, folder: String, results: RLRunMatches.RLResults) -> RLOpponentCell:
	var made := RLOpponentCell.new()
	made.name = name_
	made.saved_at = saved_at
	made.rating = rating
	made.folder = folder
	made.results = results
	return made


func _make_rows(count: int) -> void:
	for i in range(grid.get_child_count() - 1, RLColumn.size() - 1, -1):
		var child := grid.get_child(i)
		grid.remove_child(child)
		child.queue_free()
	for row in count:
		var play := Button.new()
		play.text = "Play against…"
		play.pressed.connect(func() -> void: play_requested.emit(opponents[row]))
		for control: Control in [Label.new(), RLMonoLabel.new(), RLMonoLabel.new(), RLResultsBar.new(), play]:
			grid.add_child(control)


func _show_row(row: int, opponent: RLOpponentCell, refusal: String) -> void:
	(cell(row, RLColumn.NAME) as Label).text = opponent.name
	(cell(row, RLColumn.SAVED_AT) as Label).text = opponent.saved_at
	(cell(row, RLColumn.RATING) as Label).text = RunText.count(roundi(opponent.rating))
	(cell(row, RLColumn.RESULTS) as RLResultsBar).show_results(opponent.results)
	var play := cell(row, RLColumn.PLAY) as Button
	play.disabled = not refusal.is_empty()
	play.tooltip_text = refusal if play.disabled else "Play a match against it, or watch the newest agent do so"


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		for column in RLColumn.size():
			(grid.get_child(column) as Label).add_theme_color_override(&"font_color", RLTheme.dim_text(self))
