@tool
extends RefCounted
## How the Overview cards read a run, as RunEntry reads it: a section from what the training game reports while the
## run trains here (RunEntry.live), else from its run.json; and whether the run trains now. Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The newest reading of the section `reader` reads (RLRunProgress, RLRunWorkers, ...).
static func section(entry: RunEntry, reader: Script) -> RLRunSection:
	return entry.section(reader)


## True while the run trains: its game reports it as active, or its run.json was written a moment ago.
static func is_training(entry: RunEntry) -> bool:
	return entry.is_live()
