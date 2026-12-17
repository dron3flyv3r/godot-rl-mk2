@tool
@abstract
class_name RLLiveSection
extends RLEditorView
## A block of the Live page: what one part of the run that trains now looks like (its progress, its curriculum, its
## charts, its diagnostics, later the state of its workers). The page makes every RLLiveSection it finds, puts each in
## the part of the page its place() names under a header with its heading(), and hands it the run to show every time
## the run's status arrives. A section builds its controls once and changes them only where a value differs.

const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")

## Where a section goes on the page: a strip above the rest, the large area, or the column beside it.
enum Place { TOP, MAIN, SIDE }


@abstract func build(context: RLEditorContext) -> Control


func place() -> Place:
	return Place.SIDE


## The text of the section's header; empty for none. Defaults to the title.
func heading() -> String:
	return title()


## False while the section has nothing to say about `run` (a curriculum section of a run without lessons): it is hidden.
func is_relevant(_run: LiveRun) -> bool:
	return true


## The run's status arrived or another run was chosen: show it.
@abstract func show_run(run: LiveRun) -> void


## The page is on screen: read what the run wrote since (called about once a second).
func poll() -> void:
	pass
