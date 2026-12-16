@tool
@abstract
class_name RLModelCard
extends RLEditorView
## A card of the Models page's detail area (Origin, Runs on, Used by, ...): a titled box that shows one aspect of the
## selected model. A card is one class_name script extending this, found when the page is built, so a new card is one
## new file. Cards with the same row() sit side by side; rows run top to bottom by their number, cards by order().
## The default body is a caption / value grid; a card with another body overrides build_body().

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")

## The caption / value rows of the default body (made with it; a card with another body has none).
var grid: ValueGrid


## Which row of cards this one is in (lower first).
func row() -> int:
	return 0


## Dim text at the right end of the title ("must match the agent").
func hint() -> String:
	return ""


## The card's body, once.
func build_body(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


## Shows the selected model.
@abstract func show_model(details: ModelDetails) -> void


## The card with its title bar around the body.
func build(context: RLEditorContext) -> Control:
	var card := VBoxContainer.new()
	card.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var header := SectionHeader.new(title())
	header.hint = hint()
	card.add_child(header)
	var body := build_body(context)
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	card.add_child(body)
	return card
