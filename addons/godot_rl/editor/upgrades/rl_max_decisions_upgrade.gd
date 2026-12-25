@tool
class_name RLMaxDecisionsUpgrade
extends RLSceneUpgrade
## Moves an agent's max_steps, as version 0.2.0 saved it, to max_decisions. An agent script that is not @tool is a
## placeholder in the editor, which runs no setter: that is why the agent cannot do this itself.

const AgentSettings := preload("res://addons/godot_rl/runtime/agents/agent_settings.gd")
const OLD := &"max_steps"
const NEW := &"max_decisions"


func title() -> String:
	return "Max Steps is now Max Decisions"


func upgrade(node: Node, stored: Dictionary[StringName, Variant]) -> bool:
	if not stored.has(OLD) or stored[OLD] == AgentSettings.OLD_NAME_UNUSED or not _is_agent(node):
		return false
	if not stored.has(NEW):
		node.set(NEW, stored[OLD])
	node.set(OLD, AgentSettings.OLD_NAME_UNUSED)
	return true


func _is_agent(node: Node) -> bool:
	return node is RLAgent or node is RLAgent2D or node is RLAgent3D
