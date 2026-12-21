@tool
@abstract
class_name RLAction
extends RLEditorView
## Something a user does with the subject a view shows: a run (RLRunAction), a model (RLModelAction), a row of a run's
## Models card (RLRunModelAction). An ActionBar shows every action of a kind for its subject: a button for each that is
## not in_menu(), the others in its "⋯" menu, each only while is_shown(); a new action is one new class_name file. Each
## kind names its subject's type in its own overrides. An action that changes what is on disk emits files_changed(): the
## bar tells the context, and every page reads again.

## The action changed what is on disk.
@warning_ignore("unused_signal")
signal files_changed()


## False: a button. True: an entry of the "⋯" menu.
func in_menu() -> bool:
	return false


## False: the action is left out for `subject` (Pause on a stopped run) and leaves no gap.
func is_shown(_context: RLEditorContext, _subject) -> bool:
	return true


## The button's or menu entry's text for `subject` now ("Continue" for a paused run's Pause); title() by default.
func title_for(_context: RLEditorContext, _subject) -> String:
	return title()


## The button's editor icon for `subject` now; icon_name() by default.
func icon_for(_context: RLEditorContext, _subject) -> StringName:
	return icon_name()


## Whether it can run on `subject` now; a disabled button shows tooltip() as the reason.
func is_enabled(_context: RLEditorContext, _subject) -> bool:
	return true


## Why it does what it does, or why it cannot run now.
func tooltip(_context: RLEditorContext, _subject) -> String:
	return ""


## Does it. A dialog it opens goes under context.host_dialog().
@abstract func activate(context: RLEditorContext, subject) -> void
