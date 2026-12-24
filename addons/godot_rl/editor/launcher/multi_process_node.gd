@tool
extends RefCounted
## An RLMultiProcess node as the editor reads it: its class and property names (repeated by
## GodotRL.MultiProcess.MultiProcessProperties), its Auto/Fixed choice (repeated by RLLayoutChoice), the numbers it
## fixes, and Fix this layout, which writes a layout into it as Fixed numbers. Kept in the editor folder, not beside the node, because the editor's launcher and Workers tab read it and
## training/ is left out of exports that have no .NET. Preloaded, no class_name.


class RLProperties:
	const CLASS := &"RLMultiProcess"
	const WORKERS := &"Workers"
	const WORKER_COUNT := &"WorkerCount"
	const COPIES_PER_WORKER := &"CopiesPerWorker"
	const COPY_COUNT := &"CopyCount"
	const SYNC := &"Sync"
	const PREVIEW_DURING_UPDATE := &"PreviewDuringUpdate"
	const POLICY_LAG := &"PolicyLag"
	const ALLOW_LARGER_UPDATES := &"AllowLargerUpdates"


## The values of RLLayoutChoice.
enum LayoutChoice { AUTO, FIXED }

const PropertyEdit := preload("res://addons/godot_rl/editor/inspectors/support/property_edit.gd")

const FIX_LAYOUT := "Fix this layout"
const FIX_LAYOUT_HINT := "Sets Workers and Copies Per Worker on the RLMultiProcess node to Fixed with this layout, so every run uses it without measuring. Undo puts the earlier settings back."
const ALREADY_FIXED_HINT := "The RLMultiProcess node already fixes both numbers: there is no layout for Auto to choose."


## The worker count `node` fixes; 0 when its workers are Auto or there is no node.
static func fixed_workers(node: Object) -> int:
	return int(node.get(RLProperties.WORKER_COUNT)) if node != null and node.get(RLProperties.WORKERS) == LayoutChoice.FIXED else 0


## The copies per worker `node` fixes; 0 when its copies are Auto or there is no node.
static func fixed_copies(node: Object) -> int:
	return int(node.get(RLProperties.COPY_COUNT)) if node != null and node.get(RLProperties.COPIES_PER_WORKER) == LayoutChoice.FIXED else 0


## True when `node` fixes both numbers, so nothing of its layout is measured.
static func is_fixed(node: Object) -> bool:
	return node != null and node.get(RLProperties.WORKERS) == LayoutChoice.FIXED \
			and node.get(RLProperties.COPIES_PER_WORKER) == LayoutChoice.FIXED


## Writes `workers` × `copies` into `node`: Workers Fixed with that Worker Count, Copies Per Worker Fixed with that Copy
## Count, as one step of the editor's undo history.
static func fix_layout(context: RLEditorContext, node: Object, workers: int, copies: int) -> void:
	PropertyEdit.set_values(context, node, {
		RLProperties.WORKER_COUNT: workers,
		RLProperties.WORKERS: LayoutChoice.FIXED,
		RLProperties.COPY_COUNT: copies,
		RLProperties.COPIES_PER_WORKER: LayoutChoice.FIXED,
	}, "Fix the layout at %d × %d" % [workers, copies])


## Why Fix this layout cannot write into `node` now (no node, or nothing left to fix); empty when it can.
static func fix_refusal(node: Object, no_node_reason: String) -> String:
	if node == null:
		return no_node_reason
	return ALREADY_FIXED_HINT if is_fixed(node) else ""
