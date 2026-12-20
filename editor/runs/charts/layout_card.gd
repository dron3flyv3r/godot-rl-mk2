@tool
extends "res://addons/godot_rl/editor/runs/charts/chart_frame.gd"
## The card of a chart of the project's layout: a ChartFrame titled by its entry (RLChartEntry.title()) whose body the
## entry builds, with the menu Edit…, Move to group ▸, Remove. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

const MENU_ITEMS: Array[CardMenu.Item] = [CardMenu.Item.EDIT, CardMenu.Item.MOVE, CardMenu.Item.REMOVE]

var entry: RLChartEntry


func _init(entry_: RLChartEntry, context: RLEditorContext, runs: RunSet, sync: ChartSync) -> void:
	super(entry_.title())
	entry = entry_
	set_body(entry.build(context, runs, sync))
	set_menu(CardMenu.new(MENU_ITEMS, entry.group))


## Shows `shown` in the entry's chart; its title follows (a metric's label is known once a run with it is read).
func show_runs(shown: Array[RunEntry]) -> void:
	entry.show_runs(shown)
	set_title(entry.title())
