@tool
class_name RLModelDetailsTab
extends RLModelTab
## The model view's Details tab: every RLModelCard found (Origin, Runs on, Used by, ...) in rows, cards with the same
## row() side by side, rows by their number, cards by order(). A new card is one new class_name file.

const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

## Every card, in the order they are shown.
var cards: Array[RLModelCard] = []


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
		cards.append(card)
		var row_cards: Array = rows_of_cards.get_or_add(card.row(), [])
		row_cards.append(card)
	var numbers := rows_of_cards.keys()
	numbers.sort()
	for number in numbers:
		var line := HBoxContainer.new()
		for card: RLModelCard in rows_of_cards[number]:
			line.add_child(card.build(context))
		column.add_child(line)
	scroll.add_child(column)
	return scroll


func show_model(details: ModelDetails) -> void:
	if details == null:
		return
	for card in cards:
		card.show_model(details)


## The card of script `script`, or null.
func card_of(script: Script) -> RLModelCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null
