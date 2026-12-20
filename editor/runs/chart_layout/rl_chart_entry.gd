@tool
@abstract
class_name RLChartEntry
extends Resource
## One chart the user added to the Runs page's Charts tab with + Chart, saved in the project's chart layout
## (RLChartLayout). A kind of chart is one subclass (a chart of chosen metrics; a chart a C# analysis computes, later):
## + Chart offers one menu item per subclass found, and the layout file stores the entries as resources, so a new kind
## is one new class_name file. The chart is drawn in a chart card under its group's header.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

## The group of the Charts tab the chart is shown in.
@export var group := RLMetric.MetricGroup.GAME


## The chart card's title.
@abstract func title() -> String


## The menu item of + Chart that adds a chart of this kind ("Chart of metrics…").
@abstract func menu_label() -> String


## The form that fills in a new or edited entry of this kind (which metrics, which analysis and its options). It emits
## the entry's `changed` signal when the user confirms.
@abstract func build_editor(context: RLEditorContext, runs: RunSet) -> Control


## The chart card's body.
@abstract func build(context: RLEditorContext, runs: RunSet) -> Control


## The runs shown in the charts changed, or their metrics grew: show `shown`.
@abstract func show_runs(shown: Array[RunEntry]) -> void
