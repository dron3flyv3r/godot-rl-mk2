@tool
class_name RLMatchVersionsCard
extends RLMatchesCard
## The saved versions of the run, a table for each side that has them, to play against or export as opponents for the game.

const RLVersionTable := preload("res://addons/godot_rl/editor/runs/matches/version_table.gd")
const RLEmptyNote := preload("res://addons/godot_rl/editor/runs/matches/empty_note.gd")
const RLColumnFlow := preload("res://addons/godot_rl/editor/ui/column_flow.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const MIN_TABLE_EM := 34.0

var tables: Array[RLVersionTable] = []
var empty: RLEmptyNote

var _context: RLEditorContext
var _flow: RLColumnFlow
var _shown: RLRunSides


func title() -> String:
	return "Versions"


## Each table has a header of its own, with its export button.
func heading() -> String:
	return title() if _shown == null or _shown.with_versions().is_empty() else ""


func order() -> int:
	return 30


func build_body(context: RLEditorContext) -> Control:
	_context = context
	_flow = RLColumnFlow.new()
	_flow.min_column_em = MIN_TABLE_EM
	_flow.max_columns = 2
	empty = RLEmptyNote.new("No saved versions in this run", "They come with RLSelfPlay too.")
	var body := VBoxContainer.new()
	body.add_child(_flow)
	body.add_child(empty)
	return body


func show(sides: RLRunSides) -> void:
	_shown = sides
	var with_versions := sides.with_versions()
	empty.visible = with_versions.is_empty()
	while tables.size() < with_versions.size():
		_add_table()
	for i in tables.size():
		tables[i].visible = i < with_versions.size()
		if tables[i].visible:
			tables[i].show_side(with_versions[i], "Versions" if sides.sides.size() == 1 else "Versions of %s" % with_versions[i].name, _refusal())


func _add_table() -> void:
	var index := tables.size()
	var table := RLVersionTable.new()
	table.play_requested.connect(func(opponent: RLVersionTable.RLOpponentCell) -> void:
		RLPlayAgainstDialog.open_for(_context, _shown, _shown.with_versions()[index], opponent))
	table.export_requested.connect(func() -> void:
		RLExportOpponentsDialog.open_for(_context, _shown, _shown.with_versions()[index]))
	tables.append(table)
	_flow.add_child(table)


## Why nothing can be played now; empty when it can.
func _refusal() -> String:
	if not EditorLaunches.is_available():
		return "Playing from the editor needs the .NET build of Godot."
	return "A game is already running; stop it first." if _context.hub.is_busy() else ""
