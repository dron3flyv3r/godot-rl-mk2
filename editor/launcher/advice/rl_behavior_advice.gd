@tool
class_name RLBehaviorAdvice
extends RLCheckAdvice
## The fixes for behaviors and agents that cannot train as set up.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const AgentRuntime := preload("res://addons/godot_rl/runtime/agents/agent_runtime.gd")


func codes() -> Array[StringName]:
	return [Contract.DiagnosticCodes.BEHAVIOR_NO_ALGORITHM, Contract.DiagnosticCodes.BEHAVIOR_DUPLICATE_NAME,
			Contract.DiagnosticCodes.AGENT_SHAPE_DIFFERS, AgentRuntime.NO_OBSERVATIONS]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		Contract.DiagnosticCodes.BEHAVIOR_NO_ALGORITHM:
			return "Give the behavior an algorithm, or set a default algorithm on the RLAcademy."
		Contract.DiagnosticCodes.BEHAVIOR_DUPLICATE_NAME:
			return "Give each behavior of the scene its own name, or let the agents that share a policy share one RLBehavior."
		Contract.DiagnosticCodes.AGENT_SHAPE_DIFFERS:
			return "Agents of one behavior must send the same observations and take the same actions: give the odd agent the same sensors and action set."
		AgentRuntime.NO_OBSERVATIONS:
			return "Write observations in the agent's _collect_observations() (values, or add a sensor to the agent)."
	return ""
