@tool
class_name RLHead
extends RefCounted
## Twin of GodotRL.Keys.Head: a head an algorithm asks a network for, a key of RLHeadMap in _heads(). The ones the
## plugin's algorithms ask for are RLStd.Heads'; named() names an outside algorithm's head.

var name: StringName


static func named(name_: StringName) -> RLHead:
	var head := RLHead.new()
	head.name = name_
	return head
