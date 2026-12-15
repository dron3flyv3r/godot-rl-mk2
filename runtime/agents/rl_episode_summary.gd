class_name RLEpisodeSummary
extends RefCounted
## Twin of GodotRL.Training.EpisodeSummary: how an episode ended.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

var agent := 0
var reward := 0.0
var length := 0
var result: RLAgent.EpisodeResult = RLAgent.EpisodeResult.NONE
## Curriculum stage of the episode's draw; Contract.StageRef.NONE without one.
var stage: int = Contract.StageRef.NONE
## Table version of the draw (wire form, carried as is); Contract.TableVersion.NONE without one.
var table_version: int = Contract.TableVersion.NONE
## RLRewardSource (null = unlabeled) -> total
var sources := {}


func total_of(source: RLRewardSource) -> float:
	return sources.get(source, 0.0)
