@tool
class_name RLOverviewTab
extends RLRunTab
## The Overview tab of a run: every RLRunCard found, each in a CardFrame, in its column() by order(). The two columns
## stand side by side where both fit at COLUMN_MIN_EM font sizes, the right one under the left one where they do not (a
## ColumnFlow), and scroll together. A card is hidden while it has nothing to say about the run. A card is shown the run
## when another run is shown and when the run moved (its RLRunEntry.revision grew); never twice the same.

const RLCardFrame := preload("res://addons/godot_rl/editor/ui/card_frame.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLColumnFlow := preload("res://addons/godot_rl/editor/ui/column_flow.gd")

## The narrowest a column gets before the right one goes under the left, in font sizes.
const COLUMN_MIN_EM := 22.0

var cards: Array[RLRunCard] = []
var frames: Array[RLCardFrame] = []

## The run the cards show, and its revision then.
var _shown: RLRunEntry
var _shown_revision := -1
var _columns := {}
var _flow: RLColumnFlow


func title() -> String:
	return "Overview"


func order() -> int:
	return 30


func build(context: RLEditorContext, _runs: RLRunSet) -> Control:
	var area := ScrollContainer.new()
	area.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_flow = RLColumnFlow.new()
	_flow.min_column_em = COLUMN_MIN_EM
	_flow.max_columns = RLRunCard.RLColumn.size()
	_flow.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	area.add_child(_flow)
	for column: RLRunCard.RLColumn in RLRunCard.RLColumn.values():
		var stack := VBoxContainer.new()
		_flow.add_child(stack)
		_columns[column] = stack
	for view in ViewCatalog.create(RLRunCard, context):
		var card: RLRunCard = view
		var frame := RLCardFrame.new(card, context)
		frame.visible = false
		(_columns[card.column()] as VBoxContainer).add_child(frame)
		cards.append(card)
		frames.append(frame)
	return area


func show(entry: RLRunEntry) -> void:
	if entry == _shown and entry != null and entry.revision == _shown_revision:
		return
	_shown = entry
	_shown_revision = entry.revision if entry != null else -1
	for frame in frames:
		frame.show_subject(entry)


## The card of class `script`, or null.
func card_of(script: Script) -> RLRunCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null


## The cards of `column`, top to bottom.
func cards_in(column: RLRunCard.RLColumn) -> Array[RLRunCard]:
	var found: Array[RLRunCard] = []
	for frame: RLCardFrame in (_columns[column] as VBoxContainer).get_children():
		found.append(frame.card as RLRunCard)
	return found


## How many columns the cards stand in now: two side by side, or one under the other.
func column_count() -> int:
	return _flow.columns()


## Whether `card` shows (false while it is not relevant to the run).
func is_card_shown(card: RLRunCard) -> bool:
	return frames[cards.find(card)].visible
