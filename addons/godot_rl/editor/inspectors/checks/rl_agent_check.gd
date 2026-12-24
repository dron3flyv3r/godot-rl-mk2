@tool
class_name RLAgentCheck
extends RLInspectionCheck
## An agent without a behavior: it takes no part in training or play.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

## Warning: The agent has no behavior, so it takes no part in training or play.
## Fix: Set the agent's Behavior (New RLBehavior, or a saved behavior file).
const NO_BEHAVIOR := &"inspector.agent_without_behavior"


func handles(object: Object) -> bool:
	return object is Node and EditedScene.is_agent(object) and &"behavior" in object


func problems(object: Object, _context: RLEditorContext) -> Array[RLDiagnostic]:
	var found: Array[RLDiagnostic] = []
	if object.get(&"behavior") == null:
		found.append(problem(RLDiagnostic.RLSeverity.WARNING, NO_BEHAVIOR, "behavior",
				"No behavior: this agent takes no part in training or play."))
	return found
