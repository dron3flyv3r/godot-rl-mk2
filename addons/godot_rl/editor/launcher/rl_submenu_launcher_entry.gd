@tool
@abstract
class_name RLSubmenuLauncherEntry
extends RLLauncherEntry
## A Train menu entry that opens a submenu instead of running: its choices(), each a radio item or a check item, and
## choose() for the one picked. The run bar shows it as a native PopupMenu submenu, only while is_listed() says so
## (checked every time the menu opens). Activating the entry itself does nothing.


## One item of the submenu.
class RLMenuChoice:
	extends RefCounted
	var label := ""
	var detail := ""
	## Drawn as a check item (a flag) instead of a radio item (one of several).
	var is_flag := false
	var selected := false
	var separator_before := false

	static func radio(label_: String, selected_: bool, detail_ := "") -> RLMenuChoice:
		var choice := RLMenuChoice.new()
		choice.label = label_
		choice.selected = selected_
		choice.detail = detail_
		return choice

	static func flag(label_: String, selected_: bool) -> RLMenuChoice:
		var choice := radio(label_, selected_)
		choice.is_flag = true
		choice.separator_before = true
		return choice


## False while the entry is left out of the menu (a scene without the node it is about).
func is_listed(_context: RLEditorContext) -> bool:
	return true


@abstract func choices(context: RLEditorContext) -> Array[RLMenuChoice]


## The item at `index` of choices() was picked.
@abstract func choose(context: RLEditorContext, index: int) -> void


func activate(_context: RLEditorContext) -> void:
	pass
