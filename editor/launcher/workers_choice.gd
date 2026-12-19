@tool
extends RefCounted
## The worker count picked in the Train menu's Workers submenu for the next launch: Auto (the node's own layout), one
## process (as without the node), or a fixed count, and whether to measure the layout again first. It is the editor's
## state, kept on the editor context (of()); the node keeps its own setting. The next training launch carries it
## (apply_to()) and it goes back to the default: it is for that launch only. Preloaded, no class_name.

const LayoutCache := preload("res://addons/godot_rl/editor/launcher/layout_cache.gd")
const MultiProcessNode := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd")

signal changed()

## What the pick says.
enum Mode { AUTO, ONE_PROCESS, FIXED }

var mode := Mode.AUTO:
	set(value):
		if value != mode:
			mode = value
			changed.emit()
## The count of FIXED.
var count := 0:
	set(value):
		if value != count:
			count = value
			changed.emit()
## Measure the layout again before the next run.
var recalibrate := false:
	set(value):
		if value != recalibrate:
			recalibrate = value
			changed.emit()


## The editor's choice: one object per context.
static func of(context: RLEditorContext) -> RefCounted:
	return context.workers_choice


## Puts the pick into a training `request` (RLLaunchRequest workers, recalibrate); true when it changed the request.
## Other launches (a scene check, play) are left as they are.
func apply_to(request: RLLaunchRequest) -> bool:
	if is_default() or not request.mode.writes_run() or request.mode.is_check():
		return false
	match mode:
		Mode.ONE_PROCESS:
			request.workers = 0
		Mode.FIXED:
			request.workers = count
	request.recalibrate = recalibrate
	return true


## Back to the default: Auto, no recalibration.
func reset() -> void:
	pick(Mode.AUTO)
	recalibrate = false


## Picks Auto, one process or a fixed count.
func pick(mode_: Mode, count_ := 0) -> void:
	mode = mode_
	count = count_ if mode_ == Mode.FIXED else 0


## True when the pick is the default (nothing changes in the launch).
func is_default() -> bool:
	return mode == Mode.AUTO and not recalibrate


## "Auto", "One process", "4 workers": the pick in words.
func label() -> String:
	match mode:
		Mode.ONE_PROCESS:
			return "One process"
		Mode.FIXED:
			return "%d workers" % count
	return "Auto"


## What the Train entries add to their detail: "Auto workers", "Auto 6 × 16" when `scene` has a measured layout, "single
## process", "4 workers".
## `node` is the scene's RLMultiProcess when known: its fixed numbers pick the measured layout Auto would use.
func detail(scene := "", node: Object = null) -> String:
	match mode:
		Mode.ONE_PROCESS:
			return "single process"
		Mode.FIXED:
			return "%d workers" % count
	var measured := LayoutCache.find(scene, MultiProcessNode.fixed_workers(node), MultiProcessNode.fixed_copies(node))
	return "Auto workers" if measured == null else "Auto " + measured.layout_text()
