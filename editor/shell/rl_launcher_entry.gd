@tool
@abstract
class_name RLLauncherEntry
extends RLEditorView
## An entry of the run bar's Train menu (Train, Train headless, Resume last run, Check scene, ...): its title, a short
## detail beside it, whether it can run now and what it does. Entries of one group() sit together, groups apart.


## The grey text beside the title ("this scene · single process"); empty for none.
func detail(_context: RLEditorContext) -> String:
	return ""


## Entries of one group sit together; a separator splits groups (lower first).
func group() -> int:
	return 0


## True for the entry the run bar's Train button and the Live page's Train button run (one entry says so; with several the
## first by group and order is used).
func is_default() -> bool:
	return false


func is_enabled(_context: RLEditorContext) -> bool:
	return true


@abstract func activate(context: RLEditorContext) -> void
