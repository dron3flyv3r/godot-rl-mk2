@tool
extends Timer
## Runs some work once, a short while after the last request(): a burst of requests (each step of a dragged value, each
## change an edit sends) runs it once, when the burst is over. Requests while outside the tree are dropped. Preloaded,
## no class_name.


func _init(seconds: float, work: Callable) -> void:
	one_shot = true
	wait_time = seconds
	timeout.connect(work)


func request() -> void:
	if is_inside_tree():
		start()


func is_pending() -> bool:
	return not is_stopped()
