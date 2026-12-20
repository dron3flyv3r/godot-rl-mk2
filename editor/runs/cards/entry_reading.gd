@tool
extends RefCounted
## How the Overview cards and the Workers tab read a run: a section from what the training game reports while the run
## trains (RunEntry.live), else from its run.json; and whether the run trains now. Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The newest reading of the section `reader` reads (RLRunProgress, RLRunWorkers, ...).
static func section(entry: RunEntry, reader: Script) -> RLRunSection:
	return entry.live.section(reader) if entry.live != null else entry.run.section(reader)


## True while the run trains: its game reports it as active, or its run.json was written a moment ago.
static func is_training(entry: RunEntry) -> bool:
	return (entry.live != null and entry.live.is_active()) or entry.is_live()
