extends RefCounted
## One agent's episode: running, end requested (result, outcome), ended. Preloaded, no class_name.

var count := 0
var steps := 0
var end_requested := false
var end_result := 0
var end_outcome := 0


func request_end(result: int, outcome: int) -> void:
	if end_requested:
		return
	end_requested = true
	end_result = result
	end_outcome = outcome


func begin() -> void:
	count += 1
	steps = 0
	end_requested = false
	end_result = 0
	end_outcome = 0
