extends RefCounted
## One agent's episode lifecycle: phase, the pending end request and its result, counters.
## Twin of GodotRL.Agents.EpisodeStateMachine. Preloaded, no class_name.

## Mirrors GodotRL.Agents.AgentPhase.
enum AgentPhase { UNBOUND, IDLE, AWAITING_BEGIN, ACTING, DEPARTING, RETIRED }

var phase: AgentPhase = AgentPhase.UNBOUND
var pending: RLAgent.EndRequest = RLAgent.EndRequest.NONE
var pending_result: RLAgent.EpisodeResult = RLAgent.EpisodeResult.NONE
var count := 0
var steps := 0


## END wins over INTERRUPT; a second request of the same kind keeps the first result.
func request(end: RLAgent.EndRequest, result: RLAgent.EpisodeResult = RLAgent.EpisodeResult.NONE) -> void:
	if end == RLAgent.EndRequest.NONE or pending == RLAgent.EndRequest.END:
		return
	if pending == RLAgent.EndRequest.INTERRUPT and end == RLAgent.EndRequest.INTERRUPT:
		return
	pending = end
	pending_result = result


func begin() -> void:
	count += 1
	steps = 0
	pending = RLAgent.EndRequest.NONE
	pending_result = RLAgent.EpisodeResult.NONE
	phase = AgentPhase.ACTING
