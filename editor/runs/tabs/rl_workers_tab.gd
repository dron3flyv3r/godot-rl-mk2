@tool
class_name RLWorkersTab
extends RLRunTab
## The Workers tab of a run that trains in several processes: every RLWorkersCard found (the Layout card, the steps per
## second of each worker over time, every worker in a full-width table), each in a CardFrame, one under the other by
## order(). Shown only while the run's game reports workers.

const CardFrame := preload("res://addons/godot_rl/editor/ui/card_frame.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

var cards: Array[RLWorkersCard] = []
var frames: Array[CardFrame] = []


func title() -> String:
	return "Workers"


func order() -> int:
	return 20


func icon_name() -> StringName:
	return &"Groups"


func is_relevant(entry: RunEntry) -> bool:
	return entry != null and entry.is_trained_here() and (entry.section(RLRunWorkers) as RLRunWorkers).has_workers()


func build(context: RLEditorContext, _runs: RunSet) -> Control:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for view in ViewCatalog.create(RLWorkersCard, context):
		var card: RLWorkersCard = view
		var frame := CardFrame.new(card, context)
		column.add_child(frame)
		cards.append(card)
		frames.append(frame)
	scroll.add_child(column)
	return scroll


func show(entry: RunEntry) -> void:
	if not is_relevant(entry):
		return
	for frame in frames:
		frame.show_subject(entry)


## The card of class `script`, or null.
func card_of(script: Script) -> RLWorkersCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null


## The frame of the card of class `script`, or null.
func frame_of(script: Script) -> CardFrame:
	var card := card_of(script)
	return frames[cards.find(card)] if card != null else null
