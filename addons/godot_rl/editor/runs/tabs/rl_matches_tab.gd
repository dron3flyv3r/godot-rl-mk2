@tool
class_name RLMatchesTab
extends RLRunTab
## The Matches tab of a run: tiles on top, then every RLMatchesCard found, each in a card frame. It is there for every run; one
## without matches says what a match needs.

const RLCardFrame := preload("res://addons/godot_rl/editor/ui/card_frame.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const RLMatchTiles := preload("res://addons/godot_rl/editor/runs/matches/match_tiles.gd")
const RLEmptyNote := preload("res://addons/godot_rl/editor/runs/matches/empty_note.gd")
const RLWidth := RLMatchesCard.RLWidth
const WIDE_TO_NARROW := 1.85

var tiles: RLMatchTiles
var empty: RLEmptyNote
var cards: Array[RLMatchesCard] = []
var frames: Array[RLCardFrame] = []

var _runs: RLRunSet
var _content: VBoxContainer


func title() -> String:
	return "Matches"


func order() -> int:
	return 15


func icon_name() -> StringName:
	return &"Groups"


func build(context: RLEditorContext, runs: RLRunSet) -> Control:
	_runs = runs
	tiles = RLMatchTiles.new()
	empty = RLEmptyNote.new("This run has no matches", "A match needs an RLEnvironment with two sides that ends with end_match().")
	_content = VBoxContainer.new()
	_content.add_child(tiles)
	var row: HBoxContainer = null
	for view in ViewCatalog.create(RLMatchesCard, context):
		var card: RLMatchesCard = view
		var frame := RLCardFrame.new(card, context)
		cards.append(card)
		frames.append(frame)
		if card.width() == RLWidth.FULL:
			row = null
			_content.add_child(frame)
			continue
		if row == null:
			row = HBoxContainer.new()
			_content.add_child(row)
		frame.size_flags_stretch_ratio = WIDE_TO_NARROW if card.width() == RLWidth.WIDE else 1.0
		row.add_child(frame)
	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	column.add_child(empty)
	column.add_child(_content)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.add_child(column)
	return scroll


func show(entry: RLRunEntry) -> void:
	var sides := RLRunSides.new(entry, _runs)
	_content.visible = sides.has_matches()
	empty.visible = not _content.visible
	if empty.visible:
		return
	tiles.show_sides(sides)
	for frame in frames:
		frame.show_subject(sides)


## The card of class `script`, or null.
func card_of(script: Script) -> RLMatchesCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null
