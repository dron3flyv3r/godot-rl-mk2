@tool
extends RefCounted
## The Algorithm block's rows about the size of an update, from the run's RLRunUpdateSize: Steps per update, "Used per
## update" (only while the step floor made the update bigger), and "Steps per agent" with the floor and how it is set
## ("85 · floor 51 (auto)"). A run whose trainer has no update size gets none of them. Preloaded, no class_name.

const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

## The rows of the Algorithm block that these rows go with: the algorithm's own row, then the three about the update.
enum RLRow { ALGORITHM, STEPS_PER_UPDATE, USED_PER_UPDATE, STEPS_PER_AGENT }

## The caption of each row.
const CAPTIONS := {
	RLRow.ALGORITHM: "Algorithm",
	RLRow.STEPS_PER_UPDATE: "Steps per update",
	RLRow.USED_PER_UPDATE: "Used per update",
	RLRow.STEPS_PER_AGENT: "Steps per agent",
}
## The rows in the order the Algorithm block shows them, right under its algorithm row.
const ORDER: Array[RLRow] = [RLRow.ALGORITHM, RLRow.STEPS_PER_UPDATE, RLRow.USED_PER_UPDATE, RLRow.STEPS_PER_AGENT]
const FLOOR_NOTE := "%d agents × floor %d = %s steps per update, more than Steps per update (%s). Raise Steps per update to make this your own number, or use fewer copies."

const MODE_WORDS := {
	RLRunUpdateSize.FloorMode.AUTO: "auto",
	RLRunUpdateSize.FloorMode.OFF: "off",
	RLRunUpdateSize.FloorMode.FIXED: "fixed",
}


## Shows the rows of `size` in `grid`; takes them out when the run has no update size.
static func show_in(grid: RLValueGrid, size: RLRunUpdateSize) -> void:
	if size.steps_per_update == null:
		for row in [RLRow.STEPS_PER_UPDATE, RLRow.USED_PER_UPDATE, RLRow.STEPS_PER_AGENT]:
			grid.remove_row(CAPTIONS[row])
		return
	grid.set_value(CAPTIONS[RLRow.STEPS_PER_UPDATE], RunText.count(int(size.steps_per_update)))
	if size.floor_raises_update():
		grid.set_value(CAPTIONS[RLRow.USED_PER_UPDATE], RunText.count(int(size.used_per_update)), floor_note(size))
	else:
		grid.remove_row(CAPTIONS[RLRow.USED_PER_UPDATE])
	if size.agents > 0 and size.used_per_update != null:
		grid.set_value(CAPTIONS[RLRow.STEPS_PER_AGENT], steps_per_agent(size))
	else:
		grid.remove_row(CAPTIONS[RLRow.STEPS_PER_AGENT])


## "85 · floor 51 (auto)"; "64" without a floor.
static func steps_per_agent(size: RLRunUpdateSize) -> String:
	var text := str(size.steps_per_agent())
	if size.floor_steps <= 0 or size.floor_mode == RLRunUpdateSize.FloorMode.OFF:
		return text
	return "%s · floor %d (%s)" % [text, size.floor_steps, MODE_WORDS[size.floor_mode]]


## Why the update is bigger than Steps per update.
static func floor_note(size: RLRunUpdateSize) -> String:
	return FLOOR_NOTE % [size.agents, size.floor_steps, RunText.count(int(size.used_per_update)), RunText.count(int(size.steps_per_update))]
