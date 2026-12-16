@tool
class_name RLBehaviorAdvice
extends RLCheckAdvice
## The fixes for behaviors and agents that cannot train as set up.


func codes() -> Array[StringName]:
	return [&"behavior.no_algorithm", &"behavior.duplicate_name", &"agent.shape_differs", &"agent.no_observations"]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		&"behavior.no_algorithm":
			return "Give the behavior an algorithm, or set a default algorithm on the RLAcademy."
		&"behavior.duplicate_name":
			return "Give each behavior of the scene its own name, or let the agents that share a policy share one RLBehavior."
		&"agent.shape_differs":
			return "Agents of one behavior must send the same observations and take the same actions: give the odd agent the same sensors and action set."
	return "Write observations in the agent's _collect_observations() (values, or add a sensor to the agent)."
