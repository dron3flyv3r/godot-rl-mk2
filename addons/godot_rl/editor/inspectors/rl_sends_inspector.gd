@tool
class_name RLSendsInspector
extends RLInspectorSection
## "What the agents send" under an RLBehavior or an agent: the observation keys with their sizes and ranges, the actions
## and the reward sources, read from the agent's script (and, for a behavior, from the agents of its scene that play it,
## BehaviorScene, the scene its network card traces) without running the game, so a game developer sees the shape of
## the problem before training starts.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const AgentSendsReader := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends_reader.gd")
const SendsSummary := preload("res://addons/godot_rl/editor/inspectors/agents/sends_summary.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLBehaviorScene := preload("res://addons/godot_rl/editor/inspectors/support/behavior_scene.gd")

const TITLE := "What the agents send"
const NO_AGENT := "No agent of the edited scene plays this behavior yet."
const NO_SCRIPT := "The agent has no script."


func title() -> String:
	return TITLE


func order() -> int:
	return 20


func handles(object: Object) -> bool:
	return object is RLBehavior or (object is Node and EditedScene.is_agent(object))


func parse_end(object: Object, sink: RLInspectorSink) -> void:
	var box := RLInfoBox.new(TITLE)
	box.set_lines(_lines_for(object))
	sink.add_control(box)


## The agent's lines; for a behavior the lines of the first agent that plays it in its scene (BehaviorScene: in a
## training scene of arena copies, the play scene's).
func _lines_for(object: Object) -> Array[RLInfoBox.RLLine]:
	if object is Node:
		return _lines_of(object)
	var scene: RLBehaviorScene = RLBehaviorScene.of(EditedScene.root(context), object as RLBehavior)
	var agents := scene.agents()
	var lines: Array[RLInfoBox.RLLine] = [RLInfoBox.RLLine.of(NO_AGENT, RLInfoBox.RLTone.DIM)]
	if not agents.is_empty():
		lines = _lines_of(agents.front())
	scene.release()
	return lines


func _lines_of(agent: Node) -> Array[RLInfoBox.RLLine]:
	var script: Script = agent.get_script()
	if script == null:
		return [RLInfoBox.RLLine.of(NO_SCRIPT, RLInfoBox.RLTone.DIM)]
	return SendsSummary.lines(AgentSendsReader.read(script, agent))
