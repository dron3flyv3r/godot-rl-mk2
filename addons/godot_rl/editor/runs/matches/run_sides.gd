@tool
extends RefCounted
## The matches of a run as the Matches tab shows them, the subject of its cards: every side with its results, its opponents and
## the runs of the behaviors that play it (each behavior trains in a folder of its own). Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RATING := &"self_play/rating"


class RunSide:
	var name := ""
	## Its place among the sides, which its colour follows.
	var index := 0
	var results: RLRunMatches.MatchSide
	## Its rating, versions and listed opponents; null when it has no rating.
	var line_up: RLRunSelfPlay.LineUp
	## The run of its first behavior; null when that is not in the runs folder.
	var entry: RunEntry


	func keeps_versions() -> bool:
		return line_up != null and line_up.keeps_versions


	## The rating after each update, or null.
	func ratings() -> MetricSeries:
		return entry.metrics().series(RATING) if entry != null else null


var entry: RunEntry
var matches: RLRunMatches
var self_play: RLRunSelfPlay
var sides: Array[RunSide] = []


func _init(entry_: RunEntry, runs: RunSet) -> void:
	entry = entry_
	matches = entry.section(RLRunMatches)
	self_play = entry.section(RLRunSelfPlay)
	for results in matches.sides:
		_add(results.name, results, runs)
	for line_up in self_play.line_ups:
		if matches.side(line_up.name) == null:
			_add(line_up.name, RLRunMatches.MatchSide.new(), runs)


func has_matches() -> bool:
	return matches.has_matches() or self_play.has_self_play()


func with_versions() -> Array[RunSide]:
	return sides.filter(func(side: RunSide) -> bool: return side.keeps_versions())


## The run's folder, which the versions' folders are relative to.
func run_path() -> String:
	return entry.run.run_path()


func _add(name: String, results: RLRunMatches.MatchSide, runs: RunSet) -> void:
	var side := RunSide.new()
	side.name = name
	side.index = sides.size()
	side.results = results
	side.line_up = self_play.line_up(name)
	var behavior := side.line_up.behaviors[0] if side.line_up != null else name
	side.entry = entry if entry.run.behavior == behavior else runs.entry_of(run_path().path_join(behavior))
	sides.append(side)
