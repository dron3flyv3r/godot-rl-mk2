@tool
class_name RLAcademyInspector
extends RLInspectorSection
## Under an RLAcademy's own settings: its modules (the children that add to training, each explained by an
## RLModuleSummary) and what the scene gives it to train: the agents, their behaviors with mode and algorithm, what would
## stop a run before it starts, and how the last scene check went.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const SceneCensus := preload("res://addons/godot_rl/editor/inspectors/support/scene_census.gd")
const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")
const AgeText := preload("res://addons/godot_rl/editor/inspectors/support/age_text.gd")

const MODULES_TITLE := "Modules"
const SCENE_TITLE := "In this scene"
const ADD_MODULE := "Add a module as a child node: Add Child Node › RLAcademyModule"
const NO_MODULES := "No modules."
const BEHAVIORS := &"Behaviors"
const ALL_BEHAVIORS := "all behaviors"
const NO_AGENTS := "No agents in this scene."
const NOT_CHECKED := "Scene not checked yet: Train menu › Check scene."

var _summaries: Array[RLModuleSummary] = []
var _check_seen_at := {}
var _listening := false


func _init() -> void:
	for script in GlobalClasses.extending(&"RLModuleSummary"):
		_summaries.append(script.new())


func title() -> String:
	return "Academy"


func order() -> int:
	return 10


func handles(object: Object) -> bool:
	return object is RLAcademy


func parse_end(object: Object, sink: InspectorSink) -> void:
	_listen()
	var academy := object as RLAcademy
	var modules := InfoBox.new(MODULES_TITLE)
	modules.set_lines(_module_lines(academy))
	sink.add_control(modules)
	var scene := InfoBox.new(SCENE_TITLE)
	scene.set_lines(_scene_lines(academy))
	sink.add_control(scene)


func _module_lines(academy: RLAcademy) -> Array[InfoBox.Line]:
	var lines: Array[InfoBox.Line] = []
	for child in academy.get_children():
		if not ScriptFamily.includes(child, &"RLAcademyModule"):
			continue
		lines.append(InfoBox.Line.of("%s · covers %s" % [_kind_of(child), _covered(child)]))
		for summary in _summaries:
			if summary.handles(child):
				lines.append_array(summary.lines(child))
	if lines.is_empty():
		lines.append(InfoBox.Line.of(NO_MODULES, InfoBox.Tone.DIM))
	lines.append(InfoBox.Line.of(ADD_MODULE, InfoBox.Tone.DIM))
	return lines


func _kind_of(module: Node) -> String:
	var script: Script = module.get_script()
	if script == null:
		return module.get_class()
	return String(script.get_global_name()) if not script.get_global_name().is_empty() else script.resource_path.get_file().get_basename()


func _covered(module: Node) -> String:
	var covered := PackedStringArray()
	for behavior: RLBehavior in module.get(BEHAVIORS):
		if behavior != null:
			covered.append(behavior.get_display_name())
	return ", ".join(covered) if not covered.is_empty() else ALL_BEHAVIORS


func _scene_lines(academy: RLAcademy) -> Array[InfoBox.Line]:
	var root := EditedScene.root(context)
	var census := SceneCensus.of(root if root != null else EditedScene.top_of(academy))
	var lines: Array[InfoBox.Line] = []
	if census.agents == 0:
		lines.append(InfoBox.Line.of(NO_AGENTS, InfoBox.Tone.DIM))
	else:
		lines.append(InfoBox.Line.of(_summary_of(census, academy), InfoBox.Tone.DIM))
		if census.uses.size() > 1:
			for use in census.uses:
				lines.append(InfoBox.Line.of(_behavior_text(use, academy), InfoBox.Tone.DIM))
	lines.append(_check_line())
	return lines


func _summary_of(census: SceneCensus, academy: RLAcademy) -> String:
	var text := "%d %s · %d %s" % [census.agents, "agent" if census.agents == 1 else "agents",
			census.uses.size(), "behavior" if census.uses.size() == 1 else "behaviors"]
	if census.uses.size() == 1:
		text += ": " + _behavior_text(census.uses[0], academy)
	return text


func _behavior_text(use: SceneCensus.Use, academy: RLAcademy) -> String:
	var mode := RLBehavior.BehaviorMode.TRAIN if use.in_copies else use.behavior.mode
	var parts := PackedStringArray([RLBehavior.BehaviorMode.keys()[mode]])
	if mode == RLBehavior.BehaviorMode.TRAIN:
		var label := ConfigChecks.label_of(use.behavior.algorithm_or(academy.default_algorithm))
		if not label.is_empty():
			parts.append(label)
	return "%s (%s)" % [use.behavior.get_display_name(), ", ".join(parts)]


func _check_line() -> InfoBox.Line:
	var check := context.hub.launcher.check if context != null else null
	if check == null or check.scene != context.edited_scene_path():
		return InfoBox.Line.of(NOT_CHECKED, InfoBox.Tone.DIM)
	var age := _age_of(check)
	if check.passed:
		return InfoBox.Line.of("✓ Scene check passed%s" % age, InfoBox.Tone.SUCCESS)
	return InfoBox.Line.of("✗ Scene check found %d errors, %d warnings%s" % [check.error_count(), check.warning_count(), age], InfoBox.Tone.ERROR)


func _age_of(check: RLSceneCheckReport) -> String:
	if not _check_seen_at.has(check):
		return ""
	return " · " + AgeText.of(int(Time.get_unix_time_from_system() - _check_seen_at[check]))


func _listen() -> void:
	if _listening or context == null:
		return
	_listening = true
	context.hub.message_received.connect(func(message: RLDebugMessage) -> void:
		if message is RLSceneCheckReport:
			_check_seen_at[message] = Time.get_unix_time_from_system())
