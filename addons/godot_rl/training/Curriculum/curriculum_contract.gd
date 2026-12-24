extends RefCounted
## The plain description an RLCurriculum gives C# (_rl_curriculum_data()): its parameter fields, their
## declared values as one flat row, the base and the lessons (each value a distribution kind id and the
## arguments that kind reads), the revisit share and whether completed lessons save a model. Discrete
## fields carry choice indices, as everywhere flat values travel. runtime_cs/Bridge/RLContract.Curriculum.cs
## holds the same names. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/training/Curriculum/curriculum_contract.gd"

const METHOD := &"_rl_curriculum_data"
const FIELDS := &"fields"
const DECLARED := &"declared"
const BASE := &"base"
const LESSONS := &"lessons"
const REVISIT_SHARE := &"revisit_share"
const SAVE_AT_COMPLETION := &"save_at_completion"
const PROBLEMS := &"problems"


## One parameter field (an RLField).
class RLFieldKeys:
	const NAME := &"name"
	const LABEL := &"label"
	const KIND := &"kind"
	const DISCRETE := &"discrete"
	const CHOICES := &"choices"
	const LOW := &"low"
	const HIGH := &"high"
	const SIZE := &"size"
	const LABELS := &"labels"
	const CHOICE_VALUES := &"choice_values"


## The base or one lesson.
class RLLessonKeys:
	const NAME := &"name"
	const VALUES := &"values"
	const GOAL := &"goal"


## One value of a lesson: the field, the distribution kind id, and that kind's arguments by key.
class RLValueKeys:
	const FIELD := &"field"
	const KIND := &"kind"
	const ARGS := &"args"


## A lesson's goal (RLLessonGoal); the metric is a metric name, empty for none.
class RLGoalKeys:
	const MEASURE := &"measure"
	const THRESHOLD := &"threshold"
	const COMPARE := &"compare"
	const WINDOW := &"window"
	const MIN_STEPS := &"min_steps"
	const METRIC := &"metric"


## One problem the resource found while describing itself (an RLDiagnostic).
class RLProblemKeys:
	const SEVERITY := &"severity"
	const CODE := &"code"
	const PATH := &"path"
	const MESSAGE := &"message"
