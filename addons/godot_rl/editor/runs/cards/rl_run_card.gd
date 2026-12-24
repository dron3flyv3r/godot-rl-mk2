@tool
@abstract
class_name RLRunCard
extends RLCard
## A card of a run's Overview tab (Results, Setup, Network, Models, Scene, Files, ...): a framed card (RLCard) in one
## of the tab's two columns, in order(). A new card is one new class_name file. The tab hands a card the run (show) when
## another run is chosen and whenever the run moved (RLRunEntry.revision); its controls are made once and only their text
## changes, so a live run's numbers move without rebuilding anything.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

## The two columns of the Overview tab.
enum RLColumn { LEFT, RIGHT }


# docs: hook
## The column the card sits in; the left one unless overridden.
func column() -> RLColumn:
	return RLColumn.LEFT


# docs: hook
## False while the card has nothing to say about `entry` (Curriculum on a run without lessons): it is hidden.
func is_relevant(_entry: RLRunEntry) -> bool:
	return true


## Shows `entry` in the body.
@abstract func show(entry: RLRunEntry) -> void
