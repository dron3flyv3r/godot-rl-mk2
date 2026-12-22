@tool
# docs: internal
class_name RLPreflightMode
extends RLLaunchMode
## Checks the scene: a few physics ticks of random actions, a scene check report at the end, nothing written.

const AgentRuntime := preload("res://addons/godot_rl/runtime/agents/agent_runtime.gd")


func id() -> StringName:
	return &"preflight"


func label() -> String:
	return "Checking"


func is_check() -> bool:
	return true


func expected_codes() -> Array[StringName]:
	return [AgentRuntime.RANDOM_WITHOUT_TRAINING]
