@tool
class_name RLMultiProcessInspector
extends RLInspectorSection
## Under an RLMultiProcess node's own settings: the Layout block, which says what the layout will be and what an empty Sync
## means. Auto is measured by the first run and remembered per machine; a Fixed number is shown as set.

const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const LayoutCache := preload("res://addons/godot_rl/editor/launcher/layout_cache.gd")
const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")

const TITLE := "Layout"
const AUTO_LAYOUT := "Auto is measured by the first run (about 30 s) and remembered for this scene and machine."
const EMPTY_SYNC := "Empty Sync: synchronous rollouts for on-policy algorithms (PPO, A2C), streamed steps for off-policy ones (SAC)."
const LAGGED := "Policy lag 1: workers collect the next rollout while the learner updates."
const PAUSES := "Preview During Update is Pause: the window freezes while an update runs."


## The names of the node's properties, repeated by GodotRL.MultiProcess.MultiProcessProperties.
class Properties:
	const CLASS := &"RLMultiProcess"
	const WORKERS := &"Workers"
	const WORKER_COUNT := &"WorkerCount"
	const COPIES_PER_WORKER := &"CopiesPerWorker"
	const COPY_COUNT := &"CopyCount"
	const SYNC := &"Sync"
	const PREVIEW_DURING_UPDATE := &"PreviewDuringUpdate"
	const POLICY_LAG := &"PolicyLag"


## The values of RLLayoutChoice, repeated by that C# enum.
enum LayoutChoice { AUTO, FIXED }

## The values of RLPreviewDuringUpdate, repeated by that C# enum.
enum PreviewDuringUpdate { KEEP_RUNNING, PAUSE }


func title() -> String:
	return "Multi-process"


func order() -> int:
	return 20


func handles(object: Object) -> bool:
	return ScriptFamily.includes(object, Properties.CLASS)


func parse_end(object: Object, sink: InspectorSink) -> void:
	var box := InfoBox.new(TITLE)
	box.set_lines(lines_of(object))
	sink.add_control(box)


## The block's lines for `node`, from its settings.
func lines_of(node: Object) -> Array[InfoBox.Line]:
	var lines: Array[InfoBox.Line] = [InfoBox.Line.of(_layout_text(node), InfoBox.Tone.DIM)]
	var workers_fixed: bool = node.get(Properties.WORKERS) == LayoutChoice.FIXED
	var copies_fixed: bool = node.get(Properties.COPIES_PER_WORKER) == LayoutChoice.FIXED
	if not (workers_fixed and copies_fixed):
		var measured := LayoutCache.find(_scene_of(node))
		lines.append(InfoBox.Line.of(AUTO_LAYOUT if measured == null else measured.measured_text(), InfoBox.Tone.DIM))
	var sync: Object = node.get(Properties.SYNC)
	if sync == null:
		lines.append(InfoBox.Line.of(EMPTY_SYNC, InfoBox.Tone.DIM))
	elif sync.get(Properties.POLICY_LAG) == 1:
		lines.append(InfoBox.Line.of(LAGGED, InfoBox.Tone.DIM))
	if node.get(Properties.PREVIEW_DURING_UPDATE) == PreviewDuringUpdate.PAUSE:
		lines.append(InfoBox.Line.of(PAUSES, InfoBox.Tone.DIM))
	return lines


## The scene file of the edited scene the node is in; empty for a node outside one.
func _scene_of(node: Object) -> String:
	var tree := (node as Node).get_tree() if node is Node and (node as Node).is_inside_tree() else null
	return tree.edited_scene_root.scene_file_path if tree != null and tree.edited_scene_root != null else ""


func _layout_text(node: Object) -> String:
	var measured := LayoutCache.find(_scene_of(node))
	var workers := _amount(node, Properties.WORKERS, Properties.WORKER_COUNT)
	var copies := _amount(node, Properties.COPIES_PER_WORKER, Properties.COPY_COUNT)
	if measured != null:
		workers = str(measured.workers) if node.get(Properties.WORKERS) != LayoutChoice.FIXED else workers
		copies = str(measured.copies) if node.get(Properties.COPIES_PER_WORKER) != LayoutChoice.FIXED else copies
	return "%s workers × %s copies." % [workers, copies]


func _amount(node: Object, choice: StringName, count: StringName) -> String:
	return str(node.get(count)) if node.get(choice) == LayoutChoice.FIXED else "Auto"
