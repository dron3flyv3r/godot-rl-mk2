@tool
class_name RLModelDetailsTab
extends RLModelTab
## The model view's Details tab: every RLModelCard found (Origin, Runs on, Used by, ...), each in a CardFrame, in rows,
## cards with the same row() side by side as far as they fit at CARD_MIN_EM font sizes each (a ColumnFlow: one column
## when narrow), rows by their number, cards by order(). A new card is one new class_name file.

const RLCardFrame := preload("res://addons/godot_rl/editor/ui/card_frame.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLColumnFlow := preload("res://addons/godot_rl/editor/ui/column_flow.gd")

## The narrowest a card gets before the cards of a row go under each other, in font sizes.
const CARD_MIN_EM := 16.0

## Every card, in the order they are shown.
var cards: Array[RLModelCard] = []
var frames: Array[RLCardFrame] = []


func title() -> String:
	return "Details"


func order() -> int:
	return 10


func build(context: RLEditorContext) -> Control:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var rows_of_cards := {}
	for view in ViewCatalog.create(RLModelCard, context):
		var card: RLModelCard = view
		var row_cards: Array = rows_of_cards.get_or_add(card.row(), [])
		row_cards.append(card)
	var numbers := rows_of_cards.keys()
	numbers.sort()
	for number in numbers:
		var line := RLColumnFlow.new()
		line.min_column_em = CARD_MIN_EM
		for card: RLModelCard in rows_of_cards[number]:
			var frame := RLCardFrame.new(card, context)
			line.add_child(frame)
			cards.append(card)
			frames.append(frame)
		column.add_child(line)
	scroll.add_child(column)
	return scroll


func show(details: RLModelDetails) -> void:
	for frame in frames:
		frame.show_subject(details)


## The card of script `script`, or null.
func card_of(script: Script) -> RLModelCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null
