@tool
# docs: internal
class_name RLRewardFiniteRule
extends RLSceneCheckRule
## Every closed step's reward is a finite number.

## Error: A reward is infinite or NaN (not a number).
## Fix: Find the reward that gives infinity or NaN (a division by zero, or a value read from a freed node) and guard it.
const NOT_FINITE := &"reward.not_finite"


func order() -> int:
	return 10


func observe_agent(agent: Node, core: RefCounted, _writer: RLObservationWriter, check: RLSceneCheck) -> void:
	if core.closed_step and not is_finite(core.close_reward):
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NOT_FINITE, str(agent.get_path()), "A step's reward is %s." % core.close_reward))
