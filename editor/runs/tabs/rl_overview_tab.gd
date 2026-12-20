@tool
class_name RLOverviewTab
extends RLRunTab
## The Overview tab of a run: every RLRunCard found, each under a header with its heading(), in its column() by
## order(), the two columns scrolling on their own. A card is hidden while it has nothing to say about the run. Every
## card is filled when another run is shown; while a run trains, the cards that follow it are filled again on each of
## its updates.

const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

var cards: Array[RLRunCard] = []

var _frames: Array[Control] = []
## Per card, the entry it was last filled with.
var _filled_with: Array[RunEntry] = []
var _columns := {}


func title() -> String:
	return "Overview"


func order() -> int:
	return 30


func build(context: RLEditorContext, _runs: RunSet) -> Control:
	var area := HBoxContainer.new()
	for column: RLRunCard.Column in RLRunCard.Column.values():
		var scroll := ScrollContainer.new()
		scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
		var stack := VBoxContainer.new()
		stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		scroll.add_child(stack)
		area.add_child(scroll)
		_columns[column] = stack
	for view in ViewCatalog.create(RLRunCard, context):
		var card: RLRunCard = view
		var frame := _frame(card, context)
		frame.visible = false
		(_columns[card.column()] as VBoxContainer).add_child(frame)
		cards.append(card)
		_frames.append(frame)
		_filled_with.append(null)
	return area


func show_run(entry: RunEntry) -> void:
	for i in cards.size():
		var relevant := entry != null and cards[i].is_relevant(entry)
		_frames[i].visible = relevant
		if relevant and (_filled_with[i] != entry or cards[i].follows_live_run()):
			cards[i].fill(entry)
			_filled_with[i] = entry


## The shown card of class `script`, or null.
func card_of(script: Script) -> RLRunCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null


## The cards of `column`, top to bottom.
func cards_in(column: RLRunCard.Column) -> Array[RLRunCard]:
	var found: Array[RLRunCard] = []
	for frame in (_columns[column] as VBoxContainer).get_children():
		found.append(cards[_frames.find(frame)])
	return found


## Whether `card` shows (false while it is not relevant to the run).
func is_card_shown(card: RLRunCard) -> bool:
	return _frames[cards.find(card)].visible


func _frame(card: RLRunCard, context: RLEditorContext) -> Control:
	var frame := VBoxContainer.new()
	var header := SectionHeader.new(card.heading())
	header.icon_name = card.icon_name()
	frame.add_child(header)
	frame.add_child(card.build(context))
	return frame
