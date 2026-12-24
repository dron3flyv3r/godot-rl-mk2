@tool
class_name RLHead
extends RefCounted
## A head: one output an algorithm asks a network for, set in _heads(). The built-in algorithms' heads are in
## RLStd.RLHeads.
##
## Twin of GodotRL.Keys.Head.

## The head's name.
var name: StringName


## The head of an algorithm from outside the plugin, by its name.
static func named(name_: StringName) -> RLHead:
	var head := RLHead.new()
	head.name = name_
	return head
