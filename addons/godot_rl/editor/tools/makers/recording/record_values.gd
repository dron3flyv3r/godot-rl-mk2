@tool
extends RefCounted
## What this user last recorded with in this project: the Record dialog opens with it. Preloaded, no class_name.

const RLRecordingAmount := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_amount.gd")

static var unit_key := RLUiStateKey.new(&"recording/unit", RLRecordingAmount.RLUnit.STEPS)
static var steps_key := RLUiStateKey.new(&"recording/steps", RLRecordingAmount.DEFAULT_STEPS)
static var episodes_key := RLUiStateKey.new(&"recording/episodes", RLRecordingAmount.DEFAULT_EPISODES)
static var window_key := RLUiStateKey.new(&"recording/window", false)
static var slow_key := RLUiStateKey.new(&"recording/slow", false)
## Behavior name -> scene.
static var scenes_key := RLUiStateKey.new(&"recording/scenes", {})

var unit := RLRecordingAmount.RLUnit.STEPS
var steps := RLRecordingAmount.DEFAULT_STEPS
var episodes := RLRecordingAmount.DEFAULT_EPISODES
var shows_window := false
var is_slow := false

var _editor: RLEditorPort


func _init(editor: RLEditorPort) -> void:
	_editor = editor
	unit = editor.project_state(unit_key)
	steps = editor.project_state(steps_key)
	episodes = editor.project_state(episodes_key)
	shows_window = editor.project_state(window_key)
	is_slow = editor.project_state(slow_key)


## Empty for a behavior that was not recorded yet.
func scene_of(behavior: String) -> String:
	return (_editor.project_state(scenes_key) as Dictionary).get(behavior, "")


func save(behavior: String, scene: String) -> void:
	_editor.set_project_state(unit_key, unit)
	_editor.set_project_state(steps_key, steps)
	_editor.set_project_state(episodes_key, episodes)
	_editor.set_project_state(window_key, shows_window)
	_editor.set_project_state(slow_key, is_slow)
	var scenes := (_editor.project_state(scenes_key) as Dictionary).duplicate()
	scenes[behavior] = scene
	_editor.set_project_state(scenes_key, scenes)
