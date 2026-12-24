@tool
# docs: internal
class_name RLBehaviorSummaryRule
extends RLSceneCheckRule
## One passed line per behavior the Academy built a session for: what it trains with and the shape it trains
## ("reach_discrete: PPO, 6 observations, 1 action branch (5 choices)").

## Info: The scene check's summary of one behavior: its algorithm, observations and actions.
## Fix: Nothing to fix: it is a summary line.
const SUMMARY := &"scene_check.behavior"


func finish(status: RefCounted, check: RLSceneCheck) -> void:
	if status == null:
		return
	for session in status.sessions:
		var description: RLRunDescription = session.section(RLRunDescription)
		var shape: RLRunShape = session.section(RLRunShape)
		var sizes := ", ".join(Array(shape.action_sizes).map(func(size: int) -> String: return str(size)))
		var line := "%s: %s, %d observations, %d action branch%s (%s)" % [session.behavior,
				description.algorithm_label if not description.algorithm_label.is_empty() else "no algorithm",
				shape.observation_size, shape.action_branches, "" if shape.action_branches == 1 else "es", sizes]
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, SUMMARY, session.behavior, line))
