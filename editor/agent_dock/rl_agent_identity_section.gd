@tool
class_name RLAgentIdentitySection
extends RLInspectedAgentSection
## Chips under the picker: the agent's mode, its behavior and its curriculum lesson.

const Chip := preload("res://addons/godot_rl/editor/ui/chip.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

var mode_chip: Chip
var behavior_chip: Chip
var lesson_chip: Chip


func order() -> int:
	return 10


func heading() -> String:
	return ""


func build_body(_context: RLEditorContext) -> Control:
	mode_chip = Chip.new("", true)
	behavior_chip = Chip.new()
	lesson_chip = Chip.new()
	var flow := HFlowContainer.new()
	for chip in [mode_chip, behavior_chip, lesson_chip]:
		flow.add_child(chip)
	return flow


func update(state: AgentState) -> void:
	var entry := roster.entry_of(state.path)
	mode_chip.visible = entry != null
	mode_chip.set_text(AgentFormat.mode_name(entry))
	behavior_chip.visible = not state.behavior.is_empty()
	behavior_chip.set_text(state.behavior)
	lesson_chip.visible = state.lesson != null
	lesson_chip.set_text("lesson %d" % (state.lesson + 1) if state.lesson != null else "")
