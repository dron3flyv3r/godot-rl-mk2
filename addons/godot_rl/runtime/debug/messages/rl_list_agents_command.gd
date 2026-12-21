@tool
class_name RLListAgentsCommand
extends RLDebugCommand
## Asks for the agent list now (RLAgentListReport).


func id() -> StringName:
	return &"list_agents"


func apply(link: RLGameLink) -> void:
	link.send_agent_list()
