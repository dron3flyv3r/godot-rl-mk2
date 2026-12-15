@tool
@abstract
class_name RLAgentComponent
extends Resource
## A reusable piece of agent behaviour (step penalty, max steps, decision period), installed from the
## agent's exports or its Components list. Outside components subclass this.


func on_episode_begin(_agent: Node) -> void:
	pass


func on_step(_agent: Node) -> void:
	pass
