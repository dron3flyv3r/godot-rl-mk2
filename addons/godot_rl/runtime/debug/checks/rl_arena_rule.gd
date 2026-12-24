@tool
# docs: internal
class_name RLArenaRule
extends RLSceneCheckRule
## One passed line for a scene that fills arenas with copies (RLArenaCopies): how many agents train in how many arenas.

## Info: The scene check counted the agents and the arenas they sit in.
## Fix: Nothing to fix: it is a summary line.
const SUMMARY := &"scene_check.arenas"

var _seen := {}
var _arenas := {}
var _agents_in_arenas := 0


func order() -> int:
	return 30


func observe_agent(agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	if _seen.has(agent.get_instance_id()):
		return
	_seen[agent.get_instance_id()] = true
	var node := agent
	while node.get_parent() != null:
		if node.get_parent() is RLArenaCopies or node.get_parent() is RLArenaCopies3D:
			_arenas[node.get_instance_id()] = true
			_agents_in_arenas += 1
			return
		node = node.get_parent()


func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	if not _arenas.is_empty():
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, SUMMARY, "", "%d agents in %d arenas" % [_agents_in_arenas, _arenas.size()]))
