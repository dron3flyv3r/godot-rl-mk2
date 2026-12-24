@tool
@abstract
class_name RLSceneCheckRule
extends RefCounted
## One thing **Check scene** looks at. Extend it in a script with a `class_name` and the next check runs it; report what
## you find with `check.add()`.
##
## A rule is found among the project's global classes when a check starts (scene_check_rules.gd): a new check is one
## file, inside the plugin or out. An INFO diagnostic is a passed line the launcher shows.

const RLSceneCheck := preload("res://addons/godot_rl/runtime/debug/scene_check.gd")


# docs: hook
## Where the rule runs among the others, and so where its lines go: lower first.
func order() -> int:
	return 0


# docs: hook
## Look at an agent here. Runs after every physics tick of the check, once for each agent.
##
## core is the agent's _rl_core(); the writer keeps each value as given (RLObservationWriter.inspect).
func observe_agent(_agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	pass


# docs: hook
## Report what you collected here. Runs once, when the check ends.
##
## `status` is the Academy's (academy_status.gd), or null.
func finish(_status: RefCounted, _check: RLSceneCheck) -> void:
	pass
