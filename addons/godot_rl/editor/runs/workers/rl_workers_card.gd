@tool
@abstract
class_name RLWorkersCard
extends RLCard
## A card of a run's Workers tab (Layout, Steps per second by worker, Workers): a framed card (RLCard), in order(). A new
## card is one new class_name file. The tab hands every card the run (show) while the run's game reports workers; a card
## is hidden while it has nothing to show (is_relevant).

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


func is_relevant(_entry: RLRunEntry) -> bool:
	return true


@abstract func show(entry: RLRunEntry) -> void
