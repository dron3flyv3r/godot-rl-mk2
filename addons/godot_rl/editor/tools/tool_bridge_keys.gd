@tool
extends RefCounted
## The fields that cross between the Tools page and C#. Written in C# by GodotRL.Tools.ToolBridge and OpenToolHandle, which say what each holds.


class RLToolbox:
	const TOOLS := "tools"
	const PROBLEMS := "problems"
	const ID := "id"
	const NAME := "name"
	const SUMMARY := "summary"
	const GROUP := "group"
	const GROUP_LABEL := "group_label"
	const MISSING := "missing"
	const SOURCE := "source"
	const RUN_CHART := "run_chart"
	const STUBBORN := "stubborn_tools"


class RLSubject:
	const RUN_FOLDER := "run_folder"
	const MODEL_PATH := "model_path"
	const SHOWN_RUNS := "shown_runs"
	const RUNS_FOLDER := "runs_folder"
	const PROJECT_FOLDER := "project_folder"


class RLPage:
	const PHASE := "phase"
	const REASON := "reason"
	const MISSING_INPUT := "missing_input"
	const FRACTION := "fraction"
	const PROGRESS_TEXT := "progress_text"
	const PROBLEMS := "problems"
	const RESULT := "result"
	const ACTION_RESULT := "action_result"
	const OWN_PAGE := "own_page"
	const INPUTS := "inputs"
	const OPTIONS := "options"
	const ACTIONS := "actions"
	const NAME := "name"
	const LABEL := "label"
	const KIND := "kind"
	const CANDIDATES := "candidates"
	const CHOSEN := "chosen"
	const IS_LIST := "is_list"
	const KEY := "key"
	const CONTROL := "control"
	const VALUE := "value"
	const MIN := "min"
	const MAX := "max"
	const IS_WHOLE := "is_whole"
	const IS_OPTIONAL := "is_optional"
	const HELP := "help"
