@tool
extends RefCounted
## The part of the Charts tab that comes from the project's chart layout (a ChartLayoutStore): a card per layout entry
## at the end of its group (LayoutCard: Edit…, Move to group ▸, Remove), the + Chart menu and the dialog a kind opens,
## Hide in the built-in charts' menus, the Hidden charts ▸ that shows one again, and Reset layout… (after a
## confirmation). Every change goes through the store,
## which saves it and announces it; the cards are then made again from the layout. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ChartLayoutStore := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_layout_store.gd")
const ChartEntryDialog := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_entry_dialog.gd")
const ChartGroup := preload("res://addons/godot_rl/editor/runs/charts/chart_group.gd")
const ChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")
const ChartFrame := preload("res://addons/godot_rl/editor/runs/charts/chart_frame.gd")
const LayoutCard := preload("res://addons/godot_rl/editor/runs/charts/layout_card.gd")
const CardMenu := preload("res://addons/godot_rl/editor/runs/charts/card_menu.gd")
const AddChartMenu := preload("res://addons/godot_rl/editor/runs/charts/add_chart_menu.gd")
const ConfirmDialog := preload("res://addons/godot_rl/editor/runs/confirm_dialog.gd")

const RESET_TITLE := "Reset chart layout"
const RESET_QUESTION := "Remove the charts added to this project and show the hidden charts again? The layout is shared with everyone on the project."
const RESET_OK := "Reset"
const BUILT_IN_ITEMS: Array[CardMenu.Item] = [CardMenu.Item.HIDE]

var store: ChartLayoutStore
var add_menu: AddChartMenu
## The cards of the layout's entries, in layout order.
var cards: Array[LayoutCard] = []
## The dialog open now (adding or editing a chart), or null.
var dialog: ChartEntryDialog

var _context: RLEditorContext
var _runs: RunSet
var _sync: ChartSync
var _groups: Dictionary
var _anchor: Control


## `groups` maps each RLMetric.MetricGroup to its ChartGroup; `anchor` is where the confirmation goes; `hidden_titles`
## answers (metric name -> title) for the built-in charts hidden now.
func _init(store_: ChartLayoutStore, context: RLEditorContext, runs: RunSet, sync: ChartSync, groups: Dictionary,
		anchor: Control, hidden_titles: Callable) -> void:
	store = store_
	_context = context
	_runs = runs
	_sync = sync
	_groups = groups
	_anchor = anchor
	add_menu = AddChartMenu.new(context, hidden_titles)
	add_menu.kind_chosen.connect(open_add)
	add_menu.unhide_chosen.connect(store.unhide_chart)
	add_menu.reset_chosen.connect(ask_reset)


## Drops the cards and makes one per entry of the layout, at the end of its group.
func rebuild() -> void:
	for card in cards:
		card.get_parent().remove_child(card)
		card.queue_free()
	cards.clear()
	for entry in store.layout.entries:
		var card := LayoutCard.new(entry, _context, _runs, _sync)
		card.menu.chosen.connect(_on_card_item.bind(entry))
		card.menu.moved.connect(_on_moved.bind(entry))
		cards.append(card)
		(_groups[entry.group] as ChartGroup).add_layout_card(card)


func show_runs(shown: Array[RunEntry]) -> void:
	for card in cards:
		card.show_runs(shown)


## Gives a built-in chart its menu: Hide.
func add_hide_menu(card: ChartFrame, metric_name: StringName) -> void:
	card.set_menu(CardMenu.new(BUILT_IN_ITEMS))
	card.menu.chosen.connect(func(_item: CardMenu.Item) -> void: store.hide_chart(metric_name))


func is_hidden(metric_name: StringName) -> bool:
	return store.is_hidden(metric_name)


## Opens the dialog that adds a chart of `kind` (an RLChartEntry script).
func open_add(kind: Script) -> ChartEntryDialog:
	return _open(kind.new(), ChartEntryDialog.Purpose.ADD, store.add)


## Opens the dialog that edits `entry`, on a copy: Save puts the copy in its place.
func open_edit(entry: RLChartEntry) -> ChartEntryDialog:
	return _open(entry.duplicate(true), ChartEntryDialog.Purpose.EDIT,
			store.replace)


## Asks before the layout goes back to the defaults; returns the question.
func ask_reset() -> ConfirmationDialog:
	return ConfirmDialog.ask(_anchor, RESET_TITLE, RESET_QUESTION, RESET_OK, store.reset)


func _open(entry: RLChartEntry, purpose: ChartEntryDialog.Purpose, on_finished: Callable) -> ChartEntryDialog:
	dialog = ChartEntryDialog.new(entry, _context, _runs, purpose, on_finished)
	dialog.tree_exited.connect(func() -> void: dialog = null)
	dialog.open()
	return dialog


func _on_card_item(item: CardMenu.Item, entry: RLChartEntry) -> void:
	match item:
		CardMenu.Item.EDIT:
			open_edit(entry)
		CardMenu.Item.REMOVE:
			store.remove(entry)


func _on_moved(group: RLMetric.MetricGroup, entry: RLChartEntry) -> void:
	store.move(entry, group)
