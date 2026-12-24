@tool
extends RefCounted
## The matches of a run as the Matches tab shows them, the subject of its cards: every side with its results, its opponents and
## the runs of the behaviors that play it (each behavior trains in a folder of its own). Preloaded, no class_name.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RATING := &"self_play/rating"


class RLRunSide:
	var name := ""
	## Its place among the sides, which its colour follows.
	var index := 0
	var results: RLRunMatches.RLMatchSide
	## Its rating, versions and listed opponents; null when it has no rating.
	var line_up: RLRunSelfPlay.RLLineUp
	## The run of its first behavior; null when that is not in the runs folder.
	var entry: RLRunEntry


	func keeps_versions() -> bool:
		return line_up != null and line_up.keeps_versions


	## The rating after each update, or null.
	func ratings() -> RLMetricSeries:
		return entry.metrics().series(RATING) if entry != null else null


var entry: RLRunEntry
var matches: RLRunMatches
var self_play: RLRunSelfPlay
var sides: Array[RLRunSide] = []


func _init(entry_: RLRunEntry, runs: RLRunSet) -> void:
	entry = entry_
	matches = entry.section(RLRunMatches)
	self_play = entry.section(RLRunSelfPlay)
	for results in matches.sides:
		_add(results.name, results, runs)
	for line_up in self_play.line_ups:
		if matches.side(line_up.name) == null:
			_add(line_up.name, RLRunMatches.RLMatchSide.new(), runs)


func has_matches() -> bool:
	return matches.has_matches() or self_play.has_self_play()


func with_versions() -> Array[RLRunSide]:
	return sides.filter(func(side: RLRunSide) -> bool: return side.keeps_versions())


## The run's folder, which the versions' folders are relative to.
func run_path() -> String:
	return entry.run.run_path()


func _add(name: String, results: RLRunMatches.RLMatchSide, runs: RLRunSet) -> void:
	var side := RLRunSide.new()
	side.name = name
	side.index = sides.size()
	side.results = results
	side.line_up = self_play.line_up(name)
	var behavior := side.line_up.behaviors[0] if side.line_up != null else name
	side.entry = entry if entry.run.behavior == behavior else runs.entry_of(run_path().path_join(behavior))
	sides.append(side)
