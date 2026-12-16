@tool
extends RefCounted
## One model the Models page lists: a file in the project, or a model a run kept (not in the project). Preloaded, no
## class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

enum Source { PROJECT, RUN }

var source: Source = Source.PROJECT
var path := ""
## The model's full name, the details' heading ("reach_long.rlmodel", "baseline · best").
var title := ""
## Its name in the list, which may be cut short ("reach_long.rlmodel", "baseline").
var list_title := ""
## The dim text beside it, never cut: what tells two models of a run apart ("in use", "best · 1.43").
var detail := ""
## The run that kept the model (a run entry), else null.
var run: RunFolder
## The index of the run among the library's runs; its colour is RLTheme.run(control, run_index).
var run_index := -1
var run_model: RunModel


func is_in_project() -> bool:
	return source == Source.PROJECT
