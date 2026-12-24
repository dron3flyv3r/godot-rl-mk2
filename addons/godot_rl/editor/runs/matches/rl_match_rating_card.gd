@tool
class_name RLMatchRatingCard
extends RLMatchesCard
## The Rating card of the Matches tab: how strong each side became.

const RLRatingChart := preload("res://addons/godot_rl/editor/runs/matches/rating_chart.gd")
const RLEmptyNote := preload("res://addons/godot_rl/editor/runs/matches/empty_note.gd")

var chart: RLRatingChart
var empty: RLEmptyNote


func title() -> String:
	return "Rating"


func hint() -> String:
	return "dots: saved versions, at their rating now" if chart != null and chart.visible else ""


func order() -> int:
	return 10


func width() -> RLWidth:
	return RLWidth.WIDE


func build_body(_context: RLEditorContext) -> Control:
	chart = RLRatingChart.new()
	chart.size_flags_vertical = Control.SIZE_EXPAND_FILL
	empty = RLEmptyNote.new("No rating in this run",
			"Add an RLSelfPlay under the RLAcademy, and the agents play against older versions and get a rating.")
	var body := VBoxContainer.new()
	body.add_child(chart)
	body.add_child(empty)
	return body


func show(sides: RLRunSides) -> void:
	chart.visible = sides.self_play.has_self_play()
	empty.visible = not chart.visible
	if chart.visible:
		chart.show_sides(sides)
