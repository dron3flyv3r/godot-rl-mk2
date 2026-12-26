@tool
@abstract
class_name RLRunTab
extends RLTabView
## A tab of the run view on the Runs page (Charts, Workers, Overview, Network, Tools): one way of looking at the chosen
## run. The run view makes every RLRunTab it finds (one new class_name file adds a tab), orders them by order(), lists a
## tab only while is_relevant() holds for the chosen run, and hands the tab the run (show) whenever it is chosen or moved.
## context.show_run(path, tab, target) opens a tab at a target of its own (focus). A tab builds its controls once and
## changes them only where a value differs.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


## The tab's content. `runs` is the Runs page's run set: the chosen run, the runs shown in the charts, their signals.
@abstract func build(context: RLEditorContext, runs: RLRunSet) -> Control


## False while the tab has nothing to show for `entry` (Workers on a run without workers): its tab is hidden.
func is_relevant(_entry: RLRunEntry) -> bool:
	return true


## Another run was chosen, or the chosen run moved: show `entry`.
@abstract func show(entry: RLRunEntry) -> void
