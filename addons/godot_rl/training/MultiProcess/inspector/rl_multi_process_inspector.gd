@tool
# docs: internal
class_name RLMultiProcessInspector
extends RLInspectorSection
## Under an RLMultiProcess node's own settings: the Layout block, which says what the layout will be and what an empty Sync
## means. Auto is measured by the first run and remembered per machine; a Fixed number is shown as set. Under it,
## Recalibrate, and Fix this layout once a layout was measured: it writes that layout into the node as Fixed numbers.

const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const RLLayoutCache := preload("res://addons/godot_rl/editor/launcher/layout_cache.gd")
const SceneLayout := preload("res://addons/godot_rl/editor/launcher/scene_layout.gd")
const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const RLWorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")
const MultiProcessNode := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd")
const RLProperties := MultiProcessNode.RLProperties
const LayoutChoice := MultiProcessNode.LayoutChoice

const TITLE := "Layout"
const AUTO_LAYOUT := "Auto is measured by the first run (about 30 s) and remembered for this scene and machine."
const EMPTY_SYNC := "Empty Sync: synchronous rollouts for on-policy algorithms (PPO, A2C), streamed steps for off-policy ones (SAC)."
const LAGGED := "Policy lag 1: workers collect the next rollout while the learner updates."
const RECALIBRATE := "Recalibrate"
const RECALIBRATE_HINT := "Measure the layout again at the next training run, even when this machine has measured it before."
const PAUSES := "Preview During Update is Pause: the window freezes while an update runs."


## The values of RLPreviewDuringUpdate, repeated by that C# enum.
enum PreviewDuringUpdate { KEEP_RUNNING, PAUSE }


func title() -> String:
	return "Multi-process"


func order() -> int:
	return 20


func handles(object: Object) -> bool:
	return ScriptFamily.includes(object, RLProperties.CLASS)


func parse_end(object: Object, sink: RLInspectorSink) -> void:
	var measured := SceneLayout.measured(_scene_of(object), object)
	var box := RLInfoBox.new(TITLE)
	box.set_lines(lines_of(object, measured))
	var column := VBoxContainer.new()
	column.add_child(box)
	if context != null and _is_measured(object):
		var buttons := HBoxContainer.new()
		buttons.add_child(_recalibrate_button())
		if measured != null:
			buttons.add_child(_fix_button(object, measured))
		column.add_child(buttons)
	sink.add_control(column)


## A toggle on the editor's pick for the next launch (the one the Workers tab's Recalibrate sets).
func _recalibrate_button() -> Button:
	var choice := RLWorkersChoice.of(context)
	var button := Button.new()
	button.text = RECALIBRATE
	button.toggle_mode = true
	button.tooltip_text = RECALIBRATE_HINT
	button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	button.set_pressed_no_signal(choice.recalibrate)
	button.toggled.connect(func(pressed: bool) -> void: choice.recalibrate = pressed)
	var follow := func() -> void: button.set_pressed_no_signal(choice.recalibrate)
	choice.changed.connect(follow)
	button.tree_exited.connect(func() -> void: choice.changed.disconnect(follow))
	return button


## Fix this layout: writes the measured layout into `node` (undoable).
func _fix_button(node: Object, measured: RLLayoutCache.RLEntry) -> Button:
	var button := Button.new()
	button.text = MultiProcessNode.FIX_LAYOUT
	button.tooltip_text = MultiProcessNode.FIX_LAYOUT_HINT
	button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	button.pressed.connect(func() -> void: MultiProcessNode.fix_layout(context, node, measured.workers, measured.copies))
	return button


## Whether a number of the layout is left to Auto, so a measurement decides it.
func _is_measured(node: Object) -> bool:
	return node.get(RLProperties.WORKERS) != LayoutChoice.FIXED or node.get(RLProperties.COPIES_PER_WORKER) != LayoutChoice.FIXED


## The block's lines for `node`, from its settings and the layout this machine measured for them (`measured`, or null).
func lines_of(node: Object, measured: RLLayoutCache.RLEntry = null) -> Array[RLInfoBox.RLLine]:
	var lines: Array[RLInfoBox.RLLine] = [RLInfoBox.RLLine.of(_layout_text(node, measured), RLInfoBox.RLTone.DIM)]
	if _is_measured(node):
		lines.append(RLInfoBox.RLLine.of(AUTO_LAYOUT if measured == null else measured.measured_text(), RLInfoBox.RLTone.DIM))
	var sync: Object = node.get(RLProperties.SYNC)
	if sync == null:
		lines.append(RLInfoBox.RLLine.of(EMPTY_SYNC, RLInfoBox.RLTone.DIM))
	elif sync.get(RLProperties.POLICY_LAG) == 1:
		lines.append(RLInfoBox.RLLine.of(LAGGED, RLInfoBox.RLTone.DIM))
	if node.get(RLProperties.PREVIEW_DURING_UPDATE) == PreviewDuringUpdate.PAUSE:
		lines.append(RLInfoBox.RLLine.of(PAUSES, RLInfoBox.RLTone.DIM))
	return lines


## The scene file of the edited scene the node is in; empty for a node outside one.
func _scene_of(node: Object) -> String:
	var tree := (node as Node).get_tree() if node is Node and (node as Node).is_inside_tree() else null
	return tree.edited_scene_root.scene_file_path if tree != null and tree.edited_scene_root != null else ""


func _layout_text(node: Object, measured: RLLayoutCache.RLEntry) -> String:
	var workers := _amount(node, RLProperties.WORKERS, RLProperties.WORKER_COUNT)
	var copies := _amount(node, RLProperties.COPIES_PER_WORKER, RLProperties.COPY_COUNT)
	if measured != null:
		workers = str(measured.workers) if node.get(RLProperties.WORKERS) != LayoutChoice.FIXED else workers
		copies = str(measured.copies) if node.get(RLProperties.COPIES_PER_WORKER) != LayoutChoice.FIXED else copies
	return "%s workers × %s copies." % [workers, copies]


func _amount(node: Object, choice: StringName, count: StringName) -> String:
	return str(node.get(count)) if node.get(choice) == LayoutChoice.FIXED else "Auto"
