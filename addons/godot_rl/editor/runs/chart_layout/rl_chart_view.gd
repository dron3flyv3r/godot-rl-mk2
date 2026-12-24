@tool
@abstract
class_name RLChartView
extends VBoxContainer
## What an RLChartEntry builds for its chart card: the card's body. The view keeps whatever the chart needs to be drawn
## (its line charts, the labels the runs gave its metrics, the state of an analysis a later kind computes), so the
## entry stays plain data that is saved, copied and compared. It is told the shown runs with show_runs() when they
## change or their metrics grow, and names its card with title().

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The card's title now (a metric's label is known once a run with it was read).
@abstract func title() -> String


## The runs shown in the charts changed, or their metrics grew: draw `shown`.
@abstract func show_runs(shown: Array[RLRunEntry]) -> void
