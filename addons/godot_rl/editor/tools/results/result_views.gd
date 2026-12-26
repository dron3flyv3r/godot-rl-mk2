@tool
extends RefCounted
## Stand-in for the pictures of results, which are built beside this page: a sentence is drawn, a line chart as an empty chart, and of
## any other result its kind. Preloaded, no class_name.

const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const TextResult := preload("res://addons/godot_rl/editor/tools/results/text_result.gd")
const LineChartResult := preload("res://addons/godot_rl/editor/tools/results/line_chart_result.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")


static func build(tree: Dictionary, _handle: RefCounted, _of_action: bool) -> Control:
	var kind: String = tree[ResultTree.RLKeys.KIND]
	if kind == "line_chart":
		return RLChart.new()
	var label := Label.new()
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.text = tree[TextResult.RLKeys.VALUE] if kind == "text" else kind
	return label


## False: build a new one.
static func update(_control: Control, _tree: Dictionary) -> bool:
	return false


## The line charts in `control` share the axis, smoothing and zoom of `sync` from now on.
static func follow(control: Control, sync: RLChartSync) -> void:
	if control is RLChart and not sync.charts().has(control):
		sync.follow(control as RLChart)
