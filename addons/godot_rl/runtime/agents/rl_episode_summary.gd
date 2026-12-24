class_name RLEpisodeSummary
extends RefCounted
## How an episode went.
##
## Twin of GodotRL.Training.EpisodeSummary.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

# docs: internal
## The agent's stepper index.
var agent := 0
## All rewards of the episode added up.
var reward := 0.0
## How many decisions the agent made.
var length := 0
## How the episode ended; NONE when nobody said.
var result: RL.EpisodeResult = RL.EpisodeResult.NONE
# docs: internal
## Curriculum stage of the episode's draw; RLContract.RLStageRef.NONE without one.
var stage: int = RLContract.RLStageRef.NONE
# docs: internal
## Table version of the draw (wire form, carried as is); RLContract.RLTableVersion.NONE without one.
var table_version: int = RLContract.RLTableVersion.NONE
## What each reward source paid, by RLRewardSource; rewards without a source are under null.
var sources := {}


## What one reward source paid in the episode; null asks for the rewards without a source.
func total_of(source: RLRewardSource) -> float:
	return sources.get(source, 0.0)


# docs: internal
## The wire form (RLContract.EpisodeSlot), sources by name (unlabeled as RLStd.RLRewards.UNLABELED);
## those that share a name are added up.
func to_slots() -> Array:
	var totals := {}
	for source: RLRewardSource in sources:
		var source_name := source.name if source != null else RLStd.RLRewards.UNLABELED
		totals[source_name] = totals.get(source_name, 0.0) + sources[source]
	var slots := []
	slots.resize(RLContract.EpisodeSlot.COUNT)
	slots[RLContract.EpisodeSlot.AGENT] = agent
	slots[RLContract.EpisodeSlot.REWARD] = reward
	slots[RLContract.EpisodeSlot.LENGTH] = length
	slots[RLContract.EpisodeSlot.RESULT] = result
	slots[RLContract.EpisodeSlot.STAGE] = stage
	slots[RLContract.EpisodeSlot.TABLE_VERSION] = table_version
	slots[RLContract.EpisodeSlot.SOURCES] = totals
	return slots
