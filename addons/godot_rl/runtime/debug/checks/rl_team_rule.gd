@tool
# docs: internal
class_name RLTeamRule
extends RLSceneCheckRule
## A team belongs to one environment: its matches are what the team wins or loses.

## Error: A team is not under an RLEnvironment, so it has no match to win or lose.
## Fix: Put the RLTeam under the environment whose matches it plays.
const NO_ENVIRONMENT := &"team.no_environment"


func order() -> int:
	return 15


func observe_agent(_agent: Node, core: RefCounted, _writer: RLObservationWriter, check: RLSceneCheck) -> void:
	var team: Node = core.team()
	if team != null and RL.environment_of(team) == null:
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_ENVIRONMENT, str(team.get_path()), "The team is not under an RLEnvironment."))
