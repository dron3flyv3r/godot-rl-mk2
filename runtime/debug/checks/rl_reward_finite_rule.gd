@tool
class_name RLRewardFiniteRule
extends RLSceneCheckRule
## Every closed step's reward is a finite number.

const NOT_FINITE := &"reward.not_finite"


func order() -> int:
	return 10


func observe_agent(agent: Node, core: RefCounted, _writer: RLObservationWriter, check: SceneCheck) -> void:
	if core.closed_step and not is_finite(core.close_reward):
		check.add(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, NOT_FINITE, str(agent.get_path()), "A step's reward is %s." % core.close_reward))
