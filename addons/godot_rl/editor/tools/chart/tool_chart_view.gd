@tool
extends RLChartView
## The card of an RLToolChart: the tool's result over the shown runs, its line charts sharing the tab's axis, smoothing and zoom, and a
## dim note when there is none to show. The tool opens again on other runs, and follows the ones it has while the card is on screen.
## Preloaded, no class_name.

const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLResultArea := preload("res://addons/godot_rl/editor/tools/page/result_area.gd")
const RLResultViews := preload("res://addons/godot_rl/editor/tools/results/result_views.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const ToolSubject := preload("res://addons/godot_rl/editor/tools/tool_subject.gd")

const GONE := "This project has no tool %s."

var entry: RLToolChart
## Null before the runs are known.
var tool: RLOpenTool
var note := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var result := RLResultArea.new()

var _context: RLEditorContext
var _sync: RLChartSync


func _init(entry_: RLToolChart, context: RLEditorContext, sync: RLChartSync) -> void:
	entry = entry_
	_context = context
	_sync = sync
	note.visible = false
	add_child(note)
	# The card grows to the height of the result; a wide one scrolls sideways.
	var scroll := ScrollContainer.new()
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	result.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.add_child(result)
	add_child(scroll)


func title() -> String:
	return entry.title()


func show_runs(shown: Array[RLRunEntry]) -> void:
	var folders: Array[RLRunFolder] = []
	for run in shown:
		folders.append(run.run)
	var subject := ToolSubject.of_shown(folders, _context)
	if tool == null:
		tool = RLOpenTool.new(_context.tools, entry.tool_id, subject, entry.options)
		tool.released.connect(result.clear)
		tool.changed.connect(_refresh)
	elif tool.subject != subject:
		# The inputs the tool took by itself were the runs of before.
		tool.close()
		tool.saved = entry.options
		tool.reopen(subject)


func _process(delta: float) -> void:
	if tool == null or not is_visible_in_tree():
		return
	if not _context.tools.is_ready():
		note.say(_context.tools.notice())
	tool.poll(delta)


func _refresh() -> void:
	if tool.is_gone:
		note.say(GONE % entry.tool_id)
		return
	var moment := tool.moment
	note.say(moment.reason if not moment.is_busy() else "")
	result.show_tree(moment.result, tool.handle)
	if result.visible:
		RLResultViews.follow(result.picture, _sync)
