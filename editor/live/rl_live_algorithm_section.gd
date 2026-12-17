@tool
class_name RLLiveAlgorithmSection
extends RLLiveSection
## What the run trains with: the algorithm and the few settings that tell runs apart, as the algorithm summarises them.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

const ALGORITHM := "Algorithm"

var grid: ValueGrid
var _summary_captions := PackedStringArray()


func title() -> String:
	return "Algorithm"


func order() -> int:
	return 30


func build(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func is_relevant(run: LiveRun) -> bool:
	return not run.description().algorithm_label.is_empty()


func show_run(run: LiveRun) -> void:
	var description := run.description()
	var captions := PackedStringArray(description.algorithm_summary.keys())
	if captions != _summary_captions:
		grid.clear_rows()
		_summary_captions = captions
	grid.set_value(ALGORITHM, description.algorithm_label)
	for caption in captions:
		grid.set_value(caption, description.algorithm_summary[caption])
