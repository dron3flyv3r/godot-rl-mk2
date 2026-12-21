@tool
extends RLPlan
## What the + Chart and Edit… dialog does when confirmed: hand the entry to the layout (add it, or put it where the
## entry it copies is). Preloaded, no class_name.

var entry: RLChartEntry
## What puts the entry in the layout: called with the entry.
var apply: Callable


func _init(entry_: RLChartEntry, apply_: Callable) -> void:
	entry = entry_
	apply = apply_


func problem() -> String:
	return entry.problem()


func perform(_context: RLEditorContext) -> Array[RLDiagnostic]:
	apply.call(entry)
	return []
