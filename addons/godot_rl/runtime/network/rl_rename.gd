@tool
class_name RLRename
extends RefCounted
## Says that a layer variable of a network script has a new name, so weights saved under the old one still load.
## A rename moves everything under the module with it.
##
##     func _renames() -> Array[RLRename]:
##         return [RLRename.of("body", torso)]

## The name it was saved under.
var old_path: String
## The layer or module that has it now.
var module: RLModule


## What was saved as `path` is now the module `now`.
static func of(path: String, now: RLModule) -> RLRename:
	var rename := RLRename.new()
	rename.old_path = path
	rename.module = now
	return rename
