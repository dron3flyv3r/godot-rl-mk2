class_name RLMatchResult
extends RefCounted
## How a match ended for each side: 1 is the best rank, and sides may share one. A side is a team, or an agent without a
## team.

const FIRST := 1

var _ranks: Dictionary[Node, int] = {}
var _is_draw := false


## Gives the node's side a rank; 1 is the best. Pass a team, an agent or an agent's body.
func place(side: Node, rank: int) -> void:
	_ranks[RL.side_of(side)] = maxi(rank, FIRST)


## The rank of the node's side; 0 when it has none.
func rank_of(side: Node) -> int:
	return _ranks.get(RL.side_of(side), 0)


## Every side that has a rank and still exists.
func sides() -> Array[Node]:
	var ranked: Array[Node] = []
	ranked.assign(_ranks.keys().filter(is_instance_valid))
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
		if _ranks[side] == FIRST:
			first.append(side)
	return first


## The environment, for a match without a winner: every side shares the first rank.
func _draw(all_sides: Array[Node]) -> void:
	_is_draw = true
	_ranks.clear()
	for side in all_sides:
		_ranks[side] = FIRST


## The environment: sides the game left out come last, together.
func _place_the_rest(all_sides: Array[Node]) -> void:
	var last := 0
	for rank: int in _ranks.values():
		last = maxi(last, rank)
	for side in all_sides:
		if not _ranks.has(side):
			_ranks[side] = last + 1


func _result_for(side: Node) -> RL.EpisodeResult:
	if is_draw():
		return RL.EpisodeResult.DRAW
	return RL.EpisodeResult.SUCCESS if _ranks.get(side, 0) == FIRST else RL.EpisodeResult.FAILURE
