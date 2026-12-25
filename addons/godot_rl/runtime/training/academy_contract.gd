extends RefCounted
## Every name the GDScript Academy (rl_academy.gd) and its C# engine use to reach each other, and the model
## the engine loads when a session ends. runtime_cs/Bridge/AcademyContract.cs holds the same
## names. Preloaded, no class_name.

## The engine the Academy makes its first child (.NET builds only).
const ENGINE_SCRIPT := "res://addons/godot_rl/training/Academy/AcademyRunner.cs"

## Engine methods.
const STOP_TRAINING := &"StopTraining"
const REQUEST_CHECKPOINT := &"RequestCheckpoint"
const SET_TIME_SCALE := &"SetTimeScale"
## True once every session of the run has ended.
const IS_FINISHED := &"IsFinished"
## Who plays a side now, by its instance id (side_player_state.gd Keys).
const PLAYER_OF := &"PlayerOf"

## Engine signals, each carrying the behavior resource first.
const UPDATE_FINISHED := &"UpdateFinished"
const TRAINING_FINISHED := &"TrainingFinished"
const LESSON_CHANGED := &"LessonChanged"

## Academy properties the engine reads when the run starts.
const TOTAL_STEPS := &"total_steps"
const TIME_SCALE := &"time_scale"
const SEED := &"seed"
const RUNS_FOLDER := &"runs_folder"
const PROGRESS_EPISODES := &"progress_episodes"
const PRINT_PROGRESS := &"print_progress"
const DEFAULT_ALGORITHM := &"default_algorithm"
const CHECKPOINT_EVERY := &"checkpoint_every"
const KEEP_CHECKPOINTS := &"keep_checkpoints"
const LONG_TERM_EVERY := &"long_term_every"

## The SEED that picks a new seed for every run.
const RANDOM_SEED := -1

## When a session ends, its agents play the model it wrote: RLModel.load_file(path), then the agent
## core's set_model_override(model) (rl_contract.gd Core).
const MODEL_SCRIPT := "res://addons/godot_rl/runtime/inference/rl_model.gd"
const MODEL_LOAD_FILE := &"load_file"
const MODEL_FROM_BYTES := &"from_bytes"
