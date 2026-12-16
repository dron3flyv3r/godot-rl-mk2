@tool
class_name RLPreflightMode
extends RLLaunchMode
## Checks the scene: a few physics ticks of random actions, a scene check report at the end, nothing written.


func id() -> StringName:
	return &"preflight"


func label() -> String:
	return "Checking"


func is_check() -> bool:
	return true
