@tool
class_name RLToolChart
extends RLChartEntry
## A chart a tool draws of the shown runs. Every tool marked [RunChart] in C# can be one; its form asks which, then that tool's options.
## The tool is stored by its id, so a tool that is gone (another branch, an addon removed) leaves a note in the card, never an error.

const RLToolChartForm := preload("res://addons/godot_rl/editor/tools/chart/tool_chart_form.gd")
const RLToolChartView := preload("res://addons/godot_rl/editor/tools/chart/tool_chart_view.gd")

const MENU_LABEL := "Chart of a tool…"
const NO_TOOL := "Choose a tool."

@export var tool_id := ""
## The tool's name when it was chosen: the title while the tool itself is not there to say it.
@export var tool_name := ""
## The tool's options as they were set here, by name; the others have the tool's own values.
@export var options := {}
## The card's title; empty: the tool's name.
@export var custom_title := ""


func menu_label() -> String:
	return MENU_LABEL


func is_available(context: RLEditorContext) -> bool:
	return context.tools.is_ready()


func build_editor(context: RLEditorContext, runs: RLRunSet) -> Control:
	return RLToolChartForm.new(self, context, runs)


func problem() -> String:
	return NO_TOOL if tool_id.is_empty() else ""


func build(context: RLEditorContext, _runs: RLRunSet, sync: RLChartSync) -> RLChartView:
	return RLToolChartView.new(self, context, sync)


func title() -> String:
	return custom_title if not custom_title.is_empty() else tool_name
