@tool
class_name RLRecordOptions
extends RLLaunchOptions
## What a launch in RLRecordMode records.

## How many steps to record, all agents together. A step is one decision of one agent. The game ends after the last one.
var steps := 1000
## The file to write (.rlrec). Empty: a new one in `_recordings` below the runs folder.
var file := ""
## Runs the game at normal speed, to watch it. Off: as fast as the computer can.
var real_time := false
## The name of the behavior whose agents are recorded. Empty: the agents that play the request's model, or without one those
## of the behavior that decides first.
var behavior := ""
