@tool
class_name RLInspectAgentCommand
extends RLDebugCommand
## Inspects one agent (RLAgentStateReport); an empty path inspects none.

var path := NodePath()


func id() -> StringName:
	return &"inspect_agent"


func apply(link: RLGameLink) -> void:
	link.inspect(path)
