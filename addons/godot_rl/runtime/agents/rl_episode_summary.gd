class_name RLEpisodeSummary
extends RefCounted
## How an episode went.
##
## Twin of GodotRL.Training.EpisodeSummary.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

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
## Curriculum stage of the episode's draw; Contract.StageRef.NONE without one.
var stage: int = Contract.StageRef.NONE
# docs: internal
## Table version of the draw (wire form, carried as is); Contract.TableVersion.NONE without one.
var table_version: int = Contract.TableVersion.NONE
## What each reward source paid, by RLRewardSource; rewards without a source are under null.
var sources := {}


## What one reward source paid in the episode; null asks for the rewards without a source.
func total_of(source: RLRewardSource) -> float:
	return sources.get(source, 0.0)


# docs: internal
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
