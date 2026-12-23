@tool
class_name RLModelSet
extends Resource
## Opponents of different strength for your game, from one training run. Works without .NET, also on the web.
##
## Make one with **Export opponents** on a run's **Matches** tab.

## The opponents, in any order.
@export var entries: Array[RLModelSetEntry] = []


## How many levels there are.
func size() -> int:
	return entries.size()


## The opponent at `index`; null when there is none.
func entry(index: int) -> RLModelSetEntry:
	return entries[index] if index >= 0 and index < entries.size() else null


## The opponent whose rating is nearest to `rating`; null when the set is empty. Of two as near, the weaker one.
func closest_to_rating(rating: float) -> RLModelSetEntry:
	return _first_by(func(a: RLModelSetEntry, b: RLModelSetEntry) -> bool:
		var to_a := absf(a.rating - rating)
		var to_b := absf(b.rating - rating)
		return a.rating < b.rating if is_equal_approx(to_a, to_b) else to_a < to_b)


## The opponent with the lowest rating; null when the set is empty.
func weakest() -> RLModelSetEntry:
	return _first_by(func(a: RLModelSetEntry, b: RLModelSetEntry) -> bool: return a.rating < b.rating)


## The opponent with the highest rating; null when the set is empty.
func strongest() -> RLModelSetEntry:
	return _first_by(func(a: RLModelSetEntry, b: RLModelSetEntry) -> bool: return a.rating > b.rating)


func _first_by(comes_first: Callable) -> RLModelSetEntry:
	var first: RLModelSetEntry = null
	for candidate in entries:
		if candidate != null and (first == null or comes_first.call(candidate, first)):
			first = candidate
	return first
