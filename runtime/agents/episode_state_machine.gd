extends RefCounted
## One agent's episode lifecycle: phase, the pending end request and its result, counters.
## Twin of GodotRL.Agents.EpisodeStateMachine. Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

## Mirrors GodotRL.Agents.AgentPhase.
enum AgentPhase { UNBOUND, IDLE, AWAITING_BEGIN, ACTING, DEPARTING, RETIRED }

var phase: AgentPhase = AgentPhase.UNBOUND
var pending: Contract.EndRequest = Contract.EndRequest.NONE
var pending_result: RL.EpisodeResult = RL.EpisodeResult.NONE
var count := 0
var steps := 0


## END wins over INTERRUPT; a second request of the same kind keeps the first result.
func request(end: Contract.EndRequest, result: RL.EpisodeResult = RL.EpisodeResult.NONE) -> void:
	if end == Contract.EndRequest.NONE or pending == Contract.EndRequest.END:
		return
	if pending == Contract.EndRequest.INTERRUPT and end == Contract.EndRequest.INTERRUPT:
		return
	pending = end
	pending_result = result


func begin() -> void:
	count += 1
	steps = 0
	pending = Contract.EndRequest.NONE
	pending_result = RL.EpisodeResult.NONE
	phase = AgentPhase.ACTING
