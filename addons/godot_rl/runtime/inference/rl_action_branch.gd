# docs: internal
class_name RLActionBranch
extends RefCounted
## One action branch of a model or an agent. Mirrors GodotRL.Actions.ActionBranch.

## Mirrors GodotRL.Actions.ActionBranchKind.
enum RLActionBranchKind { DISCRETE, CONTINUOUS }

var name: StringName
var kind: RLActionBranchKind = RLActionBranchKind.DISCRETE
## Choices (discrete) or values (continuous).
var size := 1
var low := -1.0
var high := 1.0
var labels := PackedStringArray()
## Head id ("categorical", "gaussian").
var head: StringName


static func from_dict(data: Dictionary) -> RLActionBranch:
	var b := RLActionBranch.new()
	b.name = StringName(data.get("name", ""))
	b.kind = RLActionBranchKind.CONTINUOUS if data.get("kind", "") == "continuous" else RLActionBranchKind.DISCRETE
	b.size = int(data.get("size", 1))
	b.low = float(data.get("low", -1.0))
	b.high = float(data.get("high", 1.0))
	b.head = StringName(data.get("head", ""))
	b.labels = PackedStringArray(data.get("labels", []))
	return b


## [-1, 1] to [low, high]. The only place this math exists in GDScript.
func from_unit(u: float) -> float:
	return u * (high - low) * 0.5 + (high + low) * 0.5
