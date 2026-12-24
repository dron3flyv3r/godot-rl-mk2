@tool
@abstract
class_name RLModelCard
extends RLCard
## A card of the Models page's detail area (Origin, Runs on, Used by, ...): a framed card (RLCard) that shows one aspect
## of the selected model. A card is one class_name script extending this, found when the page is built, so a new card is
## one new file. Cards with the same row() sit side by side; rows run top to bottom by their number, cards by order().
## The default body is a caption / value grid; a card with another body overrides build_body().

const RLValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const RLModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")

## The caption / value rows of the default body (made with it; a card with another body has none).
var grid: RLValueGrid


## Which row of cards this one is in (lower first).
func row() -> int:
	return 0


## The card's body, once: a caption / value grid by default.
func build_body(_context: RLEditorContext) -> Control:
	grid = RLValueGrid.new()
	return grid


func is_relevant(_details: RLModelDetails) -> bool:
	return true


## Shows the selected model.
@abstract func show(details: RLModelDetails) -> void
