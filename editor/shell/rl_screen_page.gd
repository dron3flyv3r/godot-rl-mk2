@tool
@abstract
class_name RLScreenPage
extends RLEditorView
## A page of the GodotRL main screen (Runs, Models, Live), picked with the screen's segmented control. build() makes the
## page's content, build_sidebar() what goes under the segmented control. The page keeps the controls it made and
## updates them when its data changes; shown()/hidden() tell it when to start and stop watching.


## The page's main area.
@abstract func build(context: RLEditorContext) -> Control


## The page's sidebar under the segmented control; null for none.
func build_sidebar(_context: RLEditorContext) -> Control:
	return null


## What the page adds to the screen's top bar, after the page switch; null for nothing.
func build_toolbar(_context: RLEditorContext) -> Control:
	return null


func shown() -> void:
	pass


func hidden() -> void:
	pass
