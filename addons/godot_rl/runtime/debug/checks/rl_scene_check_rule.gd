@tool
@abstract
class_name RLSceneCheckRule
extends RefCounted
## One thing the scene check (a preflight) looks at. A rule is a class_name script extending this, found among the
## project's global classes when a check starts (scene_check_rules.gd): a new check is one file, inside the plugin or
## out. A rule reports what it finds with check.add(); an INFO diagnostic is a passed line the launcher shows.

const SceneCheck := preload("res://addons/godot_rl/runtime/debug/scene_check.gd")


## Where the rule's lines go among the others (lower first).
func order() -> int:
	return 0


## After every physics tick of the check, once per agent: its core (_rl_core()) and its observation writer, which
## keeps each value as given (RLObservationWriter.inspect).
func observe_agent(_agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: SceneCheck) -> void:
	pass


## When the check ends, before the report is made; `status` is the Academy's (academy_status.gd), or null.
func finish(_status: RefCounted, _check: SceneCheck) -> void:
	pass
