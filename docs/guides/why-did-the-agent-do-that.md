# Why did the agent do that?

Record your trained agent while it plays, then open the recording in a tool that shows what each decision was based on.

```text
Models > your model > Tools > Input attribution > Record…
```

![Input attribution on an agent with a camera: what the agent saw, beside it the same picture lit only where it mattered, an arrow for the action, and the steps of the episode below](images/why-did-the-agent-do-that-pictures.png)

This agent has to walk to the ball that has the color of the sign. The light is brightest on the yellow ball: covering it changes the
step most. The sign and the red ball are lit a little, so they counted too, but less.

**Steps:** [record it](#1-record-the-agent) · [pictures](#2-read-a-picture) · [numbers](#3-read-the-numbers) · [filters](#4-look-inside-the-network) · [what it cannot tell you](#what-it-cannot-tell-you)

## What you need

- A trained model that an agent in one of your scenes can play. See [Ship a model](ship-a-model.md) for how to get one.
- The .NET build of Godot and a built project, as for every tool.

## 1. Record the agent

Open the model on the **Models** page, or a run on the **Runs** page. Choose **Tools**, then **Input attribution**, then **Record…**:

![The Record dialog: Scene, Model, Stop after, the boxes Show the game's window and Slow it down so I can watch, and the size of the recording](images/why-did-the-agent-do-that-record.png)

The game plays the scene with this model and writes down what each agent saw, what it did and what it earned. Nothing trains. When it
is done, the tool opens by itself. **Stop and use it** ends it early and keeps what is there.

> [!NOTE]
> An agent with a camera needs the game's window. It opens in front of the editor. Click back and go on working, but do not minimize it.

A recording fits every model that sees and does the same, so one recording can explain several checkpoints of a run. Renaming a sensor
or an observation after the training changes nothing. The files are in the
`_recordings` folder of your runs folder. The menu beside **Record…** shows or deletes the chosen one.

## 2. Read a picture

Pick an episode, one attempt from start to end, and then a step under **Steps**. **What mattered** stays bright where the picture
decided the action.

- The number under each step says how much the action changes when the brightest spot is covered, in the action's own unit. A low number
  means that no single spot mattered much.
- Compare steps by that number, not by their brightness. Every picture is lit up to its own brightest spot, also where nothing mattered.
- **Show as: Heatmap** shows the amounts alone, without the picture. The few largest ones share the last color, so its end says **and more**.
- **Ended: Failure** leaves only the episodes that went wrong. Start there.

<details>
<summary><b>Read more:</b> how it is worked out</summary>

**Cover patches** hides one small square of the picture after the other behind the average picture of the recording, and measures how
much the action changes. **Picture method** can also be **Integrated gradients**, which gives each pixel its own part. It is sharper and
noisier.

</details>

## 3. Read the numbers

An agent that observes numbers gets a timeline. Each row is an observation, each column a step:

![Input attribution on an agent with numbers: a timeline with a row for each observation, the actions under it, a slider, the bars of one step and the shares over the whole recording](images/why-did-the-agent-do-that-numbers.png)

- **Blue** spoke for the action the agent took, **orange** against it. Grey made no difference.
- Drag the slider, or click a column, to see that step's values and bars.
- **Whole recording** says how much each observation counts on the whole. One at 0% made no difference in this recording: always
  the same, broken, or not needed. Pictures have a row too.
- **73% sure** is how likely the agent was to choose this action, among those the game allowed. **The only choice allowed** means that the
  game had forbidden all others, so nothing the agent saw decided it.
- **Rows: Each value** takes an observation apart, for example into its x and y.

For an action with values, such as a steering angle, the sides are **lower** and **higher**. When it has several values, they are a
**smaller** and a **larger change** of the whole action.

## 4. Look inside the network

**Filters** is for a network with image layers. A filter looks for one thing in the picture, and answers strongly where it finds it:

![The Filters tool: the answers of eight filters sorted by how much they are needed, and for the chosen one its answer, the places it answered most strongly and the action without it](images/why-did-the-agent-do-that-filters.png)

The filters the action needs most come first. The number is how much the action changes when that filter is switched off. Click one to see:

- **its answer** to the picture;
- **where it answered most strongly** in the whole recording. Here it is always the blue ball, so this filter finds blue. An answer below
  0 is as strong as one above it;
- **what the agent would do without it** at this step.

Many filters near 0 mean that a smaller layer may do. Change **Layer** to go deeper: later layers see larger parts of the picture.

## What it cannot tell you

- **It says what mattered, not whether it was right.** A light on the wrong ball is what you are looking for in a failure.
- **A light is wider than the thing it marks.** It is as wide as the square that is covered, a sixth of the picture's height, so what lies beside
  the important thing lights up too.
- **It compares with the average of the recording.** A value that is always the same shows as 0, even if the agent needs it.
  Record long enough to see different situations.
- **Things that work together share the credit.** When two observations say the same, one may get all of it.
- **Two methods can disagree.** Trust what both show, and test the rest: remove the observation and train again.
- **Another model's recording** is explained as what the chosen model would do in those situations. The page says so.
- **A memory is held fixed.** For a network that remembers, the page explains this step's observation, not the earlier ones.

## If something is not right

- **"No recording fits this model yet."** The recordings are of agents that see something of another size, or do something else. Record again with this model.
- **"This model has no image layers."** **Filters** needs a network with `Conv2D` layers. Use **Input attribution**.
- **"No agent in the scene has the observations and actions this model was trained with."** Choose the scene it was trained for.
- **"No agent made a decision with this model."** The game ended too early, or no agent has the behavior the model was trained for.
- **"This episode is too long to explain at once."** Only the steps around the chosen one are explained. Click a later step to move on.

**Next:** [Compare two models](compare-two-models.md) · [When it does not learn](when-it-does-not-learn.md) · [Observations](../systems/observations.md) · [Write a tool](write-a-tool.md)
of your own that reads a recording
