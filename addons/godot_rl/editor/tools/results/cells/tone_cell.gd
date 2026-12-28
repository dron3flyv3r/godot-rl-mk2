@tool
extends "res://addons/godot_rl/editor/ui/table_cell.gd"
## A value in a tool's table with the colour of a tone, or a number in a metric's format ("67%"). Preloaded, no class_name.

const RLTextResult := preload("res://addons/godot_rl/editor/tools/results/text_result.gd")
const ToneColor := preload("res://addons/godot_rl/editor/tools/results/tone_color.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

const YES := "Yes"
const NO := "No"

var _tone: RLTextResult.RLTextTone
var _format: RLMetric.RLMetricFormat


func _init(value_: Variant, tone: RLTextResult.RLTextTone, format: RLMetric.RLMetricFormat) -> void:
	super(value_)
	_tone = tone
	_format = format


func text() -> String:
	if value is float:
		return ValueText.of(value, _format)
	if value is int:
		return RunText.count(value) if _format == RLMetric.RLMetricFormat.NUMBER else ValueText.of(value, _format)
	if value is bool:
		return YES if value else NO
	return value


func tooltip() -> String:
	return NumberText.exact(value) if value is float and _format == RLMetric.RLMetricFormat.NUMBER else text()


func color(control: Control) -> Color:
	return ToneColor.of(control, _tone, RLTheme.text(control))
