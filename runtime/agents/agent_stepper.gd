extends Node
## Ticks GDScript agents when no C# stepper runs them (web and non-.NET builds playing a model): close
## all, then begin/decide/end, after all game code. Preloaded, no class_name.

const PRIORITY := 1_000_000_000

var _agents: Array[Node] = []


func _init() -> void:
	process_physics_priority = PRIORITY


func claim(agent: Node) -> void:
	if not _agents.has(agent):
		_agents.append(agent)


func release(agent: Node) -> void:
	_agents.erase(agent)


func tick() -> void:
	push_error("agent_stepper.tick: not implemented")
