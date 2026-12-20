@tool
@abstract
class_name RLScreenPage
extends RLEditorView
## A page of the GodotRL main screen (Runs, Models), picked with the segmented control in the screen's top bar. build()
## makes the page's content, which owns the whole area under the top bar; build_toolbar() what the page adds to the top
## bar after the page switch. The page keeps the controls it made and updates them when its data changes;
## shown()/hidden() tell it when to start and stop watching.


## The page's area under the top bar.
@abstract func build(context: RLEditorContext) -> Control


## What the page adds to the screen's top bar, after the page switch, shown while the page is; null for nothing. It
## gets the rest of the bar's width.
func build_toolbar(_context: RLEditorContext) -> Control:
	return null


func shown() -> void:
	pass


func hidden() -> void:
	pass
