@tool
extends RefCounted
## An RLMultiProcess node as the editor reads it: its class and property names (repeated by
## GodotRL.MultiProcess.MultiProcessProperties), its Auto/Fixed choice (repeated by RLLayoutChoice), and the numbers it
## fixes. Kept in the editor folder, not beside the node, because the editor's launcher and Live page read it and
## training/ is left out of exports that have no .NET. Preloaded, no class_name.


class Properties:
	const CLASS := &"RLMultiProcess"
	const WORKERS := &"Workers"
	const WORKER_COUNT := &"WorkerCount"
	const COPIES_PER_WORKER := &"CopiesPerWorker"
	const COPY_COUNT := &"CopyCount"
	const SYNC := &"Sync"
	const PREVIEW_DURING_UPDATE := &"PreviewDuringUpdate"
	const POLICY_LAG := &"PolicyLag"


## The values of RLLayoutChoice.
enum LayoutChoice { AUTO, FIXED }


## The worker count `node` fixes; 0 when its workers are Auto or there is no node.
static func fixed_workers(node: Object) -> int:
	return int(node.get(Properties.WORKER_COUNT)) if node != null and node.get(Properties.WORKERS) == LayoutChoice.FIXED else 0


## The copies per worker `node` fixes; 0 when its copies are Auto or there is no node.
static func fixed_copies(node: Object) -> int:
	return int(node.get(Properties.COPY_COUNT)) if node != null and node.get(Properties.COPIES_PER_WORKER) == LayoutChoice.FIXED else 0
