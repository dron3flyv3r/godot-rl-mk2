@tool
class_name RLModelActionsCard
extends RLModelCard
## The actions the model chooses: each branch with its head and its choices (discrete) or its value range (continuous).

const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")


func title() -> String:
	return "Actions it chooses"


func order() -> int:
	return 10


func row() -> int:
	return 1


func show(details: RLModelDetails) -> void:
	grid.clear_rows()
	for branch in details.info.actions:
		grid.set_value(String(branch.name), _describe(branch))


static func _describe(branch: RLActionBranch) -> String:
	var head: String = String(branch.head) if not branch.head.is_empty() else RLActionBranch.RLActionBranchKind.keys()[branch.kind].to_lower()
	if branch.kind == RLActionBranch.RLActionBranchKind.CONTINUOUS:
		return "%s · %d values, %s … %s" % [head, branch.size, NumberText.compact(branch.low), NumberText.compact(branch.high)]
	var choices := " ".join(branch.labels) if not branch.labels.is_empty() else "%d choices" % branch.size
	return "%s · %s" % [head, choices]
