@tool
@abstract
class_name RLRunCard
extends RLEditorView
## A card of a run's Overview tab (Results, Setup, Network, Models, Scene, Files, ...): a panel with a header (its
## heading()) in one of the tab's two columns, in order(). A new card is one new class_name file. Its controls are made
## once and only their text changes, so a live run's numbers move without rebuilding anything.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

enum Column { LEFT, RIGHT }


func column() -> Column:
	return Column.LEFT


## The text of the card's header. Defaults to the title.
func heading() -> String:
	return title()


## False while the card has nothing to say about `entry` (Curriculum on a run without lessons): it is hidden.
func is_relevant(_entry: RunEntry) -> bool:
	return true


## The card's body, under its header.
@abstract func build(context: RLEditorContext) -> Control


## Shows `entry` in the body.
@abstract func fill(entry: RunEntry) -> void


## True: filled again on every live update of a training run. False: only when another run is chosen.
func follows_live_run() -> bool:
	return false
