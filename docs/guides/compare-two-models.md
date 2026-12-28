# Compare two models

Let two models play the same scene, then see what differs and whether it could be luck.

```text
Models > your model > Tools > Play results > Record…
```

![Play results with two models: sentences that say what differs, a dot with a line for each model under Success rate, Episode reward and Length, and bars for how often each action was used](images/compare-two-models-results.png)

**Steps:** [record both](#1-record-both) · [compare](#2-compare-them) · [look at one](#3-look-at-one-model) · [what it cannot tell you](#what-it-cannot-tell-you)

## What you need

- Two trained models that see and do the same, such as two runs of one scene.
- The .NET build of Godot and a built project, as for every tool.

## 1. Record both

Open the first model on the **Models** page, or its run on the **Runs** page. Choose **Tools**, then **Play results**, then **Record…**:

![The Record dialog with Stop after set to Episodes and 50 chosen](images/compare-two-models-record.png)

Set **Stop after** to **Episodes**, one attempt from start to end each, and keep 50. Then record the other model in the same way, in the
same scene.

> [!TIP]
> By steps works too, but a recording that stops in the middle leaves out the episodes that were still running. Those are mostly the long
> ones.

## 2. Compare them

Tick both recordings under **Recordings**. The page says what differs from the one under **Compared with**:

- **A sentence such as "Shorter episodes"** names a difference that is larger than luck explains.
- **"No difference that these episodes can show"** does not mean that the models are equal. Record more episodes to see a smaller difference.
- **The line around each dot** is where the true value most likely is. More episodes make it shorter. The lines of two models may overlap a
  little and the models still differ, so go by the sentence.

The page never says "better". Whether shorter episodes are good depends on your game.

Each model needs at least 20 episodes that ended. With fewer, the page says how many are missing.

## 3. Look at one model

Tick only one recording to see its episodes, the lowest reward first. Click one to see what it earned step by step, and compare how
often each action was used. An action the agent never uses is worth a look.

To count something of your own, such as jumps in an episode, [add it with one class](write-a-tool.md#add-your-own-types).

<details>
<summary><b>Read more:</b> how it is worked out</summary>

The success rate gets a Wilson interval, and a difference of two of them Newcombe's. Reward and length get a bootstrap of the mean: 10,000
draws from the episodes, always the same ones. With fewer than 10 episodes it would be too sure, so there is none. All are 95% intervals, and a difference is named when its interval leaves out 0.

</details>

## What it cannot tell you

- **About one in 20 comparisons of equal models still names a difference.** Every number of every model is a comparison. Record again
  before you trust a small one.
- **Another run may turn out differently.** This compares two files, not two settings. To compare settings, train several
  [seeds](../systems/academy-and-training.md#repeat-a-run) of each.
- **Agents that play against each other share their results.** When one wins, another loses, so the success rate stays near 50%, whoever
  plays. The page says so when it sees it.
- **Other scenes are other tasks.** The page warns when the recordings are of different scenes.

**Next:** [Why did the agent do that?](why-did-the-agent-do-that.md) · [Train faster](train-faster.md) · [Ship a model](ship-a-model.md)
