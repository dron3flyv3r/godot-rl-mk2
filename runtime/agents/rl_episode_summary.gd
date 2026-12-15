class_name RLEpisodeSummary
extends RefCounted
## Twin of GodotRL.Training.EpisodeSummary: how an episode ended.

var agent := 0
var reward := 0.0
var length := 0
## RLAgent.EpisodeResult
var result := 0
## Curriculum stage; -1 without one.
var stage := -1
## Curriculum table version; 0 without one.
var table_version := 0
## RLRewardSource (null = unlabeled) -> total
var sources := {}


func total_of(source: RLRewardSource) -> float:
	return sources.get(source, 0.0)
