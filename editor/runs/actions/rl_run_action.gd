@tool
@abstract
class_name RLRunAction
extends RLEditorView
## Something a user can do with the run chosen on the Runs page: Use Model, Export, Resume, Pause, Stop, Delete. The run
## header shows each action it is_shown() for as a button, or in the "..." menu when in_menu() is true, ordered by
## order(); a new action is one new class_name file. An action that changes what is on disk emits runs_changed() so the
## page reads the runs again.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

@warning_ignore("unused_signal")
signal runs_changed()


## False: a button beside the run's name. True: an entry of the "..." menu.
func in_menu() -> bool:
	return false


## False: the action is left out for `run` (Pause on a stopped run, Resume on a live one) and leaves no gap.
func is_shown(_context: RLEditorContext, _run: RunFolder) -> bool:
	return true


## The button's or menu entry's text for `run` now ("Continue" for a paused run's Pause); title() by default.
func title_for(_context: RLEditorContext, _run: RunFolder) -> String:
	return title()


## The button's editor icon for `run` now; icon_name() by default.
func icon_for(_context: RLEditorContext, _run: RunFolder) -> StringName:
	return icon_name()


## Whether it can run on `run` now (asked when the chosen run, or its state, changes).
func is_enabled(_context: RLEditorContext, _run: RunFolder) -> bool:
	return true


## Why it does what it does, or why it cannot run now.
func tooltip(_context: RLEditorContext, _run: RunFolder) -> String:
	return ""


## Does it; a dialog it opens is parented to `anchor` (a control of the page).
@abstract func activate(context: RLEditorContext, run: RunFolder, anchor: Node) -> void
