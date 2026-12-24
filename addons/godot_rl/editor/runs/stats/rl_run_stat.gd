@tool
@abstract
class_name RLRunStat
extends RefCounted
## A stat tile of a training run (Steps, Speed, Elapsed, Time left, ...), in the row of tiles above the Charts tab while
## the run trains here. It reads the run as the Runs page tracks it (RunEntry: its latest report, paused or not). A new tile is one new class_name file; the row orders them by order(). Every tile is width_chars() wide
## whatever its value says, so a growing number never moves the tiles beside it.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The tile's caption ("Steps").
@abstract func label() -> String


## The tile's value for `entry` ("122,881 / 3,000,000"); empty when the run has not reported it yet.
@abstract func value_text(entry: RLRunEntry) -> String


## The tile's width in characters of the editor's font, fixed for the run.
func width_chars() -> int:
	return 10


## False while the run has no such value (Evaluation reward before the first evaluation): the tile is hidden.
func is_relevant(_entry: RLRunEntry) -> bool:
	return true


func order() -> int:
	return 0
