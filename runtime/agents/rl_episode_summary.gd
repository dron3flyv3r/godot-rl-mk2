class_name RLEpisodeSummary
extends RefCounted
## Twin of GodotRL.Training.EpisodeSummary: how an episode ended.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

var agent := 0
var reward := 0.0
var length := 0
var result: RL.EpisodeResult = RL.EpisodeResult.NONE
## Curriculum stage of the episode's draw; Contract.StageRef.NONE without one.
var stage: int = Contract.StageRef.NONE
## Table version of the draw (wire form, carried as is); Contract.TableVersion.NONE without one.
var table_version: int = Contract.TableVersion.NONE
## RLRewardSource (null = unlabeled) -> total
var sources := {}


func total_of(source: RLRewardSource) -> float:
	return sources.get(source, 0.0)


## The wire form (Contract.EpisodeSlot), sources by name (unlabeled as RLStd.Rewards.UNLABELED).
func to_slots() -> Array:
	var totals := {}
	for source: RLRewardSource in sources:
		totals[source.name if source != null else RLStd.Rewards.UNLABELED] = sources[source]
	var slots := []
	slots.resize(Contract.EpisodeSlot.COUNT)
	slots[Contract.EpisodeSlot.AGENT] = agent
	slots[Contract.EpisodeSlot.REWARD] = reward
	slots[Contract.EpisodeSlot.LENGTH] = length
	slots[Contract.EpisodeSlot.RESULT] = result
	slots[Contract.EpisodeSlot.STAGE] = stage
	slots[Contract.EpisodeSlot.TABLE_VERSION] = table_version
	slots[Contract.EpisodeSlot.SOURCES] = totals
	return slots
