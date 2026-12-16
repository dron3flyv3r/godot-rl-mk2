@tool
extends RefCounted
## The RLBehavior resource files of a project (text .tres files whose header names the RLBehavior script class), found
## by reading each file's first line. Preloaded, no class_name.

const ProjectFiles := preload("res://addons/godot_rl/editor/common/project_files.gd")

const BEHAVIOR_HEADER := 'script_class="RLBehavior"'


## Paths, sorted, of the behavior files under `root`.
static func find(root := "res://") -> PackedStringArray:
	return PackedStringArray(Array(ProjectFiles.ending_with(root, [".tres"])).filter(func(path: String) -> bool: return _is_behavior(path)))


static func _is_behavior(path: String) -> bool:
	var file := FileAccess.open(path, FileAccess.READ)
	return file != null and file.get_line().contains(BEHAVIOR_HEADER)
