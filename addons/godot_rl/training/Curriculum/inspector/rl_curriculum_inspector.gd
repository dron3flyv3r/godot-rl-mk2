@tool
# docs: internal
class_name RLCurriculumInspector
extends RLInspectorSection
## An RLCurriculum in the Inspector (as its own file, or opened from an RLCurriculumLearning's Curriculum slot): the lesson
## editor stands in for the base and lessons rows, so a game developer picks the parameter script and edits lessons, goals
## and per-parameter values with typed widgets. The parameter script, revisit share and save-at-completion keep Godot's rows.

const LessonsEditor := preload("res://addons/godot_rl/training/Curriculum/inspector/lessons_editor.gd")
const AgentSendsReader := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends_reader.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

const BASE := &"base"
const LESSONS := &"lessons"


func title() -> String:
	return "Curriculum"


func order() -> int:
	return 40


func handles(object: Object) -> bool:
	return object is RLCurriculum


func parse_property(object: Object, property: StringName, sink: RLInspectorSink) -> bool:
	if property == LESSONS:
		return true
	if property != BASE:
		return false
	var editor := LessonsEditor.new()
	editor.metrics_provider = _scene_metrics
	editor.bind(object as RLCurriculum, context)
	sink.add_control(editor)
	return true


## The game metrics the agents of the edited scene declare, for a goal that watches one.
func _scene_metrics() -> PackedStringArray:
	var metrics := PackedStringArray()
	var scripts := {}
	for agent in EditedScene.agents(EditedScene.root(context)):
		var script: Script = agent.get_script()
		if script != null and not scripts.has(script):
			scripts[script] = true
			for metric_name in AgentSendsReader.read(script).metrics:
				if not metrics.has(metric_name):
					metrics.append(metric_name)
	return metrics
