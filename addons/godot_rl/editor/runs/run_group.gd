@tool
extends RefCounted
## A group of runs that one set of charts compares: the runs of one behavior of one scene. The run list shows each group
## under its own header; choosing a run of another group moves the charts to it. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

var scene := ""
var behavior := ""


static func of(run: RLRunFolder) -> RefCounted:
	var group: RefCounted = load("res://addons/godot_rl/editor/runs/run_group.gd").new()
	group.scene = run.scene
	group.behavior = run.behavior
	return group


## Whether `run` trained this group's behavior in its scene.
func has(run: RLRunFolder) -> bool:
	return run.scene == scene and run.behavior == behavior


func equals(other: RefCounted) -> bool:
	return other != null and other.scene == scene and other.behavior == behavior
