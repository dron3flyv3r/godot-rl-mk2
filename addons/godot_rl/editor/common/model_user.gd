@tool
extends RefCounted
## One file that uses a model: a behavior resource that plays it (with its mode and decision period, and the agent
## nodes in scenes that hold the behavior), a scene that holds a behavior of its own, or another resource.
## Preloaded, no class_name.

enum RLKind { BEHAVIOR_FILE, BEHAVIOR_IN_SCENE, OTHER }

var kind: RLKind = RLKind.OTHER
var path := ""
## The behavior's mode when the file holds one, else null.
var mode: Variant = null
var decision_period: Variant = null
var decides_on_request := false
## "Player/Agent in arena.tscn": every node that holds the behavior.
var agents := PackedStringArray()


func is_behavior() -> bool:
	return kind != RLKind.OTHER


## "RLBehavior · Inference"; "embedded in the scene · Inference"; "resource" for another resource.
func summary() -> String:
	if not is_behavior():
		return "resource"
	var mode_name: String = RLBehavior.BehaviorMode.keys()[mode].capitalize()
	var holder := "RLBehavior" if kind == RLKind.BEHAVIOR_FILE else "behavior in the scene"
	return "%s · %s" % [holder, mode_name]
