# GodotRL for researchers

These chapters are for you if you extend GodotRL or drive training from code: a new algorithm, layer, value kind,
training callback, Academy module, sync strategy, worker launcher or editor view, or a training run written in plain C#. They assume you know C# and
reinforcement learning. For the editor workflow, read the [game developer guide](../gamedev/README.md) first; its first
chapter is the game the examples here build on.

Read the overview first. It shows how the plugin is put together, how it finds what you add, and which chapter covers
each kind of extension. Then read the chapter for what you want to add, and finish with testing.

1. [Overview](01-overview.md): the parts of the plugin, the two API levels, how extensions are found, and every seam.
2. [Algorithms](02-algorithms.md): add an algorithm: its config, loss terms, knobs, optimizers and Inspector resource.
3. [Networks and layers](03-networks-and-layers.md): networks in C#, how they are traced, named and hashed, and the ops, layers and action heads they are built from.
4. [Observations and values](04-observations-and-values.md): value kinds, field schemas and C# sensors.
5. [Training loop](05-training-loop.md): sessions, trainers, callbacks, run sections and headless training.
6. [Curriculum and modules](06-curriculum-and-modules.md): Academy modules, lesson plans and curriculum controllers of your own.
7. [Multiple processes](07-multiple-processes.md): learner and workers, module placement, synced values, module channels,
   sync strategies, worker launchers, calibration, and a run in plain C#. Its lookup pages (the wire, calibration,
   evaluation, a run in plain C#) are in [Reference: multiple processes](multiple-processes-reference.md).
8. [Models and inference](08-models-and-inference.md): the model file, C# and GDScript inference, and golden checks between them.
9. [Extending the editor](09-extending-the-editor.md): every view base, an Overview card and a scene-check rule.
10. [Testing extensions](10-testing-extensions.md): conformance kits, real-path and allocation tests, staleness.
