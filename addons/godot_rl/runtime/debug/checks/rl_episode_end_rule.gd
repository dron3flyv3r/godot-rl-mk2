@tool
# docs: internal
class_name RLEpisodeEndRule
extends RLSceneCheckRule
## A note about behaviors that ended no episode during the check, when nothing limits their episodes. A check is short, so
## the game may still end them later.

## Info: No episode of a behavior ended during the scene check, and its agents have no Max Decisions.
## Fix: Nothing to fix if your game calls end_episode() later on. If it never does, call it when an attempt succeeds or
## fails, or set Max Decisions on the agent.
const NONE_ENDED := &"scene_check.no_episode_ended"

## Behavior -> the path of an agent without a limit.
var _unlimited := {}
## Behavior -> true.
var _ended := {}


func order() -> int:
	return 18


func observe_agent(agent: Node, core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	if not core.is_external():
		return
	var behavior: String = agent.behavior.get_display_name()
	if core.ended_summary != null:
		_ended[behavior] = true
	elif core.settings.max_decisions == 0 and not _unlimited.has(behavior):
		_unlimited[behavior] = str(agent.get_path())


func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	for behavior: String in _unlimited:
		if not _ended.has(behavior):
			check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, NONE_ENDED, _unlimited[behavior],
					"No episode of %s ended during the check, and the agent has no limit. That is fine if your game calls end_episode() later on." % behavior))
