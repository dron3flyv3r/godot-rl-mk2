@tool
class_name RLMatchResultsCard
extends RLMatchesCard
## The Results card of the Matches tab: how the latest matches ended. For sides that are alike against each kind of opponent, since
## the newest version against itself wins as often as it loses; else for each side.

const RLResultsBar := preload("res://addons/godot_rl/editor/runs/matches/results_bar.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLKind := RLRunMatches.RLOpponentKind

var rows: GridContainer
var note: Label


func title() -> String:
	return "Results"


func hint() -> String:
	return "last 500 matches: won, draw, lost (%)"


func order() -> int:
	return 20


func width() -> RLWidth:
	return RLWidth.NARROW


func build_body(_context: RLEditorContext) -> Control:
	rows = GridContainer.new()
	rows.columns = 2
	note = Label.new()
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.theme_changed.connect(func() -> void:
		if note.get_theme_color(&"font_color") != RLTheme.dim_text(note):
			note.add_theme_color_override(&"font_color", RLTheme.dim_text(note)))
	var body := VBoxContainer.new()
	body.add_child(rows)
	body.add_child(note)
	return body


func show(sides: RLRunSides) -> void:
	var bars: Dictionary[String, RLRunMatches.RLResults] = {}
	var itself: RLRunMatches.RLResults = null
	if sides.sides.size() == 1:
		var against := sides.sides[0].results.against
		itself = against.get(RLKind.LIVE)
		if against.has(RLKind.SAVED):
			bars["Against saved versions"] = against[RLKind.SAVED]
		if against.has(RLKind.FIXED):
			bars["Against listed opponents" if sides.self_play.has_self_play() else "Against the others"] = against[RLKind.FIXED]
	else:
		for side in sides.sides:
			bars[_describe(side)] = side.results.results
	_show_bars(bars)
	note.visible = itself != null
	if note.visible:
		note.text = "Newest against itself: %s, %s. Both sides are the same agent%s." % [
				_count(itself.total(), "result", "results"), _count(itself.draw, "draw", "draws"),
				", so these do not count for the rating" if sides.self_play.has_self_play() else ""]


## The bars shown, by their caption.
func shown() -> Dictionary[String, RLRunMatches.RLResults]:
	var found: Dictionary[String, RLRunMatches.RLResults] = {}
	for i in range(0, rows.get_child_count(), 2):
		found[(rows.get_child(i) as Label).text] = (rows.get_child(i + 1) as RLResultsBar).results
	return found


static func _describe(side: RLRunSides.RLRunSide) -> String:
	return side.name if side.line_up == null else "%s · %s" % [side.name, RunText.count(roundi(side.line_up.rating))]


static func _count(amount: int, one: String, many: String) -> String:
	return "%s %s" % [RunText.count(amount), one if amount == 1 else many]


func _show_bars(bars: Dictionary[String, RLRunMatches.RLResults]) -> void:
	while rows.get_child_count() > bars.size() * 2:
		var last := rows.get_child(-1)
		rows.remove_child(last)
		last.queue_free()
	while rows.get_child_count() < bars.size() * 2:
		rows.add_child(Label.new())
		rows.add_child(RLResultsBar.new())
	var at := 0
	for caption in bars:
		(rows.get_child(at) as Label).text = caption
		(rows.get_child(at + 1) as RLResultsBar).show_results(bars[caption])
		at += 2
