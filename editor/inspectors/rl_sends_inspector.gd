@tool
class_name RLSendsInspector
extends RLInspectorSection
## "What the agents send" under an RLBehavior or an agent: the observation keys with their sizes and ranges, the actions
## and the reward sources, read from the agent's script (and, for a behavior, from the agents of the edited scene that
## play it) without running the game, so a game developer sees the shape of the problem before training starts.

const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const AgentSendsReader := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends_reader.gd")
const SendsSummary := preload("res://addons/godot_rl/editor/inspectors/agents/sends_summary.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

const TITLE := "What the agents send"
const NO_AGENT := "No agent of the edited scene plays this behavior yet."
const NO_SCRIPT := "The agent has no script."


func title() -> String:
	return TITLE


func order() -> int:
	return 20


func handles(object: Object) -> bool:
	return object is RLBehavior or (object is Node and EditedScene.is_agent(object))


func parse_end(object: Object, sink: InspectorSink) -> void:
	var box := InfoBox.new(TITLE)
	box.set_lines(_lines_for(object))
	sink.add_control(box)


func _lines_for(object: Object) -> Array[InfoBox.Line]:
	var agent := _agent_of(object)
	if agent == null:
		return [InfoBox.Line.of(NO_AGENT, InfoBox.Tone.DIM)]
	var script: Script = agent.get_script()
	if script == null:
		return [InfoBox.Line.of(NO_SCRIPT, InfoBox.Tone.DIM)]
	return SendsSummary.lines(AgentSendsReader.read(script, agent))


## The agent itself, or the first agent of the edited scene that plays the behavior.
func _agent_of(object: Object) -> Node:
	if object is Node:
		return object
	var scene_root := EditedScene.root(context)
	for agent in EditedScene.agents(scene_root):
		if agent.get(&"behavior") == object:
			return agent
	return null
