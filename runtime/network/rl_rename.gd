@tool
class_name RLRename
extends RefCounted
## A module renamed or moved in a network script: its old path (it no longer exists in code) and the module now in
## its place. A rename moves the whole subtree.
##
##     func _renames() -> Array[RLRename]:
##         return [RLRename.of("body", torso)]

var old_path: String
var module: RLModule


static func of(path: String, now: RLModule) -> RLRename:
	var rename := RLRename.new()
	rename.old_path = path
	rename.module = now
	return rename
