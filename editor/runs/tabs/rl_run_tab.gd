@tool
@abstract
class_name RLRunTab
extends RLEditorView
## A tab of the run view on the Runs page (Charts, Workers, Overview; Analyze later): one way of looking at the chosen
## run. The run view makes every RLRunTab it finds (one new class_name file adds a tab), orders them by order(), shows
## a tab only while is_relevant() holds for the chosen run, and hands the tab the run every time it is chosen or its
## live status arrives. A tab builds its controls once and changes them only where a value differs.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The tab's content. `runs` is the Runs page's run set: the chosen run, the runs shown in the charts, their signals.
@abstract func build(context: RLEditorContext, runs: RunSet) -> Control


## False while the tab has nothing to show for `entry` (Workers on a run without workers): its tab is hidden.
func is_relevant(_entry: RunEntry) -> bool:
	return true


## Another run was chosen, or the chosen run's live status arrived: show `entry`.
@abstract func show_run(entry: RunEntry) -> void


## The tab is on screen: read what the run wrote since (about once a second).
func poll() -> void:
	pass


## The tab came on screen.
func shown() -> void:
	pass


## The tab left the screen.
func hidden() -> void:
	pass
