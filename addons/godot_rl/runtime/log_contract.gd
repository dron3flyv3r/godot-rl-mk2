extends RefCounted
## How a diagnostic the C# log reports reaches RLLog's listeners: the C# runtime makes an RLDiagnostic (MAKE on
## DIAGNOSTIC_SCRIPT) and hands it to RLLog (DELIVER on LOG_SCRIPT), which does not print it again.
## runtime_cs/Bridge/RLContract.Log.cs holds the same names. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/runtime/log_contract.gd"
const LOG_SCRIPT := "res://addons/godot_rl/runtime/rl_log.gd"
const DIAGNOSTIC_SCRIPT := "res://addons/godot_rl/runtime/rl_diagnostic.gd"

## A static of RLLog, called with the RLDiagnostic.
const DELIVER := &"deliver"
## A static of RLDiagnostic, called with (severity, code, path, message).
const MAKE := &"make"
