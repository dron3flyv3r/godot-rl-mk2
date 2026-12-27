@tool
extends RefCounted
## Where the views of one result tree come from: the open tool that answers a click and gives the picture of an own result, and
## the settings its line charts share. The tool is held weakly, so a view never keeps C# alive when Godot unloads it.
## Preloaded, no class_name.

const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

## Whether the tree is the result of an action (else of the tool's run).
var of_action := false
## The settings the line charts follow, or null.
var sync: RLChartSync

var _handle: WeakRef


## `handle_`: an OpenToolHandle, or null for results nothing answers for.
func _init(handle_: RefCounted, of_action_: bool) -> void:
	_handle = weakref(handle_)
	of_action = of_action_


## The open tool, or null when it is closed.
func handle() -> RefCounted:
	return _handle.get_ref()


## A click on an item (a row, a picture) of the result with the number `held`.
func pick(held: int, item: int) -> void:
	var tool: Object = handle()
	if tool != null:
		tool.Pick(held, item, of_action)


## The control of an own result, or null when its tool is closed.
func own_result(held: int) -> Control:
	var tool: Object = handle()
	return tool.OwnResult(held, of_action) if tool != null else null
