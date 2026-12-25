@tool
extends RefCounted
## One agent as the Agent dock shows it, filled by agent_watch.gd. The observation arrays line up value by value
## (the vector part of the row, its sensors' values included); tensors holds each tensor input; the source arrays
## line up source by source; mask_names name each mask entry ("field/choice"). Preloaded, no class_name.

const RLMatchState := preload("res://addons/godot_rl/runtime/debug/records/match_state.gd")
const RLObservedTensor := preload("res://addons/godot_rl/runtime/debug/records/observed_tensor.gd")

var path := NodePath()
var behavior := ""
## Physics ticks between the agent's decisions (its own or its behavior's), and whether it repeats its action between them.
var decision_period := 1
var repeat_actions := false
## Episodes this agent began, its steps in this one and their game time in seconds.
var episode := 0
var episode_step := 0
## The most steps an episode runs ("Step 24 / 200"); null when episodes have no step limit.
var max_decisions: Variant = null
## The curriculum lesson the current episode was drawn from (0 first); null without a curriculum.
var lesson: Variant = null
var episode_seconds := 0.0
var step_reward := 0.0
var episode_reward := 0.0
## Every step that closed since the previous report, oldest first: its step in its episode (a smaller number than the
## one before starts a new episode) and its reward.
var recent_steps := PackedInt32Array()
var recent_rewards := PackedFloat32Array()
var source_names := PackedStringArray()
var source_step := PackedFloat32Array()
var source_episode := PackedFloat32Array()
var observation_names := PackedStringArray()
## What a person reads for each name ("to_target.x" for the vector's "to_target/0"), one per name.
var observation_labels := PackedStringArray()
## Each value as the agent gave it, its key's range, and the value the policy got (scaled to -1..1, clamped).
var observation_raw := PackedFloat32Array()
var observation_low := PackedFloat32Array()
var observation_high := PackedFloat32Array()
var observation_scaled := PackedFloat32Array()
var tensors: Array[RLObservedTensor] = []
var action_names := PackedStringArray()
var action_values := PackedFloat32Array()
var mask_names := PackedStringArray()
## 1 where a choice is allowed.
var mask := PackedByteArray()
## The match the agent is in, with who plays the other sides.
var match_ := RLMatchState.new()
var paused := false
## The reward sources whose reward pauses the game (RLGameLink.pause_sources).
var pause_sources := PackedStringArray()


## Source i's reward in the last step, by name; null when the source gave none this episode.
func step_reward_of(source_name: String) -> Variant:
	var i := source_names.find(source_name)
	if i < 0:
		return null
	return source_step[i]


func value_of(observation_name: String) -> Variant:
	var i := observation_names.find(observation_name)
	if i < 0:
		return null
	return observation_raw[i]
