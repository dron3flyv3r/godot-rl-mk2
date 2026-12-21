@tool
class_name RLChartLayout
extends Resource
## How the Runs page's Charts tab differs from its defaults for the whole project: the charts the user added (entries)
## and the built-in charts the user hid (hidden). Saved at PATH, so it is versioned with the project and shared by
## everyone on it; no file is the defaults. How the tab looks for one user (folded groups, columns) is not here: that is
## per-user UI state (RLUiStateKey). ChartLayoutStore reads and writes it.

const PATH := "res://godot_rl/chart_layout.tres"

@export var entries: Array[RLChartEntry] = []
## The metrics (RLMetric names) whose built-in chart is hidden.
@export var hidden: Array[StringName] = []
