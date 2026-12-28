@tool
extends RefCounted
## The runs this user turned off in the charts, kept for the project where the editor keeps the other per-user state, so
## they are off again after a reload. A run nobody turned off is on, so a new run is. Preloaded, no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

## The folders of the runs that are off.
static var hidden_runs := RLUiStateKey.new(&"runs/hidden", PackedStringArray())

var _editor: RLEditorPort
## RLRunEntry.key() -> true.
var _hidden: Dictionary[String, bool] = {}


func _init(editor: RLEditorPort) -> void:
	_editor = editor
	for key: String in editor.project_state(hidden_runs):
		_hidden[key] = true


func has(entry: RLRunEntry) -> bool:
	return _hidden.has(entry.key())


## Keeps that `entries` are hidden or not, and forgets the hidden runs that were deleted. A run that is only not listed
## (its runs folder is not followed yet) is remembered.
func keep(entries: Array[RLRunEntry], hidden: bool) -> void:
	for entry in entries:
		if hidden:
			_hidden[entry.key()] = true
		else:
			_hidden.erase(entry.key())
	for key: String in _hidden.keys():
		if not DirAccess.dir_exists_absolute(key):
			_hidden.erase(key)
	var next := PackedStringArray(_hidden.keys())
	if next != PackedStringArray(_editor.project_state(hidden_runs)):
		_editor.set_project_state(hidden_runs, next)
