@tool
extends RefCounted
## One model the Models page lists: a file in the project, or a model a run kept (not in the project). Preloaded, no
## class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

enum RLSource { PROJECT, RUN }

var source: RLSource = RLSource.PROJECT
var path := ""
## The model's full name, the details' heading ("reach_long.rlmodel", "baseline · best").
var title := ""
## Its name in the list, which may be cut short ("reach_long.rlmodel", "12-16 23:18").
var list_title := ""
## What the list's tooltip says: the whole name and where the file is.
var tooltip := ""
## The folder the details' heading shows: the project folder, or the run's folder below its runs folder.
var location := ""
## The dim text beside it, never cut: what tells two models of a run apart ("in use", "best · 1.43").
var detail := ""
## The run that kept the model (a run entry), else null.
var run: RLRunFolder
## The run's colour (RLTheme.run(control, color_index)), as the run library gives it.
var color_index := 0
var run_model: RLRunModel


func is_in_project() -> bool:
	return source == RLSource.PROJECT
