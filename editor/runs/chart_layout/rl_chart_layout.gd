@tool
class_name RLChartLayout
extends Resource
## The charts the user added to the Runs page's Charts tab, for the whole project: saved at PATH, so it is versioned with
## the project and shared by everyone on it. How the tab looks for one user (folded groups, columns) is not here: that
## is per-user UI state (RLUiStateKey).

const PATH := "res://godot_rl/chart_layout.tres"

@export var entries: Array[RLChartEntry] = []
