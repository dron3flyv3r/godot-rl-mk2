@tool
# docs: internal
class_name RLDecisionRequestRule
extends RLSceneCheckRule
## Somebody must ask agents that decide only on request, or the game never moves. One agent of an environment that was asked
## is enough: the others may be waiting for their turn.

const AgentRuntime := preload("res://addons/godot_rl/runtime/agents/agent_runtime.gd")

## Instance id of an environment, or of an agent without one -> the path of an agent that played there and was not asked.
var _unasked := {}
## Instance id -> true.
var _asked := {}


func order() -> int:
	return 16


func observe_agent(agent: Node, core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	if not core.is_external() or not core.decides_on_request():
		return
	var environment := RL.environment_of(agent)
	var group := (environment if environment != null else agent).get_instance_id()
	if core.has_ever_decided() or core.is_asked() or core.is_paused():
		_asked[group] = true
	elif core.is_playing() and not _unasked.has(group):
		_unasked[group] = str(agent.get_path())


func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	var matches := _unasked.keys().filter(func(group: int) -> bool: return not _asked.has(group))
	if not matches.is_empty():
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, AgentRuntime.NEVER_ASKED, _unasked[matches[0]],
				"Nobody asked an agent to decide during the check, in %d of the matches." % matches.size()))
