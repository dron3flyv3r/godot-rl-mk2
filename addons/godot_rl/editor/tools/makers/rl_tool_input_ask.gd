@tool
class_name RLToolInputAsk
extends RefCounted
## What a tool's page is on when it asks an RLToolInputMaker for an input: the run or model, and what is chosen for the tool's inputs.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")

## The input that is asked for.
var input: RLToolInput
## Every input of the tool the user can choose.
var inputs: Array[RLToolInput] = []

var _subject := {}


func _init(subject: Dictionary, inputs_: Array[RLToolInput], input_: RLToolInput) -> void:
	_subject = subject
	inputs = inputs_
	input = input_


## The folder of the run the page is on; empty on a model's page. Absolute, as every path here.
func run_folder() -> String:
	return _subject.get(Keys.RLSubject.RUN_FOLDER, "")


## The model file the page is on; empty on a run's page.
func model_path() -> String:
	return _subject.get(Keys.RLSubject.MODEL_PATH, "")


## The folder that holds the runs, for what belongs to no single run.
func runs_folder() -> String:
	return _subject.get(Keys.RLSubject.RUNS_FOLDER, "")


## The tool's first input of the kind `kind`, or null.
func input_of(kind: StringName) -> RLToolInput:
	for candidate in inputs:
		if candidate.kind == kind:
			return candidate
	return null


## The file behind a candidate whose key is its path, or its name in the page's run.
func path_of(key: String) -> String:
	return run_folder().path_join(key) if key.is_relative_path() else key
