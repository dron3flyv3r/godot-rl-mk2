class_name RLMatchResult
extends RefCounted
## How a match ended for each side: 1 is the best rank, and sides may share one. A side is a team, or an agent without a
## team.

const FIRST := 1

## By the side's instance id: a side that was freed during the match keeps its rank.
var _ranks: Dictionary[int, int] = {}
var _is_draw := false


## Gives the node's side a rank; 1 is the best. Pass a team, an agent or an agent's body.
func place(side: Node, rank: int) -> void:
	var ranked := RL.side_of(side)
	if ranked != null:
		_ranks[ranked.get_instance_id()] = maxi(rank, FIRST)


## The rank of the node's side; 0 when it has none.
func rank_of(side: Node) -> int:
	var ranked := RL.side_of(side)
	return 0 if ranked == null else _ranks.get(ranked.get_instance_id(), 0)


## Every side that has a rank and still exists.
func sides() -> Array[Node]:
	var ranked: Array[Node] = []
	ranked.assign(_ranks.keys().filter(is_instance_id_valid).map(instance_from_id))
	return ranked


## The sides ranked first; empty after a draw.
func winners() -> Array[Node]:
	if is_draw():
		return []
	return _ranked_first()


## True when nobody won: all sides share the first rank, or the match ended without a result.
func is_draw() -> bool:
	return _is_draw or _ranks.is_empty() or (_ranks.size() > 1 and _ranks.values().count(FIRST) == _ranks.size())


func _ranked_first() -> Array[Node]:
	var first: Array[Node] = []
	for side in sides():
		if _ranks[side.get_instance_id()] == FIRST:
			first.append(side)
	return first


## The environment, for a match without a winner: every side shares the first rank.
func _draw(all_sides: Array) -> void:
	_is_draw = true
	_ranks.clear()
	for side: int in all_sides:
		_ranks[side] = FIRST


## The environment: sides the game left out come last, together.
func _place_the_rest(all_sides: Array) -> void:
	var last := 0
	for rank: int in _ranks.values():
		last = maxi(last, rank)
	for side: int in all_sides:
		if not _ranks.has(side):
			_ranks[side] = last + 1


func _is_empty() -> bool:
	return _ranks.is_empty()


## Instance ids and their ranks, also of sides that are gone.
func _ranks_by_id() -> Dictionary[int, int]:
	return _ranks


func _result_for(side: Node) -> RL.EpisodeResult:
	if is_draw():
		return RL.EpisodeResult.DRAW
	return RL.EpisodeResult.SUCCESS if _ranks.get(side.get_instance_id(), 0) == FIRST else RL.EpisodeResult.FAILURE
