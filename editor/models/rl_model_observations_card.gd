@tool
class_name RLModelObservationsCard
extends RLModelCard
## What the model expects the agent to observe: each observation source and how many values it has. The agent's
## observations must match.

const ObservationGroup := preload("res://addons/godot_rl/editor/models/observation_group.gd")


func title() -> String:
	return "Observations it expects"


func hint() -> String:
	return "must match the agent"


func row() -> int:
	return 1


func show_model(details: ModelDetails) -> void:
	grid.clear_rows()
	for group in ObservationGroup.of(details.info.observation_names, details.info.observation_size):
		grid.set_value(group.group_name, str(group.size))
