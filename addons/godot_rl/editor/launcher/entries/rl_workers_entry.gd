@tool
class_name RLWorkersEntry
extends RLSubmenuLauncherEntry
## Workers: picks how many worker processes the next launch trains with (Auto, one process, a count) and whether to
## measure the layout again first. Listed only while the scene to train has an RLMultiProcess node. The pick is for the
## next launch only (WorkersChoice); the node keeps its own setting.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const SceneLayout := preload("res://addons/godot_rl/editor/launcher/scene_layout.gd")
const RLWorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")
const WorkersScene := preload("res://addons/godot_rl/editor/launcher/workers_scene.gd")

const COUNTS: Array[int] = [2, 4, 8]
const MIN_COUNT := 2
const ONE_PROCESS_DETAIL := "as without the node"
const RECALIBRATE := "Recalibrate before the next run"


func title() -> String:
	return "Workers"


func order() -> int:
	return 4


func icon_name() -> StringName:
	return &"Groups"


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func is_listed(context: RLEditorContext) -> bool:
	return WorkersScene.has_node(context)


func detail(context: RLEditorContext) -> String:
	return RLWorkersChoice.of(context).label()


func disabled_reason(context: RLEditorContext) -> String:
	return RLSceneLaunchEntry.BUSY if context.hub.is_busy() else ""


func choices(context: RLEditorContext) -> Array[RLSubmenuLauncherEntry.RLMenuChoice]:
	var choice: RefCounted = RLWorkersChoice.of(context)
	var node := WorkersScene.node_to_train(context)
	var measured := SceneLayout.measured(context.scene_to_train(), node)
	var items: Array[RLSubmenuLauncherEntry.RLMenuChoice] = [
		RLSubmenuLauncherEntry.RLMenuChoice.radio("Auto", choice.mode == RLWorkersChoice.RLMode.AUTO, "" if measured == null else measured.menu_text()),
		RLSubmenuLauncherEntry.RLMenuChoice.radio("One process", choice.mode == RLWorkersChoice.RLMode.ONE_PROCESS, ONE_PROCESS_DETAIL),
	]
	for count in counts():
		var detail_ := "cores − 1" if count == cores_minus_one() else ""
		items.append(RLSubmenuLauncherEntry.RLMenuChoice.radio("%d workers" % count, choice.mode == RLWorkersChoice.RLMode.FIXED and choice.count == count, detail_))
	items.append(RLSubmenuLauncherEntry.RLMenuChoice.flag(RECALIBRATE, choice.recalibrate))
	return items


func choose(context: RLEditorContext, index: int) -> void:
	var choice: RefCounted = RLWorkersChoice.of(context)
	var counts_ := counts()
	if index == 0:
		choice.pick(RLWorkersChoice.RLMode.AUTO)
	elif index == 1:
		choice.pick(RLWorkersChoice.RLMode.ONE_PROCESS)
	elif index - 2 < counts_.size():
		choice.pick(RLWorkersChoice.RLMode.FIXED, counts_[index - 2])
	else:
		choice.recalibrate = not choice.recalibrate


## The counts offered: 2, 4 and 8 that fit, and one less than the machine's cores.
static func counts() -> Array[int]:
	var found: Array[int] = []
	var limit := maxi(cores_minus_one(), MIN_COUNT)
	for count in COUNTS:
		if count <= limit:
			found.append(count)
	if limit not in found:
		found.append(limit)
	return found


static func cores_minus_one() -> int:
	return OS.get_processor_count() - 1
