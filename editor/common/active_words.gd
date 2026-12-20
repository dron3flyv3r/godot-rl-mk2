@tool
extends RefCounted
## The one place the editor words a run that has not ended: "Training", or "Paused" while its game is paused. The run
## bar's chip, the run header and the status line over the GodotRL screen all say it so. How a run ended is
## FinishWords'. Preloaded, no class_name.

const TRAINING := "Training"
const PAUSED := "Paused"


static func of(paused: bool) -> String:
	return PAUSED if paused else TRAINING
