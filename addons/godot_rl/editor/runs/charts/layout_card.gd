@tool
extends "res://addons/godot_rl/editor/runs/charts/chart_frame.gd"
## The card of a chart of the project's layout: a ChartFrame whose body is the view its entry builds (RLChartView), titled
## by it, with the menu Edit…, Move to group ▸, Remove. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

const MENU_ITEMS: Array[CardMenu.Item] = [CardMenu.Item.EDIT, CardMenu.Item.MOVE, CardMenu.Item.REMOVE]

var entry: RLChartEntry
## What the entry drew the chart with; it keeps the chart's state.
var view: RLChartView


func _init(entry_: RLChartEntry, context: RLEditorContext, runs: RunSet, sync: ChartSync) -> void:
	entry = entry_
	view = entry.build(context, runs, sync)
	super(view.title())
	set_body(view)
	set_menu(CardMenu.new(MENU_ITEMS, entry.group))


## Shows `shown` in the chart; its title follows (a metric's label is known once a run with it is read).
func show_runs(shown: Array[RunEntry]) -> void:
	view.show_runs(shown)
	set_title(view.title())
