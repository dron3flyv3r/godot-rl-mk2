@tool
@abstract
class_name RLChartEntry
extends Resource
## One chart the user added to the Runs page's Charts tab with + Chart, saved in the project's chart layout
## (RLChartLayout). A kind of chart is one subclass (a chart of chosen metrics, RLMetricChart; a chart a C# analysis
## computes, later): + Chart offers one menu item per subclass found that is_available(), and the layout file stores
## the entries as resources, so a new kind is one new class_name file. The chart is drawn in a chart card at the end of
## its group, its body made by build(); it is told the shown runs with show_runs() when they change or their metrics
## grow. Adding or editing one opens a dialog that hosts build_editor()'s form over the entry (a copy, when editing)
## with a Group choice under it; OK is enabled while problem() is empty.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

## The group of the Charts tab the chart is shown in.
@export var group := RLMetric.MetricGroup.GAME


## The chart card's title.
@abstract func title() -> String


## The menu item of + Chart that adds a chart of this kind ("Chart of metrics…").
@abstract func menu_label() -> String


## False where this kind cannot work (a chart a C# analysis computes, without .NET): + Chart leaves it out.
func is_available(_context: RLEditorContext) -> bool:
	return true


## The form that fills in this entry (which metrics, which analysis and its options), offering what `runs` has. It
## changes the entry as the user edits and emits the entry's `changed` signal after each change.
@abstract func build_editor(context: RLEditorContext, runs: RunSet) -> Control


## What keeps the entry from being added as it is ("Choose one or more metrics."); empty when nothing does.
func problem() -> String:
	return ""


## The chart card's body. Every line chart in it follows `sync` (sync.follow(chart)), so it shares the tab's axis,
## smoothing, raw values and zoom. Each call makes new controls, which the entry keeps for show_runs().
@abstract func build(context: RLEditorContext, runs: RunSet, sync: ChartSync) -> Control


## The runs shown in the charts changed, or their metrics grew: show `shown` in the body build() made last.
@abstract func show_runs(shown: Array[RunEntry]) -> void
