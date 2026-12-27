@tool
extends RefCounted
## Which item of a result is chosen, and the click on its way to the tool. What the user chose shows at once; the item the tool's
## option has now takes its place when a newer result comes. Fast changes (a held key, a dragged slider) are sent a few times a
## second. Preloaded, no class_name.

const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const RLResultSource := preload("res://addons/godot_rl/editor/tools/results/result_source.gd")
const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")

const CLICK := "click"

## -1 for none.
var chosen := -1

var _held := -1
## What the items of the result are called, in order.
var _items := []
var _queue := RLEditQueue.new()


func can_pick() -> bool:
	return _held >= 0


func is_waiting() -> bool:
	return _queue.has(CLICK)


## Takes in a newer result. `items` tells its items apart. A click that still waits goes on to the newer result when that has the same
## items, and is forgotten when it has others. `is_held`: the user is in the middle of choosing.
func take(tree: Dictionary, items: Array, is_held := false) -> void:
	var is_same_items := items == _items
	_held = tree.get(ResultTree.RLKeys.HELD, -1)
	_items = items
	if is_same_items and (is_waiting() or is_held) and can_pick():
		return
	_queue.clear()
	var told: Array = tree.get(ResultTree.RLKeys.CHOSEN, [])
	if not told.has(chosen):
		chosen = told[0] if not told.is_empty() else -1


## The user chose `item`. `more_may_follow`: at once, so it can wait a moment.
func pick(source: RLResultSource, item: int, more_may_follow: bool) -> void:
	chosen = item
	_queue.put(CLICK, _send.bind(source), RLEditQueue.RLPace.STEADY if more_may_follow else RLEditQueue.RLPace.NOW)


func tick(delta: float) -> void:
	_queue.tick(delta)


func _send(source: RLResultSource) -> void:
	if can_pick():
		source.pick(_held, chosen)
