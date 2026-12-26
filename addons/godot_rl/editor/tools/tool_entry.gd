@tool
extends RefCounted
## One tool of the toolbox, as C# describes it for a run or a model. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")

var id := ""
var name := ""
var summary := ""
var group := ""
var group_label := ""
## Why it cannot open here; empty when it can.
var missing := ""
## Where a tool that is not the plugin's comes from; empty for the plugin's own.
var source := ""
## Whether it can be a chart on the Charts tab.
var is_chart := false


static func of(form: Dictionary) -> RefCounted:
	var entry: RefCounted = load("res://addons/godot_rl/editor/tools/tool_entry.gd").new()
	entry.id = form[Keys.Toolbox.ID]
	entry.name = form[Keys.Toolbox.NAME]
	entry.summary = form.get(Keys.Toolbox.SUMMARY, "")
	entry.group = form.get(Keys.Toolbox.GROUP, "")
	entry.group_label = form.get(Keys.Toolbox.GROUP_LABEL, "")
	entry.missing = form.get(Keys.Toolbox.MISSING, "")
	entry.source = form.get(Keys.Toolbox.SOURCE, "")
	entry.is_chart = form.get(Keys.Toolbox.RUN_CHART, false)
	return entry


## What the toolbox says under the name: why the tool cannot open, else what it does.
func line() -> String:
	return missing if not missing.is_empty() else summary


## Whether every word of the search `query` is in what the toolbox shows of the tool.
func matches(query: String) -> bool:
	var shown := " ".join([name, line(), group_label, source])
	return Array(query.split(" ", false)).all(func(word: String) -> bool: return shown.containsn(word))
