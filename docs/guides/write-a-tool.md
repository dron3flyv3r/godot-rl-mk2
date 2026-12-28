# Write a tool

Add your own analysis or export to the **Tools** tab with one C# class. The page builds itself.

<!-- snippet: research_tools.first -->
```csharp
[RLTool("guide.last_reward", Name = "Last reward", Summary = "What the agent earned last")]
public sealed class LastReward : RLTool
{
    [Input] public required TrainingRun Training { get; init; }

    protected override Task Run(ToolRun run)
    {
        var reward = Training.Of(Std.Metrics.EpisodeReward);
        run.Show(new Text(reward.Count == 0 ? "No episode has ended yet." : $"{reward.Y[^1]:0.00} an episode"));
        return Task.CompletedTask;
    }
}
```
<!-- /snippet -->

Save it anywhere in your project and build. **Last reward** is now in the toolbox of every run, under **Other**.

**Steps:** [add options](#add-options) · [show a table and a chart](#show-a-table-and-a-chart) · [follow a live run](#follow-a-live-run) · [read a recorded game](#read-a-recorded-game) · [say when it cannot run](#say-when-it-cannot-run) · [write files](#write-files) · [show it on the Charts tab](#show-it-on-the-charts-tab) · [draw a page of your own](#draw-a-page-of-your-own) · [test it](#test-it)

## What you'll build

```text
BestMoments      the best parts of a run in a table; a click shows one as a chart, a button saves them
WeightPictures   each layer's weights as a picture; a click shows one large
SlowestEpisodes  what an agent did in a recorded game
TryInputs        a tool with its own page: move a slider for each input and watch the network
```

You need the .NET build of Godot and C#. To use the tools that are there, read
[Look into a run or a model](../systems/editor-and-debugging.md#look-into-a-run-or-a-model).

A **tool** is a class that turns its inputs and options into a result:

- **`[RLTool]`** gives it an id, a name and a summary. Your own ids have a dot in them, such as `lab.dead_units`.
- **`[Input]`** is what it works on. Its type decides: `TrainingRun` is a run with its charts, `ModelNetwork` a model with its
  layers and weights. `IReadOnlyList<TrainingRun>` takes several, and a nullable type is optional.
- **`Run`** computes and calls `run.Show(...)`. It runs again after every change, so there are no events to handle.

`Run` works in the background, and the editor stays usable. The class must be `public`.

## Add options

An `[Option]` is a setting the user changes. The page makes the control and keeps the value for next time:

<!-- snippet: research_tools.options -->
```csharp
[Option(Min = 1, Max = 500, Help = "Points of the reward chart in one moment.")] public int Length { get; set; } = 20;
[Option(Min = 0, Help = "0 is the best moment.")] public int Place { get; set; }
```
<!-- /snippet -->

Numbers, `bool`, enums and text work, and so do `LayerRef` (a layer of the model), `ActionRef` (one of its actions), `Metric` and
`OutputFolder`.

A choice between a few things reads well as buttons beside each other:

<!-- snippet: research_tools.buttons -->
```csharp
[Option(Look = OptionLook.Buttons)] public required LayerRef Layer { get; set; }
```
<!-- /snippet -->

An option that means nothing for some inputs is left out of the page in `Arrange`, which runs after `Prepare`:

<!-- snippet: research_tools.arrange -->
```csharp
protected override void Arrange(OptionForm form)
{
    if (Model.Layers.Count == 1) form.Hide(() => Layer);
}
```
<!-- /snippet -->

## Show a table and a chart

`Result.Column` puts results under each other, and `Result.Row` beside each other:

<!-- snippet: research_tools.run -->
```csharp
protected override Task Run(ToolRun run)
{
    var moments = Moments;
    run.Show(moments.Count == 0 ? new Text("The run is shorter than one moment.") : Result.Column(TableOf(moments), ChartOf(moments)));
    return Task.CompletedTask;
}
```
<!-- /snippet -->

Give a table its columns. **`Picks`** makes the rows clickable: here a click sets `Place`, and the tool runs again.

<!-- snippet: research_tools.table -->
```csharp
Table TableOf(IReadOnlyList<Moment> moments) =>
    new Table<int>([.. Enumerable.Range(0, moments.Count)],
            ("Place", place => place),
            ("From step", place => moments[place].FirstStep),
            ("Mean reward", place => moments[place].Reward))
        .Picks(() => Place, place => place);
```
<!-- /snippet -->

A `Card` has a title and a menu that copies the data as CSV or saves a picture:

<!-- snippet: research_tools.card -->
```csharp
Card ChartOf(IReadOnlyList<Moment> moments)
{
    int place = System.Math.Min(Place, moments.Count - 1);
    return new Card($"Moment {place}", new LineChart(moments[place].Points) { XLabel = "Steps" });
}
```
<!-- /snippet -->

### Show pictures

A picture is made of colours (`Picture.Colors`, such as what a camera saw) or of numbers, which get the colours of the editor's theme:

<!-- snippet: research_tools.picture -->
```csharp
Picture PictureOf(LayerRef layer)
{
    var weights = Model.Weights(layer)[0].Value;
    int rows = weights.SizeOf(0);
    return Picture.Values(rows, weights.Size / rows, weights.ToArray()) with { Scale = ColorScale.Diverging };
}
```
<!-- /snippet -->

A `PictureStrip` shows many small ones, and a click picks one, as in a table:

<!-- snippet: research_tools.strip -->
```csharp
PictureStrip Strip() =>
    new PictureStrip([.. Model.Layers.Select(layer => new PictureItem(PictureOf(layer), layer.Label))])
        .Picks(() => Layer, item => Model.Layers[item]);
```
<!-- /snippet -->

`Lit(mask)` keeps a picture bright only where a mask is high, `Heat(mask)` shows the mask itself, and `Outlined` and `Cut` point at a
patch of it.

### All results

| Result | Shows |
|---|---|
| `Text`, `Code` | a sentence, or text to copy |
| `Table` | rows that sort; `Picks` makes them clickable. A `TableCell` is a cell with a color, and a `Histogram` is drawn small in its cell |
| `LineChart`, `Histogram` | lines over steps, and how values are spread |
| `Bars` | a bar for each label. `Notes` adds a second text, and `Sides` puts zero in the middle |
| `BarGroups` | several bars for each label, to compare things, with a color for each |
| `BigNumber` | one number to read first, with a line about it |
| `Ranges` | a dot for each label on one axis, with a line for where the true value most likely is |
| `Shares` | parts of a whole in one bar |
| `Heatmap` | numbers as colours. `PicksColumn` adds a slider under it, and `Bands` names runs of columns |
| `PictureView`, `PictureStrip` | one picture, or many small ones in a row or a grid; `Picks` |
| `Choices` | a row of buttons with a note, such as episodes and how they ended; `Picks` |
| `Arrows` | directions from one middle, such as an action of two values |
| `Files` | what an action wrote |
| `Card`, `Column`, `Row`, `Pages` | other results: with a title, under or beside each other, or one at a time. `Shares` says how wide each part of a row is |

> [!NOTE]
> A long `Run` should call `run.Report(0.5, "Half way")` to show progress, and pass `run.Cancellation` on or check it often.
> **Cancel**, a changed option and every build ask it to stop.

<details>
<summary><b>Read more:</b> work that is slow and does not depend on the options</summary>

Override `Prepare(ToolRun run)` and keep what it computes in fields. It runs once for a set of inputs, before `Run`. The options are
not set yet there. When the inputs change, the tool gets a new object, so your fields are never out of date.

</details>

## Follow a live run

With `Follow`, the tool runs again while the run trains, at most every few seconds:

<!-- snippet: research_tools.follow -->
```csharp
[Input(Follow = true)] public required TrainingRun Training { get; init; }
```
<!-- /snippet -->

## Read a recorded game

A `Recording` is what agents saw, did and earned while a game played. The page has a **Record…** button for a tool that needs one:

<!-- snippet: research_tools.recording -->
```csharp
[RLTool("guide.slowest_episodes", Name = "Slowest episodes", Summary = "Which attempts took longest", Group = typeof(Inspect))]
public sealed class SlowestEpisodes : RLTool
{
    [Input] public required Recording Recording { get; init; }

    protected override Task Run(ToolRun run)
    {
        run.Show(new Table<RecordedEpisode>([.. Recording.Episodes.OrderByDescending(episode => episode.Steps.Count)],
            ("Episode", episode => episode.Number), ("Steps", episode => episode.Steps.Count), ("Ended", episode => $"{episode.Ending}")));
        return Task.CompletedTask;
    }
}
```
<!-- /snippet -->

`Recording.Values(step, input)` gives what the agent observed, and `Model.Pass(Recording.Rows(steps))` what a model answers to it.
Add `[Input] public required ModelNetwork Model` for that: only recordings that fit the model are offered.
`Recording.ReadBy(Model)` is the same recording with the model's names, for a model whose observations were renamed since.

For a **picture** the agent saw, take an input of `Recording.Observations.Inputs` for which `ObservationKinds.IsPicture(input)` is true. Its
height and width are in `Recording.Observations.ShapeOf(input)`, and `Picture.Colors(height, width, Recording.Values(step, input))` is what
you show in a `PictureView`.

A tool that needs a certain layer says so on the input, `[Input, WithLayers("This model has no image layers.", typeof(Conv2DLayer))]`.
Other models are not offered, and the toolbox shows your reason.

A tool that compares takes several, as `[Input] public required IReadOnlyList<Recording> Recordings`. Its page starts with all of them. Write
`[Input(StartsWith = 1)]` to start with the newest one.

## Say when it cannot run

A missing input is handled for you: the tool is grey and says what it needs. For anything else, override `Check`:

<!-- snippet: research_tools.check -->
```csharp
protected override Availability Check() =>
    Training.Has(Std.Metrics.EpisodeReward) ? Availability.Ready : Availability.No("No episode of this run has ended yet.");
```
<!-- /snippet -->

## Write files

`Run` only looks. Whatever changes something belongs in a **`[ToolAction]`**, which becomes a button:

<!-- snippet: research_tools.folder -->
```csharp
[Option] public OutputFolder Folder { get; set; } = new("exports/best_moments");
```
<!-- /snippet -->

<!-- snippet: research_tools.action -->
```csharp
[ToolAction("Save as CSV")]
public Task Save(ToolRun run)
{
    using var files = run.Write(Folder);
    files.Text("moments.csv", AsCsv(Moments), "One line for each moment, the best first");
    run.Show(files.Finish());
    return Task.CompletedTask;
}
```
<!-- /snippet -->

The files appear together when `Finish()` is called. If the action fails or is cancelled, the folder stays as it was. A folder that
holds files the tool did not write is refused.

## Show it on the Charts tab

Add `[RunChart]`, and **Chart > Chart of a tool…** offers it:

<!-- snippet: research_tools.chart -->
```csharp
[RLTool("guide.best_moments", Name = "Best moments", Summary = "When the agent earned the most", Group = typeof(Inspect)), RunChart]
public sealed class BestMoments : RLTool
```
<!-- /snippet -->

Its inputs then come from the runs shown in the charts. `Group` is the heading in the toolbox: `Inspect`, `Explain`, `Compare`,
`Export`, or [your own](#add-your-own-types).

## Draw a page of your own

Most tools need no page. When sliders or a layout of your own help, keep the tool as it is and add a view.
This tool's option is `Hidden`, because its view sets it:

<!-- snippet: research_tools.page_tool -->
```csharp
[RLTool("guide.try_inputs", Name = "Try inputs", Summary = "Move the inputs, watch the network", Group = typeof(Explain))]
public sealed class TryInputs : RLTool
{
    [Input] public required ModelNetwork Model { get; init; }
    [Option(Hidden = true)] public float[] Inputs { get; set; } = [];

    protected override Task Run(ToolRun run)
    {
        float[] row = InputsFor(Model, Inputs);
        float[] outputs = Model.Parameters(Tensor.From(row, 1, row.Length)).ToArray();
        run.Show(new Bars([.. outputs.Select((_, i) => $"Output {i + 1}")], outputs));
        return Task.CompletedTask;
    }
```
<!-- /snippet -->

The view derives from `RLToolView<TryInputs>`, and that is what connects them. It returns any Godot controls:

<!-- snippet: research_tools.view -->
```csharp
ResultSlot? _answer;

public override Control Build(ToolPage<TryInputs> page)
{
    float[] row = TryInputs.InputsFor(page.Get(tool => tool.Model), page.Get(tool => tool.Inputs));
    var column = new VBoxContainer();
    for (int i = 0; i < row.Length; i++) column.AddChild(SliderFor(page, row, i));
    _answer = page.Slot();
    column.AddChild(_answer.Control);
    return column;
}

public override void Update(Result result) => _answer?.Show(result);
```
<!-- /snippet -->

`page.Set` changes an option, and the tool runs again:

<!-- snippet: research_tools.slider -->
```csharp
static HSlider SliderFor(ToolPage<TryInputs> page, float[] row, int input)
{
    var slider = new HSlider { MinValue = -1, MaxValue = 1, Step = 0.01, Value = row[input] };
    slider.ValueChanged += value =>
    {
        row[input] = (float)value;
        page.Set(tool => tool.Inputs, row.ToArray());
    };
    return slider;
}
```
<!-- /snippet -->

- **`page.Slot()`** is a place for a result, drawn as on a normal page.
- **`page.Options()`** gives the normal option controls, and **`page.Press(...)`** presses a button of the tool.
- The title, the progress, **Cancel** and errors stay around your page.

If the view stops with an error, the page says so with the file and line, and shows the normal page.

> [!WARNING]
> Godot unloads all C# after every build. Your view is closed for you before that, and opens again after it. But a handler on a
> static .NET event, a `System.Timers.Timer` or a thread of your own stays alive and blocks every build until you restart the
> editor. Do not use them in a view, or let go of them with `AssemblyUnload.Subscribe` or `AssemblyUnload.Run`.

## Add your own types

Each is one public class that nothing registers. A heading of the toolbox:

<!-- snippet: research_tools.group -->
```csharp
public sealed class Seeds : ToolGroup
{
    public override string Id => "lab.seeds";
    public override string Label => "Seeds";
}
```
<!-- /snippet -->

**A result**, and how it looks on any tool's page:

<!-- snippet: research_tools.result -->
```csharp
public sealed record RaceTrack(IReadOnlyList<RaceLane> Lanes) : Result;
```
<!-- /snippet -->

<!-- snippet: research_tools.result_view -->
```csharp
public sealed class RaceTrackView : RLResultView<RaceTrack>
{
    public override Control Build(RaceTrack result)
    {
        var lanes = new VBoxContainer();
        foreach (var lane in result.Lanes) lanes.AddChild(new RaceLaneBar(lane, LongestOf(result)));
        return lanes;
    }
```
<!-- /snippet -->

**An option type** with a list of choices:

<!-- snippet: research_tools.option_kind -->
```csharp
public sealed class RewardGoalOption : ChoiceOptionKind<RewardGoal>
{
    public override string Id => "lab.reward_goal";

    protected override IEnumerable<RewardGoal> Choices(ToolOptionContext context) => [new(50), new(75), new(90)];
    protected override string KeyOf(RewardGoal value) => value.Percent.ToString(CultureInfo.InvariantCulture);
    protected override string LabelOf(RewardGoal value) => $"{value.Percent}% of the best";
}
```
<!-- /snippet -->

**An input type** derives from `ToolInputKind<SeededRun>`. It says what there is to choose, and why there may be nothing:

<!-- snippet: research_tools.input_candidates -->
```csharp
public override IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject) =>
    [.. RunsOf(subject).Where(run => SeedOf(run) is not null).Select(run => new ToolCandidate(run, $"Seed {SeedOf(run)}"))];

public override string NoneReason(ToolSubject subject) => "None of these runs has a seed.";
```
<!-- /snippet -->

It loads the chosen one. Its `Stamp` changes when the file does, so the tool knows when to load again:

<!-- snippet: research_tools.input_load -->
```csharp
public override SeededRun Load(ToolCandidate candidate, ToolLoadContext context) =>
    new(SeedOf(candidate.Key) ?? 0, TrainingRun.Load(candidate.Key, context.Diagnostics));
```
<!-- /snippet -->

**A way to explain an action** is offered by **Input attribution** and by any tool with an `AttributionMethod` option. This one hides one
value after the other and sees how much the action changes:

<!-- snippet: research_tools.method -->
```csharp
public sealed class HideOneValue : AttributionMethod
{
    public override string Id => "guide.hide_one";
    public override string Label => "Hide one value";
    public override bool Fits(ObservationKey input) => input == ObservationKey.Vector;

    public override float[] Explain(AttributionRequest request)
    {
        var hidden = OneHiddenInEachRow(request);
        return request.Output.Changes(request.Run(hidden), request.Run(request.Observation));
    }

    /// <summary>The observation once for each value, with that value as it usually is.</summary>
    static Tensor OneHiddenInEachRow(AttributionRequest request)
    {
        float[] seen = request.Observation.ToArray(), usual = request.Baseline.ToArray();
        var (first, count) = (request.Range.Start, request.Range.Count);
        var rows = new float[count * seen.Length];
        for (int i = 0; i < count; i++)
        {
            seen.CopyTo(rows, i * seen.Length);
            rows[i * seen.Length + first + i] = usual[first + i];
        }
        return Tensor.From(rows, count, seen.Length);
    }
}
```
<!-- /snippet -->

- **`request.Observation`** is what the agent saw, one row with all its observations.
- **`request.Baseline`** is the same row for a usual moment: the average of the recording. Compare with it.
- **`request.Range`** says where the input you are asked about lies in that row.
- **Return one number for each value of the input**, `request.Range.Count` in all. Above 0 is for the action, below 0 against it.

The page stops and names your method when it returns too few numbers, too many, or one that is not finite.

**Something to compare** in **Play results**. This one counts the jumps in an episode of a runner game:

<!-- snippet: research_tools.measure -->
```csharp
public sealed class Jumps : MeanPlayMeasure
{
    const float Jump = 2f;

    public override string Id => "guide.jumps";
    public override string Label => "Jumps";
    public override string Unit => "per episode";
    public override string More => "More jumps";
    public override string Less => "Fewer jumps";

    public override bool IsGiven(IReadOnlyList<PlayedEpisodes> all) => all.All(played => played.Recording.Scene == "res://runner/play.tscn");
    public override float ValueOf(RecordedEpisode episode) => episode.Steps.Count(step => step.Action[0] == Jump);
}
```
<!-- /snippet -->

`IsGiven` leaves it off the page for other games. For the share of episodes in which something happened, derive from `SharePlayMeasure`.
The page works out how sure the number is.

**Something to look for** in what the agent sees, for **Observations**:

<!-- snippet: research_tools.observation_check -->
```csharp
public sealed class FullTankCheck : ObservationCheck<ObservedNumber>
{
    public override string Id => "guide.full_tank";
    public override string Label => "Tank stays full";

    public override ObservationLevel? Find(ObservedNumber observed) =>
        observed.Observation == "fuel" && observed.ShareOfRange < 0.5f ? ObservationLevel.Note : null;

    public override string Describe(IReadOnlyList<ObservedNumber> found) =>
        "The tank never got half empty, so the agent has not learned when to refuel. Start some episodes with little fuel.";
}
```
<!-- /snippet -->

Use `ObservationCheck<ObservedPicture>` for pictures.

An input that a user can have made, as **Record…** makes a recording, has a maker in the editor. See
[Extend the editor](extend-the-editor.md).

## Test it

A tool runs without the editor. Open it in a C# test as the page does:

<!-- snippet: research_tools.test -->
```csharp
[Fact]
public async Task TheBestMomentComesFirst()
{
    var tool = Catalog<RLToolKind>.All.Single(kind => kind.ToolType == typeof(BestMoments));
    using var page = new ToolSession(tool, new ToolSubject(RunFolder: Run));
    await page.WhenIdle();
    var table = (Table)((Column)page.State.Result!).Items[0];
    Assert.True((float)table.Cell(0, 2) >= (float)table.Cell(1, 2));
}
```
<!-- /snippet -->

## What you see

Build, open a run on the **Runs** page and choose the **Tools** tab. **Best moments** is under **Inspect**, marked **project**. Click a
row, and the chart below shows that moment. Change **Length**, and the table is made again.

Edit the tool and build with the page open: it comes back with your options and the new code.

If something is not right:

- **The tool is not in the list.** Build first, and look for a build error. The problems above the toolbox name a class that is not
  `public` or has a wrong `[Input]` or `[Option]`.
- **"The tool stopped with an error".** The page names the file and line, and **Open** goes there.
- **A button of my view does nothing.** An error in a signal handler goes to Godot's **Output**.
- **A code such as `tool.no_input_kind`** is explained in [Diagnostic codes](../reference/diagnostic-codes.md).

<details>
<summary><b>The complete tool:</b> <code>BestMoments.cs</code></summary>

<!-- snippet: research_tools.whole_tool -->
```csharp
[RLTool("guide.best_moments", Name = "Best moments", Summary = "When the agent earned the most", Group = typeof(Inspect)), RunChart]
public sealed class BestMoments : RLTool
{
    [Input(Follow = true)] public required TrainingRun Training { get; init; }
    [Option(Min = 1, Max = 500, Help = "Points of the reward chart in one moment.")] public int Length { get; set; } = 20;
    [Option(Min = 0, Help = "0 is the best moment.")] public int Place { get; set; }
    [Option] public OutputFolder Folder { get; set; } = new("exports/best_moments");

    IReadOnlyList<Moment> Moments => Moment.BestOf(Training.Of(Std.Metrics.EpisodeReward), Length);

    protected override Availability Check() =>
        Training.Has(Std.Metrics.EpisodeReward) ? Availability.Ready : Availability.No("No episode of this run has ended yet.");

    protected override Task Run(ToolRun run)
    {
        var moments = Moments;
        run.Show(moments.Count == 0 ? new Text("The run is shorter than one moment.") : Result.Column(TableOf(moments), ChartOf(moments)));
        return Task.CompletedTask;
    }

    Table TableOf(IReadOnlyList<Moment> moments) =>
        new Table<int>([.. Enumerable.Range(0, moments.Count)],
                ("Place", place => place),
                ("From step", place => moments[place].FirstStep),
                ("Mean reward", place => moments[place].Reward))
            .Picks(() => Place, place => place);

    Card ChartOf(IReadOnlyList<Moment> moments)
    {
        int place = System.Math.Min(Place, moments.Count - 1);
        return new Card($"Moment {place}", new LineChart(moments[place].Points) { XLabel = "Steps" });
    }

    [ToolAction("Save as CSV")]
    public Task Save(ToolRun run)
    {
        using var files = run.Write(Folder);
        files.Text("moments.csv", AsCsv(Moments), "One line for each moment, the best first");
        run.Show(files.Finish());
        return Task.CompletedTask;
    }

    static string AsCsv(IReadOnlyList<Moment> moments)
    {
        var text = new StringBuilder("first_step,mean_reward\n");
        foreach (var moment in moments) text.Append(CultureInfo.InvariantCulture, $"{moment.FirstStep},{moment.Reward}\n");
        return text.ToString();
    }
}
```
<!-- /snippet -->

</details>

**Next:** [Extend the editor](extend-the-editor.md) with cards and tabs · [Write a layer](write-a-layer.md) ·
[Test an extension](test-an-extension.md)
