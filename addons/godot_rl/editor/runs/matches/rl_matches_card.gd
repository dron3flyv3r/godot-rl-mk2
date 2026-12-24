@tool
@abstract
class_name RLMatchesCard
extends RLCard
## A card of a run's Matches tab (Rating, Results, Versions): a framed card (RLCard) whose subject is the run's sides
## (RunSides), in order(). A new card is one new class_name file.

const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")

enum RLWidth { WIDE, NARROW, FULL }


## How much of a row it takes: a wide and a narrow card stand side by side where there is room.
func width() -> RLWidth:
	return RLWidth.FULL


@abstract func show(sides: RLRunSides) -> void
