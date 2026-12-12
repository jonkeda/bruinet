# Narrated Recordings

What to put in a video, and which kind: [Writing A Video](writing-a-video.md).

Record a scenario, or a whole video script of scenarios, on video with a voice-over that says
what is happening. The scenarios run as the gate runs them (AD-024); the app is recorded while
they run, each spoken line plays while its step runs, and each action is held long enough to be
seen ([Pacing](#pacing)), so the voice and the app stay in step. Each tap, swipe and key the test makes is marked on the video ([Touch Marks](#touch-marks)).
Record from Visual Studio, VS Code, Presenter, an AI agent (MCP) or `dotnet test`.

## You Need

- **ffmpeg**, on `PATH` or named by `BRUINET_FFMPEG`: it encodes the video, lays in the voice and
  joins the scenes. Windows: `winget install Gyan.FFmpeg.Essentials`, then a new terminal. Record
  checks for it first and says so when it is missing.
- **A voice**: a Windows voice (Settings, Time and language, Speech), or a cloud voice
  ([Cloud Voice](#cloud-voice)). Without one, lines are timed from their words and shown as
  captions only.
- A suite whose test class uses `[BddScenarioTheory]`, so scenarios run by their address.

## A Video Script

`*.video.md` beside the feature files (copied to the output with them:
`<None Update="Features\**\*.video.md" CopyToOutputDirectory="PreserveNewest" />`):

```markdown
# Video: How the Todo app works

| Field | Value |
| --- | --- |
| Voice | Microsoft Zira |
| Beat | 600 |
| Pause | 700 |

## Scene: Opening the app

Scenario: Features/TOD.01-see-my-todos.feature.md#TOD.01.1-Opening-the-app-shows-the-list-a-loading-state-shows-first-then-the-content

This is Todo: a small app to keep track of what you have to do.

| Step | Say |
| --- | --- |
| Given I am on the Todo List page | The app opens on your list. |
| When I tap Sync | You tap Sync to fetch it. |

That was the list.
```

| Part | Means |
| --- | --- |
| `# Video:` | the video's title |
| `Voice`, `Beat` | the voice by (part of) its name (`azure:coral` for Azure OpenAI, `azure-speech-service:en-GB-Emily:MAI-Voice-2.1` for Azure Speech), and the wait after each step in ms; the settings when left out |
| `Pause`, `Say` | the least time an action takes in ms (0 to 5000), and `while` (the default) or `before`: when a step's line is said ([Pacing](#pacing)) |
| `Focus` | `on`: the picture dims round the control each action is on ([The Look](#the-look)) |
| `Blur` | areas that are blurred in every recorded scene, as `x,y,width,height` in the video's pixels, several separated by `;` |
| `Fade` | the milliseconds each scene fades in from and out to black (0 to 2000) |
| `Join`, `Zoom`, `Counter` | `fade`: each part fades into the next; `on`: the picture comes closer round what an action is on; `on`: a recorded scene shows which step it is at ([The Look](#the-look)) |
| `Hide` | steps left out of every scene that runs them, separated by `;` ([For Many Steps At Once](#for-many-steps-at-once)) |
| `Length` | the most the video may last, as `2:00` or `120`: the check warns when its parts add up to more (`VID070`), and when its lines have more words than it leaves time for (`VID071`, [The Brief](#the-brief)) |
| `ImageStyle` | the style of every picture the script has an image model make, added to each `Generate` ([Pictures An Image Model Makes](#pictures-an-image-model-makes)) |
| `Music`, `MusicVolume` | a sound file beside the script, played under the voice, and its loudness as a percentage (12 when left out) |
| `Avatar`, `AvatarPlace`, `AvatarSize` | a presenter who says the lines: `on`, a name (`bruin`, `emma`, `finn`, or a folder of your own), or `off`; its corner, or `auto`; its height as a percentage of the video's ([The Avatar](#the-avatar)) |
| `Outputs` | files made beside the video: `vtt`, `thumbnail`, `webm`, `gif`, `captions`, `upright`, `chapters` |
| `Card`, `Series`, `Number`, `Next` | `on`: the video opens on a card of its title, with `Series` and `Number` under it; `Next`: it ends on a card of what to watch next ([The Look](#the-look)) |
| `Failures` | `stop`: a failed scene stops the video from being made; `show` (the default): it is in the video as recorded |
| `Typing` | the milliseconds a typed character takes (0 to 500); left out or 0, a field's text is set at once ([Pacing](#pacing)) |
| `Instructions` | how a cloud voice says the lines: its tone, or for Azure Speech a style name (`narrator`); the settings when left out |
| `Touches`, `TouchColor` | the touch marks: `on` (the default), `off`, `outline-only` or `pointer` (a mouse pointer, for a desktop app), and their colour as `#RRGGBB`; the settings, then Exact red `#E8111E`, when left out ([Touch Marks](#touch-marks)) |
| `## Scene:` | a chapter; one scenario, run and recorded |
| `Avatar:` in a scene | where the avatar stands in that scene: `off`, or a corner ([Where it stands](#where-it-stands)) |
| `Note:` in a scene | a callout next to the control a step acts on: `Note: When I tap Save \| the old app's answer` ([The Look](#the-look)) |
| `Beside:` in a scene | a file shown in a pane beside the scene's picture, as it is at each step: `Beside: proxy/routes.md` ([A File Beside A Scene](#a-file-beside-a-scene)); an `.svg` is a drawing whose parts change at the steps ([A Drawing Beside A Scene](#a-drawing-beside-a-scene)) |
| `Compare:` in a scene | the scene on two apps in one picture, with the two labels: `Compare: The old app, The new app`. The second recording is given to the stitch, never named here ([One Scene On Two Apps In A Script](#one-scene-on-two-apps-in-a-script)) |
| `Stacked:` in a scene | `yes`: the second app of a `Compare:` below the first, each the picture's whole width; for a wide, low `Crop:` |
| `Crop:` in a scene | the part of the recorded picture that is shown, as left, top, width and height in percent: `Crop: 0% 24% 100% 76%`. It is fitted as the whole picture would be, and the marks and a zoom follow it. With `Beside:` the part is cut before the pane is laid beside it ([One Scene On Two Apps In A Script](#one-scene-on-two-apps-in-a-script)) |
| `Tail:` in a scene | the seconds its last picture stands after its end (`Tail: 1.5`, up to 10): made at the stitch, and every later part moves with it |
| `Seen:`, `Claim:` in a scene | what the viewer sees, in a sentence, and the numbers of the brief's claims the scene shows: `Claim: 7`. For the scene's page ([The Storyboard and a Page Per Shot](#the-storyboard-and-a-page-per-shot)) and the brief's check; they change nothing in the video. Before the scene's table, as every field: after it the voice would say them, which is an error |
| `Without:` in a scene | the ids of the parts of the drawing beside the scene that are not in this scene: `Without: new1, tick1` ([Parts That Are Not In This Shot](#parts-that-are-not-in-this-shot)) |
| `Speed:`, `Hide:` in a scene | the speed of every step without its own, and `Hide: Background` ([For Many Steps At Once](#for-many-steps-at-once)) |
| `Label:` in a scene | a lower third: a line along the bottom of the scene while it plays, such as who is at work ([The Look](#the-look)) |
| `Scenario:` | the scenario's address: its file relative to the suite's config, `#`, its name with every run of other characters as one `-` (the `BddScenario` trait) |
| paragraph before the table | said before the first step |
| `Show` | an optional column, beside or without `Speed`: what the parts of the drawing beside the scene do at the step (`request, old dim, request to tape`) ([A Drawing Beside A Scene](#a-drawing-beside-a-scene)) |
| `Speed` | an optional third column: a step's wait played faster (`8x`, up to 64), a quick step slower (`0.5x`, down to 0.25), left out (`cut`), or the whole step left out (`hide`) in the made video ([Speed And Cuts](#speed-and-cuts)) |
| `Step`, `Say` | said as that step runs (or before it, with `Say \| before`); the step as the scenario writes it, keyword included (a `## Step:` call by its call line). A step with no row runs silently |
| paragraph after the table | said after the last step |

The preview shows the script as it will play: every step of each scene, with its line or
*silent*. It is checked like a feature file: an address or a `Say` row that finds nothing is an
error (`VID011`-`VID013`), a row out of step order a warning (`VID014`); markup in a line has its own
codes ([Markup In A Line](#markup-in-a-line)).

## Slides

A `## Slide:` section is a picture with a voice-over, between the scenes: a title card, a few
lines, a screenshot, a table or a row of numbers. Slides and scenes are numbered together in the
order of the script, and a slide is a chapter of the video like a scene (AD-047).

```markdown
## Slide: Statuses

| Field | Value |
| --- | --- |
| Layout | Table |
| Subtitle | What Next does |

| Status | Next tap |
| --- | --- |
| Open | In progress |
| Done | Open |

A todo moves through three statuses.
```

| Field | Means |
| --- | --- |
| `Layout` | `Title`, `Text`, `Image`, `Table`, `Numbers`, `Split`, `File`, `Terminal`, `Diagram`, `Statement`, `Practice`, `Question` or `Html`; required (`VID040`) |
| `Subtitle` | a line under the title |
| `Image` | a picture (PNG, JPEG, SVG), relative to the script; it must be there (`VID042`) |
| `Pictures` | for `Image`, in place of `Image`: pictures one after the other, each at its words ([Pictures One After The Other](#pictures-one-after-the-other)) |
| `Still` | for `Image` and `Split`, in place of `Image`: the title of a scene of the script, whose last recorded picture the slide shows ([The Last Picture Of A Scene](#the-last-picture-of-a-scene)) |
| `Spot` | for `Image` and `Split`: boxes on the picture, each at its words ([The Picture As A Part, And A Place On It](#the-picture-as-a-part-and-a-place-on-it)) |
| `Caption` | a line under the picture or the table |
| `Data` | a JSON file a test writes during the run; read when the video is made ([below](#data-slides)) |
| `Hold` | the seconds the slide shows; never shorter than its line |
| `Motion` | `on`: the slide's parts come in one after the other ([Slides That Move](#slides-that-move)) |
| `Page` | for `Layout \| Html`: a page of the suite's own, relative to the script |
| `Source` | a file of the repository the slide shows as it is: for `Table` the first table in it, for `File` its lines ([Slides From A File](#slides-from-a-file)) |
| `Section` | with `Source`: only what is under the heading of that name |
| `Lines` | with `Source` or `Output`: only these lines, as `3-12` or `7` |
| `Mark` | what stays bright while the rest is dimmed: `row "password"`, `column "Left out"`, both with a comma between, `line 14`, `lines 3-5` or `text "words"` |
| `Output` | for `Layout \| Terminal`: a text file a step of the run writes, with a command and what it printed |
| `Run` | for `Layout \| Terminal`: a command run for real when the video is made, in the script's folder; the slide shows what it wrote, as it came |
| `In` | with `Run`: the folder the command runs in, relative to the script; the script's folder when left out |
| `Right`, `RightLines`, `RightMark` | for `Layout \| File`: a second file beside the `Source`, its lines and its mark ([Slides From A File](#slides-from-a-file)) |
| `Pair` | with `Right`: lines of the `Source` and the lines of the `Right` file they match, as `18 = 16; 3-5 = 7-9`: a line is drawn between each pair |
| `Before` | for `Layout \| Change`: what the `Source` was, a git revision (`HEAD~1`, a commit) or another file |
| `Kind` | for `Layout \| Chart`: `bar` (the default) or `line` |
| `Build` | for `Diagram` and `Html`, and `Image` or `Split` with an SVG: the ids of the picture's parts in the order they come in, each when the line says it ([Slides That Move](#slides-that-move)). On an `Image` or `Split` slide with any other picture: `picture`, the picture itself |
| `Without` | for a slide with a drawing: the ids of the parts that are not in this slide, with a comma between ([Parts That Are Not In This Shot](#parts-that-are-not-in-this-shot)) |
| `After`, `Wipe` | for `Image` and `Split`: a second picture that wipes the first away, and the words of the line at which it does ([Before And After](#before-and-after)) |
| `Tick` | `on`: a soft tick as each part comes in ([Ticks](#ticks)) |
| `Seen`, `Claim` | what the viewer sees, in a sentence, and the numbers of the brief's claims the slide shows (`4, 5`). For the slide's page ([The Storyboard and a Page Per Shot](#the-storyboard-and-a-page-per-shot)) and the brief's check; they change nothing in the video |
| `Answer` | for `Layout \| Question`: the answer, shown after time to think ([Practice And Questions](#practice-and-questions)) |
| `Generate`, `From` | for `Image` and `Split` with no `Image`: what a picture an image model makes shows, and a picture it is made from ([Pictures An Image Model Makes](#pictures-an-image-model-makes)) |

The body: `- ` lines are the slide's lines; the first table after the fields is its table (for
`Numbers`, a `Label | Value` table, a row per number); any other paragraph is said.

| Layout | Needs (`VID041`) | Holds at most (`VID043`) |
| --- | --- | --- |
| `Title` | nothing more | |
| `Text` | lines | 5 lines |
| `Image` | `Image`, `Pictures`, `Still` or `Generate` | |
| `Table` | a table or `Data` | 10 rows and 5 columns |
| `Numbers` | a table or `Data` | 4 numbers |
| `Split` | lines and `Image`, `Still` or `Generate` | 5 lines |
| `File` | `Source` | 18 lines |
| `Terminal` | `Output` or `Run` | 14 lines of output |
| `Diagram` | an SVG `Image`, or a Mermaid source (`.mmd`) | |
| `Chart` | a table or `Data` | 12 values |
| `Change` | `Source` and `Before` | 18 lines |
| `Statement` | nothing more: the title is the sentence | 15 words, a warning |
| `Practice` | lines: the steps | 5 lines |
| `Question` | lines: the choices, and `Answer` | 5 lines |

A `Table` slide with a `Source` holds 8 columns; its letters get smaller from the sixth. A table taller than the slide, its
cells wrapped, is drawn smaller until it fits, measured in the page as it is drawn, and not below 22 pixels, the
letters a phone reads; a table that does not fit even then is cut and warns with how many of its rows are seen. The
warning comes from the renderer (`ISlideRenderer.RenderLeftOutAsync`, `IFrameRenderer.RenderLeftOutAsync`), from
what the page leaves in `window.bruinetLeftOut`.

A slide lasts half a second, its line and the beat; with `Hold`, the longer of `Hold` and its line.
Without a line it shows for `Hold`, or 3 seconds. Its line is said in the script's voice and has a
clip like any other ([Voice clips](#voice-clips)).

The slide is a page of HTML (one template per layout, every value encoded) that Chromium draws at
1920×1080 through Playwright; ffmpeg holds the picture as the slide's scene. A suite changes the
look with a `slides.css` beside the script (or the reel): it is added after Bruinet's stylesheet,
so it overrides what it names. Its variables are the quick way: `--slide-background`,
`--slide-foreground`, `--slide-muted`, `--slide-accent`, `--slide-panel` and `--slide-font` in `:root`.

Drawing needs `Bruinet.Html.Playwright` loaded in the run and Playwright's Chromium installed
(`pwsh bin/Debug/net10.0/playwright.ps1 install chromium`). A suite references the project or
package; a recording of a script with slides and no drawer stops with how to get one.

### Slides That Move

`Motion | on` brings a slide's parts in one after the other: the title, then each line, row or number. Any
layout takes it; nothing else about the slide changes.

`Layout | Html` with `Page | intro.html` takes a page of the suite's own, with whatever it animates. The page
finds what the slide says as `window.bruinetSlide` (`title`, `subtitle`, `caption`, `lines`), and what it
links to is found beside it.

A slide that moves is not filmed while it plays. It is drawn frame by frame, 30 a second, and before each
picture every animation of the page is set to that picture's time (and the page's `window.bruinetFrame(seconds)`
is called when it has one). So a slide moves the same on any machine, however long a picture takes to draw, and
its video is a fraction of a minute of drawing. It needs `Bruinet.Html.Playwright` and its Chromium, as slides
do; without them a moving slide is drawn still, with a warning.

### Parts On The Words

`Build` brings a picture's parts in when the voice names them, not on a clock of their own. On a `Diagram`
slide the `Image` is an SVG drawn into the page, so its parts are found by their `id`:

```markdown
## Slide: The machine

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | machine.svg |
| Build | browser, proxy "the proxy", old "old app", new "new one" |

The browser asks the proxy, which sends it to the old app or to the new one.
```

Each id comes in when the line reaches its words: the id itself, with `-` and `_` as spaces, or the words quoted
after it. A voice that tells when it says each word gives the moment: the Windows voices do, and an Azure Speech neural
or HD voice, and write it beside the clip (`<clip>.wav.words.json`). An Azure Speech MAI voice does not tell. For any other voice the moment is the words' share of the line's length, which is
close; a part whose words
are not said comes in between the parts around it, with a warning (`VID045`). An id the SVG does not have, or a
`Build` on another layout, is an error.

The `Image` of a `Diagram` may be a Mermaid source in place of an SVG: a file whose name ends in `.mmd`. Mermaid
(11.17.2, MIT, in `src/Bruinet.Narrator/Slides/` with its licence) draws it in the slide's page, in the slide's colours
and letters, and is used only when its SHA-256 is the one Bruinet records. Its parts take the ids of the source:

```text
flowchart LR
  browser[The browser] --> proxy[The proxy]
  proxy --> old[Web Forms]
  proxy --> new[Blazor]
  subgraph apps [Two apps]
    old
    new
  end
```

With `Image | machine.mmd` the same `Build` as above brings in the nodes `browser`, `proxy`, `old` and `new`, and a
subgraph by its id (`apps`). A line between two nodes comes in with the later of them, unless `Build` names it
itself (`L_proxy_old_0`, as Mermaid names it). The check finds an id outside the labels and comments of the source, so
a word of a label is not taken for one. What Mermaid cannot draw is written on the slide in place of the drawing. On an `Html` page of the suite's own the same ids are its elements', and the
page also finds the slide's table, its numbers and the cues in `window.bruinetSlide` (`columns`, `rows`,
`numbers`, `cues`), to draw a chart from.

### A Part Does More Than Come In

A part may be named more than once in a `Build`, and a word after its id says what it does at its words:

```markdown
| Build | new "new app", block1 to slot1 "first module", block3 dim "waits", block1 back "goes back", block3 lit "its turn" |
```

| Written | The part |
| --- | --- |
| `id` | comes in |
| `id out` | goes out |
| `id dim` | goes to a third of its strength |
| `id lit` | comes back to full strength, with a glow in the slide's accent |
| `id grey` | loses its colour, over two seconds |
| `id to other` | moves until its middle is on the middle of the part `other`, in just under a second. `other` is a place in the drawing, which may be a shape with no fill |
| `id back` | moves back to where it was drawn |

A part named first with one of these words is there from the start; a part named first plainly comes in at its
words. Each thing a part does starts from where the one before left it: a part that moved and is then dimmed stays
where it moved to. A part keeps the place its drawing gave it (an SVG's `transform`, which is how Mermaid places a
node): a move is added to it. The check names a part to move onto that the picture lacks, and a `back` before a
`to`. On an `Html` page, `window.bruinetSlide.acts` lists what each part does, in order (`id`, `at`, `verb`,
`target`), beside `cues`, which holds each part's first moment.

### A Drawing On Any Picture Slide

An `Image` or `Split` slide whose `Image` is an SVG has it drawn into the page, as a `Diagram` does, so the drawing
takes the slide's colours: `fill="var(--slide-accent)"` or `stroke="currentColor"` in the SVG is the slide's accent
and its letters' colour, in the suite's `slides.css` as well. Its parts come in by `Build` as above. A PNG or a JPEG
is shown as it is.

A drawing made for a slide is checked by looking at it: draw the slide alone (`bruinet video slides <script> --png`),
look at the picture, mend the SVG and draw it again. The check only finds the ids; it does not see whether the
drawing says what the line says.

### A Picture In A Drawing

A drawing may hold a picture: `<image href="delete.png" x="0" y="0" width="1600" height="792"/>` in the SVG, the file
beside the drawing. What is drawn over it are parts like any other, so a question mark, an arrow, a line through the
picture or a label on it comes in at its words by `Build`, and the picture itself is a part when its `<image>` has an
id:

```markdown
| Layout | Image |
| Image | pictures/right.svg |
| Build | mark "decides" |
```

The maker gives the picture its file's full address when it puts the drawing into a page, on a slide and in the pane
beside a scene, and only that: an `href` that starts with `#`, with `data:` or with a scheme (`https:`) stays as it
is, and so does every element that is no `<image>`. `xlink:href` is read as `href` is. A picture that is not there is
an error (`VID042`), and a picture taken again makes the slide again. Give the drawing the picture's own shape as its
`viewBox`, so the picture fills it.

### Parts That Are Not In This Shot

A part of a drawing that no `Build` or `Show` names is always there. A drawing that comes back through a video has
parts that only some of its shots show. `Without` names the parts that are not in this one, so one drawing serves
them all:

```markdown
| Layout | Diagram |
| Image | pictures/tape.svg |
| Without | new1, new2, tick1, tick2 |
```

```markdown
## Scene: It records the old app
Scenario: Features/create.feature.md#A-product-is-made
Beside: pictures/tape.svg
Without: new1, new2, tick1, tick2
```

A part left out is not seen from the first picture to the last, and neither is a part drawn inside it. It keeps its
place, so a part that moves onto it (`to`) still lands there. `video check` says when the drawing has no such part,
when a part is left out and named in `Build` or `Show` too, and when there is no drawing to leave a part out of. It
does not read which part is inside which: a part inside a left-out part that `Build` names is not seen. Beside a
scene a changed `Without:` needs `bruinet video stitch`, not a new recording.

### Pictures One After The Other

`Pictures` on an `Image` slide, in place of `Image`, names several pictures, relative to the script, each after the
first with the words of the line that bring it:

```markdown
| Layout | Image |
| Pictures | pictures/list.png "Every page", pictures/create.png "every button", pictures/error.png "odd case" |
```

The first picture is there from the start. Each next one takes the place of the one before when the line says its
words, in a fifth of a second: close to a cut. The pictures lie in the first one's box, so make them the same size.
Each must be there (`VID042`); `Pictures` beside an `Image` or a `Still`, or on another layout, is an error, and so
is a picture after the first without words. Words the line does not say warn (`VID045`), as a `Build` part's do. A
quick draft (`--draft`) shows the first picture.

`bruinet video picture <address> --out <file.png>` takes such a picture: a page of a running app, drawn by the
slides' own drawer at 1920 by 1080 (`--width`, `--height` for another size; `--wait <css selector>` for a page that
fills itself after it loads). Keep the picture beside the script and commit it, as a drawing. It is a real picture
of a real page at the moment it was taken: the command writes the address and that moment (UTC) into `<file>.json`
beside it, so a review can ask how old it is. `--crop "0% 12% 100% 88%"` writes only a part of the picture taken:
left, top, width and height in percent, as a scene's `Crop:`. The record says the part and the size written. The
part is cut by ffmpeg, which `picture` needs only then.

### The Last Picture Of A Scene

`Still` on an `Image` or `Split` slide, in place of `Image`, is the title of a scene of the same script: the slide
shows the last picture of that scene's recording, so a slide that follows the scene goes on where it stopped,
without a jump.

```markdown
## Scene: The shop

Scenario: Features/CAT.01-catalog.feature.md#CAT.01.1-The-list-shows-every-product

## Slide: It stopped

| Field | Value |
| --- | --- |
| Layout | Image |
| Still | The shop |
```

The picture is taken from the scene's video when the slide is made, and taken again when the scene is recorded
again. A `Still` that names no scene of the script is an error (`VID042`). While the scene is not recorded, the
slide shows a card with the scene's title and the video's warnings say so; the video is made all the same, so a
draft (`--skip-scenes`, `--draft`) works before anything is recorded, and shows the picture once the scene is kept.

### The Picture As A Part, And A Place On It

On an `Image` or `Split` slide whose picture is no drawing (a PNG or a JPEG, a `Still`, `Pictures`, a made picture),
the picture is itself a part, with the id `picture`: `Build` names it with any word of
[A Part Does More Than Come In](#a-part-does-more-than-come-in). `Spot` marks a place on it:

```markdown
| Layout | Image |
| Image | pictures/shop.png |
| Spot | 6% 22% 40% 9% "Web Forms" |
| Build | picture grey "stopped moving" |
```

- `picture grey` takes the picture's colour away over two seconds from its words; `picture dim`, `picture out` and
  the others work as for any part. Such a picture has no other part: another id is an error (`VID045`).
- `Spot` is a box: its left, top, width and height in percent of the picture itself, not of the slide, so it stays
  on its place however the picture is fitted. It is drawn as a border in the slide's accent and comes in when the
  line says its words; without words it is there from the start. Several boxes have a `;` between them. A box keeps
  its colour when the picture loses its own.
- A box that does not lie on the picture is an error, and so is a `Spot` on an SVG: draw the box in the drawing and
  bring it in with `Build`. Words the line does not say warn (`VID045`).

The pictures, the boxes and the `Build` each follow the line by themselves, so their words need not be in one order.
Look at the made slide (`bruinet video slides <script> --png`) to see that a box sits where it should.

### Icons

`icon:<name>` in a slide's lines, in a table the slide writes itself, or in a label of a Mermaid source is drawn as
that icon of Lucide (1.89.0, ISC, in `src/Bruinet.Narrator/Slides/` with its licence, read only when its SHA-256 is
the one Bruinet records). It takes the letters' size and colour, so the suite's `slides.css` reaches it. The names are
Lucide's, as its gallery lists them (<https://lucide.dev/icons>); a name it does not have is an error of the check
(`VID048`). A table from a `Source` file or from `Data` is shown as it is.

```markdown
- icon:database The data, as it was
- icon:shield-check Every switch checked
```

```text
flowchart LR
  browser[icon:globe The browser] --> proxy[icon:route The proxy]
```

### A Statement

`Layout | Statement` is one sentence, large, and nothing else: the slide's title. Its words come in as the voice says
them, as `Build` parts do, so the screen and the voice say it together. The check warns above 15 words (`VID043`): a
statement is read at a glance.

```markdown
## Slide: Nobody dares to switch off the old app

| Field | Value |
| --- | --- |
| Layout | Statement |

Nobody dares to switch off the old app.
```

### Practice And Questions

A training part has the viewer do the step and check it, not only watch it. `Layout | Practice` shows "Now you", the
title and the steps as `- ` lines, a `` `command` `` in a step in a typewriter face; after the line is said a bar fills
for 10 seconds, the time to pause the video and try it. `Layout | Question` shows the question as the title and the
choices as `- ` lines, lettered A, B, C; after the line is said a bar fills for 5 seconds, then `Answer` comes in and
stays 4 seconds. `Hold` sets the slide's whole time instead. A brief of `Kind | Training` warns (`VID072`) when the
script has no Practice slide or no Question slide.

```markdown
## Slide: Where is a switch made?

| Field | Value |
| --- | --- |
| Layout | Question |
| Answer | B: one word in the route table, and the same word undoes it. |

- In the proxy's code
- In the route table
- In the new app's settings

Where is the switch of an address made? Think, then see the answer.
```

### Before And After

`After` on an `Image` or `Split` slide names a second picture, relative to the script; it must be there (`VID042`).
It wipes the first away from left to right, in 0.8 seconds, when the line says the words of `Wipe`, or at the end of
the line without one, across the second picture. The before and the after are seen in one place, so the change is
what moves: make them the same size, the same screen before and after, or the larger shows round the smaller.

```markdown
| Layout | Image |
| Image | old-screen.png |
| After | new-screen.png |
| Wipe | "the new one" |
```

### Ticks

`Tick | on` lays a soft tick (70 ms, under the voice) at each moment a part comes in: each `Build` part, each word of a
Statement, the wipe. It marks a new part for the ear as the movement marks it for the eye; leave it off where parts
come in quickly. Music under the voice is already turned down while the voice speaks.

### Pictures An Image Model Makes

An `Image` or `Split` slide with no picture of its own can have one made: `Generate` says what it shows. The script's
`ImageStyle` is added to every one, so a video's pictures look alike, with that the picture holds no text, letters or
numbers: a model draws text badly, and what a slide says is said in its words.

```markdown
# Video: Why we migrate

| Field | Value |
| --- | --- |
| ImageStyle | flat illustration, two colours, dark blue background, red accents |

## Slide: An old machine nobody dares to touch

| Field | Value |
| --- | --- |
| Layout | Image |
| Generate | an old machine in a server room, covered in warning notes, one person looking at it from a distance |
```

`bruinet video images <script>` makes the pictures not yet made and keeps them in `images/` beside the script, each
named after a hash of what it was asked for (`images/<hash>.png`); `--list` says which are made and which are not
without asking anything. A picture is made once: a changed `Generate`, `ImageStyle` or `From` is a new picture, and the
old one stays until it is deleted. Commit `images/`: the video is then made from the pictures a person looked at, and
never asks the model while it is made.

`From` names a picture the model starts from, relative to the script: it edits that picture as `Generate` says, in
place of making one anew, so a screenshot can be turned into the same screen in the video's style.

The check warns about a picture not made yet (`VID046`); the slide then shows a placeholder with the prompt, so the
rest of the video can be seen and timed. `Generate` beside an `Image`, or on another layout, is an error.

The model is an Azure OpenAI image deployment, set as `azureImage` in `voice.secrets.json` (beside the suite's
`uat.config.md` or in `%USERPROFILE%\.bruinet\`), with `BRUINET_IMAGE_ENDPOINT`, `BRUINET_IMAGE_DEPLOYMENT` and
`BRUINET_IMAGE_KEY` over it:

```json
"azureImage": {
  "endpoint": "https://<resource>.openai.azure.com",
  "deployment": "<the image deployment>",
  "key": "<the resource's key>",
  "size": "1536x1024"
}
```

A made picture is a picture, never evidence: it shows nothing the app does. A slide that shows what the app does shows
a recording, a screenshot or a file of the repository. A person looks at each made picture before it is committed.

### Data Slides

`Data` names a JSON file a test of the run writes, so a slide can show what the run found. Its
path has environment variables expanded; a full path is taken as it is, else the first that
exists of the current folder, the script's folder and each folder above it. It is not checked when
the script is checked; when the video is made and the file is not there, that slide is left out
with a warning and the rest of the video is made.

```json
{
  "title": "replaces the slide's title",
  "subtitle": "replaces its subtitle",
  "note": "replaces its caption",
  "columns": ["Module", "Tests"],
  "rows": [["Contacts", 12], ["Projects", 9]],
  "numbers": [{ "label": "Passed", "value": "21" }]
}
```

Every part is optional: `columns` and `rows` fill a `Table` slide, `numbers` a `Numbers` slide.
A cell may be a string, a number or a boolean. A slide with data is drawn again each time the
video is made and is never kept; a slide without data is kept and reused while its parts, picture,
stylesheet, line, voice and beat stay the same.

A script's slides are drawn when its last scenario has run, before the scenes are joined. A
script of slides only has no scenario to run, so it is not recorded: put such slides in a reel.

### Slides From A File

A slide can show a file as it is, so what the video shows is what the repository holds and not a copy of it.

```markdown
## Slide: The register screen, as a table

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../Specs/register.screen.md |
| Section | Fields |
| Mark | row "password", column "Left out" |

## Slide: The line that was broken

| Field | Value |
| --- | --- |
| Layout | File |
| Source | ../../target/src/auth.rs |
| Lines | 40-52 |
| Mark | text "is required" |
```

`Source` is found as a picture is: relative to the script, then in each folder above it. `Table` takes the first
Markdown table of the file, or of the `Section`; `File` shows the lines with their numbers in the file. A file
that is not there, a section without a table and a mark that names nothing are errors of the check (`VID041`,
`VID042`, `VID044`): the file is in the repository, so the check can read it. The slide is kept like any other,
and a change in the file makes it another slide.

`Right` puts a second file beside the first, each under its name and with its own `RightLines` and `RightMark`: a
file before and after a change, or the old app's and the new app's. Side by side when both fit half the slide at
a size a phone reads; else one above the other, each as wide as the slide. `Pair | 18 = 16` draws a line from the
left file's line 18 to the right file's line 16: the step and the page object's member it calls.

The lines of a `File` or `Change` slide are coloured by the file's extension: keywords, strings, comments, and the tags
of markup (`.cs`, `.js`, `.ts`, `.py`, `.razor`, `.aspx`, `.cshtml`, `.html`, `.xml`, `.feature.md`, `.md`). It is a few
rules a language, not a parser: a line is coloured on its own, so a comment over many lines is coloured on its first.

`Layout | Change` shows a change to a file: `Source` as it is against `Before`, a git revision of the file's repository
(`HEAD~1`, a commit) or another file. The changed lines and three around them are shown: a removed line struck through
on red with `-`, an added one on green with `+`. With `Motion | on` the removed lines go out, then the added ones come
in. So the one word changed in a route table, or a skill's mend, is shown as it was committed. `Lines | 21-36` keeps
the change to those lines of the file as it is now: the table, and not the prose above it that changed too. A revision that cannot
be read, or a file with no change, is an error of the check.

`Layout | Chart` draws one series, the rows of a `Label | Value` table or the numbers of its `Data`, as bars
(`Kind | bar`) or a line (`Kind | line`), with each value written at its bar or point: at most 12. A value is read as the
number in it (`1,234`, `€ 3.20`, `45%`), and may be `file#key` as a `Numbers` slide's is. With `Motion | on` the bars
grow, or the line is drawn, from left to right.

The check also says what a phone cannot read (`VID047`): a line longer than 124 characters, which is cut, or
letters under 22 pixels high because a line is long. Show fewer lines, or shorter ones. A `Terminal` slide's output is
not there when the script is checked, so the same is said as a warning when the slide is drawn.

`Mark` names a row by the text of its first cell or its number, a column by its heading or its number, and lines
by their number in the file or by words they hold. What is marked stays bright; the rest is dimmed.

`Layout | Terminal` shows a command and what it printed. `Output` names a text file a step of the run writes;
when its first line starts with `> ` or `$ `, that line is the command and the rest is the output. With
`Motion | on` the command is typed and the output comes line by line. Colour codes are taken out. The file is
not there when the script is checked, so, as with `Data`, it is not checked: when the video is made and the file
is missing, that slide is left out with a warning. A Terminal slide is kept while its output is the same: what it
shows is in its page, and the page is in its hash.

`Run | bruinet migrate parity --migration examples/eshop --head http` runs the command when the video is made, in the
script's folder, or in the folder `In` names relative to the script (`In | ../../..` for the repository's root), with
`cmd /c` on Windows and `sh -c` elsewhere, and the slide shows what it wrote: `run.txt` in the
slide's folder, with `run.txt.times.json` beside it, when each line came. With `Motion | on` each line comes at the
moment it came; a wait longer than a second and a half is shortened to it and marked with how long it really was
(`⏩ 14 s later`). So a long command is shown as it ran, at a size a phone reads, without its waits. A command that fails, or
runs longer than 15 minutes and is stopped, gives a warning, and the slide shows what it wrote until then. It runs each
time the video is made.

A number of a `Numbers` or `Chart` slide can be read from a results file of the run: write `file#key` as its value.

```markdown
| Label | Value |
| --- | --- |
| Cells asked | results/ask-new.xml#tests |
| The same | results/ask-new.xml#passed |
| Different | results/ask-new.xml#failed |
| Builds caught | results/broken.json#caught |
```

For a JUnit file (`.xml`) the keys are `tests`, `passed`, `failed`, `failures`, `errors` and `skipped`, added up
over its test suites; for a JSON file (`.json`) the key is a property of its object, or a path down it with dots and
array indexes: `status.json#units.done`, `status.json#metrics.units.0.tokens`. So a slide shows what
`bruinet migrate status --json` wrote, and is up to date each time the video is made. Such a slide is drawn again
each time the video is made, and left out with a warning when a file or a key is missing.

## Pacing

Four waits keep a recording watchable; none of them is in a test run that does not record.

| Wait | When | How long |
| --- | --- | --- |
| The line | a step's line starts as the step starts; the next line, or the outro, waits for it | the line's length |
| The pause | after each control action: a click, a choice, text set or cleared, a key | until the action has taken `Pause` (700 ms by default); a slower action waits nothing more |
| The lead | before an action whose control had to be scrolled to (on the browser head) | 0.55 s, the pointer's travel: the control is in the picture before it is acted on |
| The beat | after a step and its line | `Beat` (600 ms by default) |
| Typing | while a field's text is set, when the script says `Typing` | a character every `Typing` milliseconds, 4 seconds at most for one text: a long text is typed faster |

With `Typing | 70` a field fills as a person fills it: the text is written a character more each time, through
the same route that sets it at once, so no keyboard is used (AD-005) and the app need not be in front. The app sees
each character as it would see typing, its validation and suggestions included. The mark on the field (the keyboard
chip, the pointer resting on it) lasts as long as the typing. On WPF and WinForms; the other heads still set a
text at once. A scene's kept recording is out of date when `Typing` is turned on or changes.

The pause is per action, not per step, so a page-object method that opens a list and picks from it
shows both. An action that runs another (an Invoke as a Click) pauses once, reads and asserts never
pause, and the pause is not part of the call's own time in the log. A step without a line of its
own follows its beat while the line before it still plays, so a state that lasts a moment (a
loading state after a tap) is still there to check. `Say | before` keeps the older
order: each line is said, then its step runs in silence. A scene's kept recording is out of date
when `Pause` or `Say` change.

## The Brief

A script can have a brief beside it, `<name>.brief.md`: what the video is for, decided before the script is written.
In [a video's folder](#a-videos-folder) the brief is `010-Brief.md`; `<name>.brief.md` wins when both are there.
`bruinet video check` reads it and checks the script against it; what it finds is a warning, at the brief's line.

```markdown
# Brief: How a switch works

| Field | Value |
| --- | --- |
| Kind | explainer |
| Audience | developers who run a migration |
| One idea | every switch is one word in the route table |
| Action | run `bruinet migrate routes check` |
| Length | 2:00 |

## Claims

| Claim the voice makes | Where it is shown |
| --- | --- |
| The table is checked | `Run \| bruinet migrate routes check` |
```

| Field | Means |
| --- | --- |
| `Kind` | `teaser`, `explainer`, `demo`, `case study`, `walkthrough`, `tutorial`, `training`, `onboarding` or `what's new`; the kind decides the structure |
| `Audience`, `One idea`, `Action` | who it is for, the one thing they keep, and what they do after it; a person decides these |
| `Length` | how long it is meant to be; when the script has no `Length` of its own, the brief's is used |
| `Chapter` | the heading `bruinet video list` lists the video under, when its place does not say it ([Finding A Video](#finding-a-video)) |

The brief's warnings (`VID072`) are a field left out or a kind not known; a `Length` other than the script's; a
`Training` video longer than 6 minutes, which is best made as parts; first words later than 5 seconds in; and a video
that ends with neither words nor a `Next` card.

**A claim's shot is named by the part.** A part says which claims it shows: `Claim | 4, 5` on a slide, `Claim: 7`
in a scene. A claim's number is its `#` cell in the brief's table, or its place in the table when the brief has no
such column. A claim that a part names is shown. A claim that no part names needs a reason in its "where it is
shown" cell ("not said"); with an empty cell it has no shot yet (`VID074`). A part that names a claim the brief
does not have, and a number the brief has twice, warn (`VID073`). So a shot that is joined, moved or renamed takes
its claims with it.

A script in which no part has a `Claim` is checked as before: each claim must be shown where its row says, a part by
its name, or a `Run`, `Source`, `Image`, `After`, `Data`, `Page`, `Output` or `Right` of a slide, or a scene's
scenario, and a claim shown nowhere is `VID073`. A `|` in a cell of the brief is written `\|`.

The check reads only what it checks. The fields are the first table of `Field | Value`; a field it does not know
(`State`, `Seen on`, `App`) is left to the reader. The claims are the table with a column whose heading starts with
`Claim`; where each is shown is the column whose heading has `shown` in it, so a brief may number its claims or add
a `True because` column. Other tables and sections (the story, the acts, what must not be said, the questions)
are not read.

The words have a budget: a voice says about 2.3 words a second and stays clear up to 2.6. With a `Length`, the check
warns when the lines have more words than it leaves time for (`VID071`). A made video is measured too: a part said
faster than 2.6 words a second, and a minute of voice with no pause of a second, are warnings of the composer.

## Speed And Cuts

A build, an install or a sign-in is a wait nobody wants to watch. A third column of the scene's table says what
the made video does with a step's wait:

```markdown
| Step | Say | Speed |
| --- | --- | --- |
| When I press Ctrl+F5 | Start it without the debugger. | |
| Then the console should say "Hello, World!" | The app builds, and says hello. | 6x |
| Then the package should be installed | | cut |
```

| Value | The made video |
| --- | --- |
| `8x` (or `8`; up to 64) | plays the step's wait that many times faster, with `▶▶ 8×` in the top-right corner while it does |
| `0.5x` (down to 0.25) | plays the whole step slower, its start included, for a step that is over before the eye finds it: its frames are shown longer, `▶ 0.5×` is in the corner, and its line is still said at its own speed |
| `cut` | leaves the wait out: the picture jumps from its start to the step's end |
| `hide` | leaves the whole step out, from the end of the step before it; it has no line (an error when its `Say` has one) and its marks are not drawn |
| empty | plays the step as it ran |

What is sped up or cut is the step's wait, not the step: from 0.4 seconds after its line has been said (or
after it started, when it has no line) to its end. So a line is always heard at its own speed, over the picture
it was said to, and the viewer sees what is waited for begin. A wait shorter than a second is left as it is.
A step that is only sped up has a row with an empty `Say`.

The scene is recorded as it ran, and its kept `video.mp4` stays whole. The video's time is shortened when it is
made: every later step, line, caption, chapter and mark is where the shorter video has it, and the made
`.timeline.json` lists the stretches (`sped`). The badge is drawn with the touch marks, so `Touches | off` has
none. `Speed` is read when the video is made, not when the scene is recorded: changing it needs no new recording,
only the video made again (`bruinet video stitch`).

### For Many Steps At Once

A script with many setup steps needs no row for each:

| Where | Written | What it does |
| --- | --- | --- |
| a scene, before its table | `Speed: 4x` | every step of the scene without a `Speed` of its own plays at that speed (`cut` and `0.5x` too) |
| a scene, before its table | `Hide: Background` | the feature's Background steps, where setup usually is, are left out |
| the script's field table, or `video.settings.md` | `Hide \| Given I clear the app's state; Given I sign in as "admin"` | those steps, written as the feature file writes them, are left out of every scene that runs them; in the settings file, of every video of the suite |

A step with a line of its own is not hidden by `Hide`: its line would be said over another step's picture. A step's
own `Speed` cell wins over all three. Steps carry no tags in a feature file, so a step is named by its text.

## A File Beside A Scene

`Beside: proxy/routes.md` in a scene shows that file in a pane beside the scene's picture. The file is read before and
after each step while the scene records; each time it is not as it was, a copy is kept in the scene's folder
(`beside-01.txt`, ...) with its moment. When the video is made, the picture is fitted on the left and the pane on the
right shows the file as it was at that moment, coloured as a `File` slide is, with the lines that changed at that step
marked. A long file shows the lines around its change. So the step that switches an address in the route table is
seen in the file while the browser on the left shows the new app answering.

The pane is drawn, not recorded: it needs no editor, only the slide renderer. The made picture is `beside.mp4`, and the
scene's timeline keeps the recorded one, so a new stitch draws it again. The touch marks, the zoom and the callouts land
on the fitted picture. The path is relative to the script, and it is part of a kept scene's hash: a scene that gets a
`Beside:` is recorded again.

### A Drawing Beside A Scene

`Beside: flow.svg` shows a drawing in the pane instead of a file's text, and the table's `Show` column says what the
drawing's parts do at each step. A part is an element of the SVG with an `id`. A cell is written as a slide's `Build`
is, without the quoted words, because the step is the cue: `request` brings the part in, `old dim` leaves it at a third
of its strength, `new lit` gives it full strength and a glow, `old grey` takes its colour, `old out` takes it away,
`request to tape` puts its middle on the middle of `tape`, and `request back` puts it where it was drawn.

```markdown
## Scene: One request, two apps
Scenario: Features/compare.feature.md#The-answers-are-the-same
Beside: flow.svg

| Step | Say | Show |
| --- | --- | --- |
| When I open the list | The request goes to the old app. | request, new dim |
| Then the tape has one exchange | The proxy keeps what was asked and answered. | request to tape |
| When I ask the new app the same | Now the new app gets it. | request to new, new lit, old dim |
```

The pane is a still of the drawing for the start and one for each step that shows something, each with every part as
all the steps so far left it. A part that some step brings in by its plain id is not there before that step; a part no
cell names is always there. An empty cell changes nothing. `Show` stands beside `Speed` in either order.

The drawing is not part of the recording. The stills are drawn each time the video is stitched, from the drawing and the
script as they are then and the step times of the kept recording. So a changed drawing or `Show` cell needs
`bruinet video stitch`, not a new recording, and a kept scene that gets a drawing beside it is not out of date. Give the
SVG a `viewBox`, so it fits the pane. It is drawn in a slide's colours (`currentColor`, `var(--slide-accent)`).

`bruinet video check` says when a scene has a `Show` column and no drawing beside it, when the drawing is not there,
when a cell names a part or a target the drawing lacks (`VID045`), when a part moves `back` before it moved, and when a
cell is no list of parts (`VID003`).

## The Look

What a script says about putting the video together is composition, like the touch marks: none of it is part of
a scene's hash, and changing it needs no new recording, only the video made again.

| Field | The made video |
| --- | --- |
| `Focus \| on` | while an action is looked at, the picture round its control goes dark, leaving the control and a little room round it as they are. Keys and swipes are left alone |
| `Blur \| 1700,2,48,36` | that area is blurred in every recorded scene, not on a slide: for a name, an account picture, a path. The numbers are the video's pixels. The area is shrunk to one colour for every cell of up to 40 pixels and stretched back, so nothing of it comes back by raising the contrast |
| `Fade \| 350` | each scene fades in from black and out to black; the video's length does not change |
| `Join \| fade` | each part fades into the next over 0.3 s: the last picture of one is held while the next starts at its own time, so no line, mark or chapter moves. With `Fade` set as well, only the video's start and end go through black |
| `Zoom \| on` | a little before an action the picture comes closer round its control, up to twice, and goes back after it; actions close together share one stretch. The marks move with the picture, the avatar stays as it is. A control already large is not zoomed, and at the edge of the picture the window stays inside it, so the control is off the middle |
| `Label:` in a scene, `Counter \| on` | a line along the bottom of a recorded scene while it plays, and which step of how many it is at in the top-left corner; not on a slide, which has its own title. Drawn after a zoom, and with `Touches \| off` too |
| `Music \| bed.mp3` | the file plays under the voice for the whole video, again from its start when it ends, and fades out at the end. While a line is said it is pressed down by the line itself |
| `Outputs \| vtt, thumbnail, gif` | beside the `.mp4`: captions as WebVTT for a web page's player, a picture from a quarter of the way in, a silent GIF at a third of the size, a WebM |
| `Outputs \| captions, upright, chapters` | `<name>.captions.mp4` with the captions burned into the picture, for a player that shows none; `<name>.upright.mp4`, 1080×1920 for a phone: the whole picture across the middle over a blurred fill of itself, and while an action is on a control, a slice of the full height round it (after a zoom, round where the zoom put it); `<name>.chapters.txt`, a line per part (`0:00 Title`) for a video site's description |
| `Note:` in a scene | `Note: When I tap Save \| the old app's answer`: a callout above the control the step acts on (below it near the top), with a line to it, from a second and a half before the action (not before the step) to a second after it: a tap that posts or follows a link takes its control away. Drawn with the marks, so a zoom brings it closer with the control, and with `Touches \| off` too. A step with no action on a control gets none |
| `Card \| on`, `Series`, `Number`, `Next` | an opening card of three seconds: the title, and `Series · Number` under it; an end card of four seconds: `Next`, and its value. Both are `Title` slides with nothing said over them. Turning `Card` on adds a part at the start, so kept scenes are numbered one up: record again, or rename their folders |
| `Failures \| stop` | a scene that failed stops the video, naming the scene and the step. For a video that shows off an app: a tutorial must not show a failure |

## The Avatar

When the video is made, the part of each slide under the avatar is looked at, a moving slide in its last frame: when
more than half a percent of it is not the slide's background (a short label is enough), the avatar covers words or a
picture, and a warning names the scene ("The avatar stands over what
scene 3 shows"). Move it to another corner, or give the slide fewer or shorter lines. The
[frame-review](../../.github/skills/frame-review/SKILL.md) skill looks at the rest, part by part.

`Avatar` puts a presenter in the video who says its lines. Bruinet brings three, all drawn for Bruinet and no
one's likeness:

| Name | Who | Goes with |
| --- | --- | --- |
| `bruin` (also `on`) | a bear | any voice |
| `emma` | a woman | Harper, Ava, Jenny, Emily, Fenna, Zira |
| `finn` | a man | Andrew, Guy, Ryan, Maarten, David |

```markdown
| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-AvaMultilingualNeural |
| Avatar | emma |
| AvatarPlace | auto |
| AvatarSize | 21 |
```

The avatar costs nothing to run: no service of its own, no key, no GPU. It is a page (`avatar.html`) drawn frame
by frame with no background, 15 pictures a second, and laid over the video by ffmpeg, on slides and scenes alike.
It is made from the timeline when the video is made, so adding, changing, moving or removing it needs no new
recording. A voice that is not one of its avatar's own is a warning (`VID006`), not an error.

It needs `Bruinet.Html.Playwright` and its Chromium; without them the video is made without the avatar, with a
warning.

### Its mouth

The avatar draws nine mouth shapes. Which one it shows comes from the best source the voice has:

| Voice | The mouth follows |
| --- | --- |
| Azure Speech, a neural voice (`en-US-AvaMultilingualNeural`) | the visemes the voice reports while it speaks: the shape of each sound, at its time |
| Azure Speech, a MAI voice (`en-US-Harper:MAI-Voice-2.1`); Azure OpenAI; a Windows voice | how loud the line is: shut, a little open, open, wide |

A neural voice's visemes come with its sound, in the same call, and are kept beside the clip as
`<clip>.mouth.json` in the cache, in the suite's `speech` folder (committed, like the clip) and beside a scene's
WAV. A clip made before this has none, and no times of its words either: delete it from `speech` and from the cache
(`%LOCALAPPDATA%\Bruinet\speech-cache`), and the next recording asks the voice again.
`bruinet video settings <script>` says which of the two a script gets.

Nothing guesses the shapes from the sound: a voice that reports none keeps the loudness mouth.

### Where it stands

| Field | Where |
| --- | --- |
| `AvatarPlace \| bottom-right` (the default), `bottom-left`, `top-right`, `top-left` | that corner, for the whole video |
| `AvatarPlace \| auto` | for each scene the corner furthest from what the scene acts on. It never moves within a scene; a scene that acts in all four corners has no avatar, and the video says so in its warnings |
| in a scene: `Avatar: off` or `Avatar: top-left` (a line beside `Scenario:`) | no avatar in that scene, or that corner |
| in a slide's fields: `Avatar \| off`, a corner, or `beside` | `beside`: the avatar stands large at the right of the slide, and the slide's content leaves it room |

The pointer and the touch marks are drawn over the avatar, never under it.

### Your own avatar

An avatar is a folder: `avatars/<name>/avatar.html`, with an `avatar.md` beside it. A script's `Avatar | <name>`
finds it in the script's folder or any folder above it, up to the repository's root, before the ones Bruinet
brings. So adding an avatar is adding a folder, and one folder at the root serves every suite.

```powershell
bruinet video avatars new robin --from emma
bruinet video avatars list
```

`new` writes `avatars/robin/avatar.html` (a copy of one of Bruinet's, whole, yours to redraw) and an `avatar.md`:

```markdown
# Avatar: robin

| Field | Value |
| --- | --- |
| Voices | azure-speech-service:en-GB-Ryan, David |
| Mouths | 9 |
| Source | drawn by us, 2026-12 |
| Licence | ours |
```

`Voices` are the voices it goes with, each a name or part of one; none means any. `Source` and `Licence` say
where the drawing came from. A drawn character, not a person's face or voice.

The page is a drawing whose parts have ids, each one optional; the script at the bottom of a copied page moves
them:

| Id | What happens to it |
| --- | --- |
| `mouth-R`, `mouth-M`, `mouth-S`, `mouth-A`, `mouth-W`, `mouth-O`, `mouth-U`, `mouth-F`, `mouth-L` | one is shown at a time: at rest, lips pressed (m, b, p), a little open (s, t, ee), open (eh), wide open (ah), round (oh), a small round (oo, w), teeth on the lip (f, v), tongue up (l, th). A shape with no part shows the nearest one that has |
| `pupils` | moved towards the control an action is on (`data-reach-x`, `data-reach-y`: how far) |
| `lids` | shown for a blink |
| `brows` | lifted while talking |
| `head` | swayed a little |
| `all` | comes in over the first half second |

A page that wants more draws it in `window.bruinetDraw(state)`, or replaces the script: the contract is
`window.bruinetFrame(seconds)`, which sets the picture for one moment from `window.bruinetData` (`fps`, `mouth`:
a loudness from 0 to 1 for each frame, `look`: a pair from -1 to 1 for each frame, `shape`: a letter for each
frame, `-` where the voice gave none).

See an avatar without an app: a script of slides alone is made by `bruinet video slides <script>`
([Slides alone](#slides-alone)).

## Settings For Every Script

`video.settings.md` holds what every video script of a suite starts from, so the voice, the avatar and the look
are written once. It is committed. Bruinet looks for it in the script's folder and every folder above it, up to
the repository's root: one beside `bdd.config.md` serves a suite, one further up serves several.

```markdown
# Video settings

## Narrator

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-AvaMultilingualNeural |
| Avatar | emma |
| AvatarSize | 21 |

## Look

| Field | Value |
| --- | --- |
| Touches | pointer |
| Fade | 350 |
| Outputs | vtt, thumbnail |

## Language: nl

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:nl-NL-MaartenNeural |
| Avatar | finn |
```

| Rule | |
| --- | --- |
| The fields | those of a video script's own table, with the same names, values and errors. The headings are for the reader, except `## Language: <code>` |
| Who wins | the script's own field; then the nearest settings file; then one further up; then the environment variable (`BRUINET_VOICE`) or the IDE's setting; then Bruinet's default. Field by field |
| `## Language: nl` | its fields are for a script in that language (`how.nl.video.md`), over the rest of its file |
| A file a field names (`Music`) | is found beside the settings file |
| A wrong value | is the script's error, at the settings file's line, starting `video.settings.md:` |
| A key or an endpoint | never here: those are in `voice.secrets.json`, which git ignores |

A field counts as it does in a script wherever it was set: moving `Voice` from five scripts to the settings file
makes no recorded scene out of date. `bruinet video settings <script>` prints what a script ends up with and
where each field came from. The Presenter writes the suite's `Avatar` here (Settings, Narrator, next to the
voice).

### Slides Alone

A script with no `## Scene:` runs nothing, so no test run makes it. `bruinet video slides <script> [--out <folder>]`
does: it draws and speaks the slides and composes the video with the script's look, its avatar included. No app,
no desktop, and it works on a locked screen.

`bruinet video slides <script> --skip-scenes` does the same for a script that has scenes too, as a draft: where a
scene will be stands a card with its name, for as long as the scene takes at least. The draft is
`<script>.draft.mp4`, with its own kept folder; the script's kept scenes are not touched.

`bruinet video slides <script> --draft` is a quicker draft of the same: no slide moves, no `Build`, the first of a slide's `Pictures`, no avatar and
no music, while the voice and the words stay the script's own, so each part is as long as it will be. Its slides and
cards are drawn at 1280 by 720: the page is laid out as the full slide and drawn two thirds the size, so it looks the
same, smaller.

`bruinet video stitch <script> [--recordings <folder>] [--beside <folder>]` makes the video of a script whose scenes were recorded and
kept (`BRUINET_RECORD_KEEP=1`), outside any test: its slides are drawn (kept ones reused), the speeds read, and
every part stitched with the script's look. A test's time limit does not cut the drawing short, and a scene
recorded again replaces only itself. A scene that was never recorded is named, and nothing is made. `--beside` is
the second Recordings folder of a script with a scene on two apps
([One Scene On Two Apps In A Script](#one-scene-on-two-apps-in-a-script)).

`bruinet video revoice <script> [--recordings <folder>] [--png]` is for a script whose `Voice` or words changed
after its scenes were kept: each recorded scene not in that voice, or that says other words, is said again, its pictures as they were recorded, and the
video is stitched. Each new line starts where the old one did; a line longer than its place, up to the next line or the
scene's end, is said faster to fit, with a warning past a quarter faster, and at most twice as fast. The slides need
nothing: a slide is drawn and said again when its voice changed. A scene recorded again later, in the same voice, is
kept as it is.

#### After A Change

| What changed | Run |
| --- | --- |
| A slide: its words, its picture, its fields | `video stitch` (or `video slides` for a script without scenes) |
| A scene's words, or the `Voice` | `video revoice`; a plain stitch keeps the old sound and warns |
| A scene's look: `Crop`, `Focus`, `Blur`, `Speed`, `Tail`, `Fade`, `Join`, `Stacked` | `video stitch` |
| A step, the scenario's example, the app, or a moment the recording does not hold | record that scene again, then `video stitch` |

Close the made video in its player first: a file that is open cannot be written, and the stitch fails with
ffmpeg's "Permission denied".

#### Measures For A Review

For whoever reviews a made video and cannot hear it ([the frame-review skill](../../.github/skills/frame-review/SKILL.md)).
From the folder of the video:

```powershell
# Frames round a moment, four a second, as one picture: for a join or an action
ffmpeg -ss 62.5 -t 3 -i <name>.mp4 -vf "fps=4,scale=480:-1,tile=6x2" -frames:v 1 look.png
# Silences of half a second or more, and stretches of black
ffmpeg -i <name>.mp4 -af silencedetect=noise=-40dB:d=0.5 -f null - 2>&1 | Select-String silence_
ffmpeg -i <name>.mp4 -vf blackdetect=d=0.1 -an -f null - 2>&1 | Select-String black_start
# How loud (LUFS) and the peak
ffmpeg -i <name>.mp4 -af ebur128=peak=true -f null - 2>&1 | Select-Object -Last 12
```

The detectors write to ffmpeg's log: with `-v error` they say nothing, which reads as "no silence".

`--png` on `slides` and `stitch` also writes a picture of every part as it stands half a second before its end, in
`<name>.frames` beside the video: to look at the slides without playing the video, or to write a review from.

`bruinet video check <script>` says how long each part will be before anything is recorded, and the preview shows
it beside each part's name. A slide's length is close. A scene's is the least it can be, shown with a `+`: its
steps take their own time on top of its lines.

A `<script>.review.md` beside the script holds notes on the made video, for whoever changes the script next: a
table of `At | Note | Done`, with the time as `1:12`. The check names the part each note falls in (`VID080`): the row's own `Part` when it has one, since the times move
when the video is made again, else by the parts' lengths; a row with something under `Done` is left alone.

### The Timeline

`bruinet video review <script> [--recordings <folder>]` writes `<name>.timeline.html` beside the made video: the video,
and under it its parts as blocks on one time axis, with a lane each for the lines said, the steps, the actions on the
app, the zooms, the overlays (the lower thirds and the step counter, read from `overlays.ass`), the stretches played
at another speed and the notes of `<script>.review.md`. Before anything is made, the parts and lines are where
`video check`'s lengths put them, marked as estimated.

| You | It |
| --- | --- |
| Click a block, or a moment of the track | plays the video from there, and opens the script at the line behind it |
| Seek in the video | opens the line said at that moment (else its step, else its part) |
| Look for a dashed, striped block | the script changed that part or line after the video was made |

Opening a line is the host's: the Scenario Preview of VS Code and Visual Studio moves the editor to it, a page in
the Presenter's or Visual Studio's WebView2 gets `{type: "open", file, line}`, and a plain browser shows an *Open in VS
Code* link (`vscode://file/...`). VS Code's webview plays no H.264 video, so there the parts' pictures stand in for it.

A part is out of date by the stamp the stitch writes beside the video, `<name>.script.json`: a hash of each part's
text and of each of its lines. A video made before the stamp existed is judged by its words only: a line the part
no longer says marks it, and a page says when the script was saved after the video.

The same timeline is in the Scenario Preview of a video script, above its parts, and in the review page under each
video. With `--png` made, the preview shows each part's picture beside its text, with its length in the made video,
faded when the part changed since. The pictures are the made video's: they change when the video is made again
(`video stitch --png`, or `video slides --draft --png` for a quick look); editing a slide does not redraw its picture.

### Notes From The Page

`bruinet video review <script> --serve [--port <n>]` serves the page on `localhost` until Ctrl+C. Pause the video,
write a note under it, and it is added as a row of `<script>.review.md`: the time, the note, the part, and a
picture of the moment in `<name>.review/` beside it (taken by ffmpeg; without it, the part's `--png` picture). A
new review file gets the columns `| At | Note | Done | Part | Picture |`; in a file of three columns the part and the
picture go after the note. The page on disk, and the review page, have no way back to the file: there the note is
copied as a row to paste.

## Languages

A script in another language is a file beside the original with the language in its name:
`how.nl.video.md` beside `how.video.md`. It is a script like any other, with its own `Voice` and its lines
translated, and it is recorded like any other: the app runs again and the video is made in that language. The
steps of its tables are written as the scenario writes them and are not translated.

The check holds a translation to its original:

| Code | Says |
| --- | --- |
| `VID060` | a scene or slide is not the one the original has in that place, or there are more or fewer |
| `VID061` | a line the original says has no translation; or the translation has a row, a line or a `Speed` the original has not |
| `VID062` | warning: a line reads exactly as the original's, so it may not be translated yet |

A cloud voice's clips are kept by voice and words, so each language's lines are paid for once. One recording
with several voices laid over it is not built: each language is a recording of its own.

## Markup In A Line

A `Say` cell, or a scene's intro or outro paragraph, may hold SSML inline: how a line is said, not only what:

```markdown
| When I tap Save | and save.<break time="400ms"/> Your <emphasis level="strong">todo</emphasis> is on the list. |
| Given I am on the list | Welcome to <sub alias="Brew-ee-net">Bruinet</sub>, in <say-as interpret-as="cardinal">3</say-as> steps. |
```

A script with no markup works as before. The narrator writes the SSML document (`speak`, the language, the voice) from the
script's `Voice`, so a line holds only its inside. A line is markup when it holds a known element; `x < 5` and `Tom & Jerry`
are plain text, and a tag-like word that is no element (`<brek/>`) is a warning and is never spoken. Captions, the
timeline, the review page and the preview always show the plain words (a `sub` shows its text, not its alias); the preview
marks a line that has markup.

| Element | Means |
| --- | --- |
| `break` (`time="500ms"`, `"2s"`, up to 20 s; or `strength`) | a pause |
| `emphasis` (`level`), `prosody` (`rate`, `pitch`, `volume`) | stress; speed, pitch, loudness |
| `say-as` (`interpret-as`), `sub` (`alias`), `phoneme` (`ph`, IPA) | how a number, a name, a word is read |
| `p`, `s`, `lang` | a paragraph, a sentence (both pause), a foreign phrase |
| `mstts:express-as`, `mstts:silence` | Azure Speech's style for the line (it wins over the script's `Instructions`), and a silence |

Not every voice follows every element. The check knows by the voice the script names, and says so before recording:

| Voice | Follows |
| --- | --- |
| A Windows voice | `break`, `emphasis`, `prosody`, `sub`, `phoneme`, `p`, `s` (measured; `say-as`, `lang` and the `mstts:` elements are dropped) |
| Azure Speech, a neural voice | every element above |
| Azure Speech, a MAI voice | the same except `break` (use `p` or `s` for a pause) and `phoneme` |
| Azure OpenAI (`azure:`) | none: its line is the plain words, a `sub` said as its alias |

An element a voice does not follow is dropped and its words are kept (`VID023`), never spoken. With no voice named in the script
the settings decide at record time, and the check says nothing.

| Code | Says |
| --- | --- |
| `VID020` | the markup is not well-formed: an element never closed or closing nothing |
| `VID021` | warning: a tag-like word is no SSML element, so it is not spoken (write `&lt;` to say a `<`) |
| `VID022` | an attribute value the voices do not know: a break over 20 s, an unknown `prosody` rate, a `sub` with no alias |
| `VID023` | warning: the script's voice does not follow an element; it is dropped, its words kept |
| `VID024` | an element where it may not go: inside `say-as`, `sub` or `phoneme` |
| `VID025` | `pronunciations.md` lists a term twice, or a row has nothing to say |

### Pronunciations

A suite lists how its names are said once, in `pronunciations.md` beside `bdd.config.md`, so no script is cluttered with tags:

```markdown
| Term | Say | IPA |
| --- | --- | --- |
| Bruinet | Brew-ee-net | |
| Todo | | ˈtuːduː |
```

Before a line is spoken each whole-word, case-sensitive occurrence of a term in its plain text becomes `<sub alias="Say">`, or a
`<phoneme>` when only an IPA is given; a term inside a tag the author wrote is left alone. The alias reaches every voice, one that
follows no markup included. A scene kept earlier is out of date when a term changes, and not before: a suite with no
`pronunciations.md` keeps its scenes' hashes.

Example: [samples/Todo/.../VideoScripts/how-todo-works.video.md](../../samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/how-todo-works.video.md).

## Record

| From | How |
| --- | --- |
| Visual Studio, VS Code | **Record** on a video script's title in the Scenario Preview, or beside **Run** on a scenario heading. It builds, runs, and offers **Watch** when the video is made. The preview lists a file's recordings to watch |
| Presenter, a whole script | **Narrator mode** (the video camera): open the script, **Record** the checked scenes, **Stitch**. Scene by scene: a scene recorded again replaces that scene only ([Presenter](../platform-guides/presenter.md#narrator-mode)) |
| Presenter, one run | **Record** (the dot) in Present mode's run toolbar: each run is recorded while it is on, narrated by the scene a video script has for the scenario. **Watch** opens the last one |
| An agent | MCP `record_video` (a script or a scenario), then `write_review`; the `narrated-review` skill |
| `dotnet test` | the variables below, with a filter on the scenes' addresses |

```powershell
# From the suite's project folder
$env:BRUINET_RECORD = "VideoScripts\how-todo-works.video.md"
$env:BRUINET_RECORDERS = "..\..\..\..\tools\Bruinet.Cli\bin\Debug\net10.0\recorders"
dotnet test --filter "BddScenario~Features/TOD.01-see-my-todos.feature.md#TOD.01.1"
```

| Variable | Says |
| --- | --- |
| `BRUINET_RECORD` | a video script (full, or relative to the suite's folder) records its scenes; `1` records every scenario, silently |
| `BRUINET_RECORD_DIR` | the Recordings folder; `TestResults\<run>` when not set (the IDEs and Presenter: `TestResults\recordings`) |
| `BRUINET_RECORD_OUT` | the scenes folder, for a host that names the video |
| `BRUINET_RECORD_KEEP` | with a script: its scenes are kept in `<Recordings>\<script>.scenes`, so a scene can be recorded again on its own, here or in Presenter's Narrator mode. The test run makes no video: `bruinet video stitch` does, outside any test's time limit |
| `BRUINET_RECORD_BESIDE` | the second Recordings folder, for a script's `Compare:` scenes: what `bruinet video stitch --beside` sets. A script never names it |
| `BRUINET_VOICE`, `BRUINET_BEAT`, `BRUINET_PAUSE`, `BRUINET_TYPING` | the voice, the beat (ms), the action pause (ms) and the time a typed character takes (ms), when the script does not say |
| `BRUINET_VOICE_INSTRUCTIONS` | a cloud voice's tone, when the script does not say |
| `BRUINET_VOICE_LIBRARY` | the folder of a suite's [voice clips](#voice-clips), when it is not `speech` beside its project |
| `BRUINET_VOICE_REUSE` | `1`: a line with no clip fails the recording instead of being paid for |
| `BRUINET_TOUCH_COLOR` | the touch marks' colour (`#RRGGBB`), when the script does not say |
| `BRUINET_VOICE_KEY`, `BRUINET_VOICE_ENDPOINT` | a cloud voice's key and endpoint, over the file's `azureFoundry` object ([Cloud Voice](#cloud-voice)) |
| `BRUINET_SPEECH_ENDPOINT`, `BRUINET_SPEECH_KEY`, `BRUINET_SPEECH_VOICE`, `BRUINET_SPEECH_SAMPLE_RATE` | Azure Speech's settings, over the file's `azureSpeech` object ([Azure Speech](#azure-speech)) |
| `BRUINET_RECORDERS` | a folder with `Bruinet.Narrator.Windows` and the window recorder: a `net10.0-windows` suite cannot reference them, so the language server keeps a copy in its `recorders` folder |
| `BRUINET_FFMPEG` | ffmpeg's executable, when it is not on `PATH` |

## Cloud Voice

Azure OpenAI's text to speech (`gpt-4o-mini-tts`), or an audio chat model such as `gpt-audio`, speaks the lines when a script, `BRUINET_VOICE`
or the IDEs' Voice setting names `azure:<voice>` (`azure:coral`, `azure:alloy`, `azure:sage`, ...),
or names no voice while a cloud voice is set up. It sounds the same on every machine and works for
every platform's runs. A script can set its tone:

```markdown
| Field | Value |
| --- | --- |
| Voice | azure:coral |
| Instructions | calm and friendly, a product demo |
```

Its endpoint and key go in `voice.secrets.json`, which git ignores. The Presenter writes it for you
(Settings, Narrator, Cloud voice: [the Presenter](../platform-guides/presenter.md#record)), with
Try to hear it first; or write it by hand, as `voice.secrets.example.json` at the repository root
shows. Its settings are the file's `azureFoundry` object:

```json
{
  "azureFoundry": {
    "endpoint": "https://<resource>.openai.azure.com",
    "deployment": "gpt-4o-mini-tts",
    "apiVersion": "2025-03-01-preview",
    "key": "<the resource's key>",
    "voice": "coral"
  }
}
```

The endpoint is the resource; a URL copied from Foundry with its path (`/openai/...`) works too, a
Realtime URL (`wss://`) does not.

**An audio chat model.** A deployment whose name says `audio` (`gpt-audio`, `gpt-audio-1.5`,
`gpt-4o-audio-preview`), or an endpoint copied from a chat completions URL, is asked through chat
completions (`/openai/v1/chat/completions`) to read each line as written, with the script's
`Instructions` as its tone. A chat model may reword or answer a line, so what it says it said is
checked: nearly all the line's words, in order (numbers may come back spelled out). A misread line
is asked again, twice; then the recording fails, quoting what it said. For a script that must be
read as written, text to speech is the surer voice. Its voices are those of the Presenter's list
(`marin` and `cedar` are its newest).

The first of these that has an endpoint and a key is used:

1. `BRUINET_VOICE_KEY`, `BRUINET_VOICE_ENDPOINT` (and `BRUINET_VOICE_DEPLOYMENT`,
   `BRUINET_VOICE_API_VERSION`): for a build agent, from its secret store; they override the file.
2. `voice.secrets.json` beside the suite's `bdd.config.md`, or in a folder above it up to the
   repository's root.
3. `%USERPROFILE%\.bruinet\voice.secrets.json`: one key for every repository, outside them all. The
   place to start with. (A repository other than Bruinet ignores the file only if its own
   `.gitignore` says so: `**/voice.secrets.json`.)

The key goes only into the request's `api-key` header; it is never in a log, a timeline or a
message. A line is asked for once, on every machine: see [Voice clips](#voice-clips). A recording that
names a cloud voice fails when none is set up, or when the service refuses (the message says
why); it never falls back to another voice. `BRUINET_VOICE_INSTRUCTIONS` gives the tone when the
script does not.

## Voice clips

A cloud line is paid for once. Its clip goes into the suite's `speech` folder, `<key>.opus`, which you commit; the mp4 stays
out of git. Recording a video again records the UI only: the clips set the pace, and the voice is laid in afterwards.

A voice looks for a line in three places:

1. the suite's `speech` folder, which costs nothing;
2. `%LOCALAPPDATA%\Bruinet\speech-cache`, which costs nothing, and the clip is added to the folder;
3. the service, the only step that costs; the clip goes into both.

A clip is named by the service, the voice, the tone, the sample rate (Azure Speech) or deployment (Azure OpenAI) and the
words, after pronunciations. The endpoint is not in the name, so another region or machine finds it. One reworded line costs
one clip, and a line moved to another step or script costs nothing. A changed line still makes its scene out of date,
because its length sets the scene's timing. A Windows voice is free and keeps no clips.

The folder is `speech` beside the suite's project file, whichever folder the run starts in; `BRUINET_VOICE_LIBRARY` names
another. A clip is Opus at 32 kbit/s, about a twelfth of its WAV, because each one stays in the repository's history;
ffmpeg needs libopus for it.

A recording's `.timeline.json` and `record_video` say what it did:

```text
Speech: 46 lines, 45 reused, 1 asked (38 characters)
```

With `BRUINET_VOICE_REUSE=1` a line found nowhere fails the recording instead of being paid for.

`bruinet voice` goes through the lines of a test project's scripts without recording (`--project <folder>`, default
the current one):

| Command | What it does |
| --- | --- |
| `bruinet voice list` | lists the lines with no clip and their characters; exit 1 when there are any |
| `bruinet voice fill` | adds what the local cache holds, for free |
| `bruinet voice buy` | as `fill`, and buys the rest; asks first, `--yes` skips the question |
| `bruinet voice prune` | deletes the clips no script says any more; asks first, and refused when a script has errors |
| `bruinet voice index` | writes `speech-clips.md` beside the scripts: per video, each line, where it is said, and its clip |

The clip names are hashes, so `index` is how a person sees which clip says what. Run `fill` and `index` after
recording and commit the lists with the clips; a reworded line changes its row.

## Azure Speech

Azure AI Speech, the service with a named neural voice for each language and region, speaks the lines when a
script, `BRUINET_VOICE` or the IDEs' Voice setting names `azure-speech-service:<voice>`: the voice's name as
the service gives it, after the prefix. A neural voice (`azure-speech-service:nl-NL-FennaNeural`) and a MAI voice
(`azure-speech-service:en-GB-Emily:MAI-Voice-2.1`, the model after a colon) are named the same way; the name goes
to the service whole, and its first two parts are the language. It is the second cloud voice: the same voice
every time, billed per character with a free tier (the service's pricing page has the current prices).
`azure:` names stay Azure OpenAI's.

```markdown
| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-GB-Emily:MAI-Voice-2.1 |
| Instructions | narrator |
```

`Instructions` is a **style**, not free text: `narrator`, `educational` or `audiobook` suit a voice-over, and
Emily and Harry (`en-GB-Harry:MAI-Voice-2.1`) both have them. Once the voices list has been loaded (the
Presenter's **Load voices**), the script check warns, as VID030, when the voice lacks the style. Use
`MAI-Voice-2.1`, not `-Flash`, for a video: the long-form model's fidelity matters there, its latency does not.
The MAI voices are in public preview, with no service-level agreement; a video that is published should use a generally
available neural voice, named the same way.

The settings are the `azureSpeech` object of the same `voice.secrets.json`, found in the same places, beside the Azure OpenAI
voice's `azureFoundry`; saving one never changes the other:

```json
{
  "azureSpeech": {
    "endpoint": "eastus2",
    "key": "<the Speech resource's key>",
    "voice": "en-GB-Emily:MAI-Voice-2.1",
    "sampleRate": 24000
  }
}
```

The endpoint is a region (`eastus2`), the resource's URL, or a URL pasted with a path (the path is dropped).
`sampleRate` is `24000` (the default, the Azure OpenAI voice's rate) or `48000`; anything else is refused.
`BRUINET_SPEECH_*` override the file. The key goes only into the `Ocp-Apim-Subscription-Key` header. A line is
asked for once, as for the other voice; the clip's name holds the service, the voice, the style, the sample rate
and the text. With no voice named, Azure OpenAI is used when it is set up, else Azure Speech, else a Windows
voice. A named Azure Speech voice fails when it has no settings, and when the service answers 401 (the key is wrong or
belongs to another region), 400 (check the voice's name) or stays busy after a few asks.

## Touch Marks

The video shows what the test pressed, the same way on Windows, Android and in a browser: the
app is not changed and nothing moves a pointer (AD-005). While a scene records, each action the
test runs is logged with its target's bounds, taken just before it runs, into the scene's
`timeline.json` (`interactions`). The marks are drawn from that log when the video is made, so a
tap's ring can close in a quarter of a second *before* the tap, while the screen still shows
what is about to be pressed.

| The test | The video |
| --- | --- |
| a tap, a toggle, a choice in a list or picker | a ring closes onto the control, then a dot and a ripple; the control is outlined |
| a double tap, a long press | two ripples; a ring growing while the press is held |
| a swipe, pull to refresh | a dot travels the swipe's way with a fading trail, then an arrow |
| text set or cleared | the field is outlined, with a keyboard chip (the text itself shows in the app) |
| Enter, Back, the flyout menu | a chip in the bottom-right corner: `⏎ Enter`, `← Back`, `☰ Menu` |
| a keyboard shortcut (`PressKeys` on a WPF or WinForms control) | its keys, large, at the bottom in the middle for a second and a half: `Ctrl  +  Shift  +  N`, `F5`, `Ctrl  +  K   then   Ctrl  +  C` |

Each mark is the colour (`TouchColor`, the settings, `BRUINET_TOUCH_COLOR`, else Exact red
`#E8111E`) over a white stroke and a dark halo, so it reads on light and dark pages, and is sized
from the video's height. `Touches | outline-only` draws only the outlines and chips; `off` none.

`Touches | pointer` is for a desktop app, where a ring over a control is a phone's idiom and hides the word
being clicked. The same log draws a mouse pointer:

| The test | The video |
| --- | --- |
| any action on a control | the pointer glides to it in the half second before, fast then slow, and its tip arrives as the action runs. It stays there until it leaves for the next, at least a fifth of a second |
| a click, a toggle, a choice | a small ring opens from the pointer's tip, in the colour; twice for a double click, growing while a press is held |
| text set or cleared | the pointer clicks into the field; the keyboard chip shows as before |
| a swipe | the pointer drags from the swipe's start to its end |
| Enter, Back, the flyout menu | the chip in the corner, as before |

No outline is drawn, and the tip lands a little under the control's middle so the arrow falls below its text.
The pointer first shows when a scene's first action is near, coming from the middle of the picture. Nothing
moves the real mouse (AD-005): like every mark, the pointer is drawn when the video is made, so a recording
made with rings gets a pointer by changing the field and stitching again.

The marks are drawn into the made video only: a kept scene's `video.mp4` stays clean, and
`Touches` and `TouchColor` are not part of a scene's hash, so changing them needs no new
recording, only **Stitch** again. Scrolling to a control is not marked. Drawing needs an ffmpeg
with libass (`ffmpeg -filters` lists `subtitles`); without it, the video is made unmarked, with
a warning.

## What You Get

In the Recordings folder (for a script under `VideoScripts`, its folder in `VideoOutput`:
[A Video's Folder](#a-videos-folder)), for a script `how-todo-works.video.md`:

| File | Holds |
| --- | --- |
| `how-todo-works.mp4` | the scenes joined, the voice laid in, a chapter per scene; a new recording replaces it |
| `.srt` | the captions: a cue per spoken line, and one after a failed step. A line of more than 84 letters is cut into pieces of at most 84, at the end of a sentence where there is one; a piece starts when its first word is said, or else gets its share of the line's time by its letters |
| `.timeline.json` | each scene's steps (start, end, result, message), lines and interactions, on the video's clock |

The video is made when the last scene of the script has run; a failed scene is recorded as it
happened and marked in the timeline. A scenario recorded on its own is named after it. A run that keeps its
scenes (`BRUINET_RECORD_KEEP`) makes no video: it says where the scenes are, and `bruinet video stitch` makes it.

Kept scenes (Narrator mode, or `BRUINET_RECORD_KEEP`) stay in `<script>.scenes\scene-NN`: the
scene's `video.mp4`, its spoken lines and its `timeline.json`, which holds what the scene was
recorded from. A scene whose lines, steps, voice, beat, pause or `Say` changed since is out of date.

## A Video's Folder

A video can have a folder of its own: the documents a person reads, and one `*.video.md`, which is what the maker
reads.

```text
Shop.UITests/
  VideoScripts/
    migrate-an-app/
      010-Brief.md                 why, for whom, the one idea, the claims
      020-Script.md                the words
      030-Storyboard.md            the storyboard: the list of shots by act, written by `bruinet video shots`, and what is about the whole
      migrate-an-app.video.md      what the maker reads: per shot what is seen, heard, shown and how it is made
      030a-a-shop-on-web-forms.md  a page per shot, written by the same command
      shots/                       the shots' pictures, written by the same command
      pictures/
  VideoOutput/
    migrate-an-app/
      migrate-an-app.mp4, .srt, .timeline.json, .timeline.html, .script.json
      migrate-an-app.frames/       the pictures of --png
      migrate-an-app.scenes/       the kept scenes
```

- **The folder is the video.** Every `bruinet video` command that takes a script (`check`, `slides`, `stitch`,
  `revoice`, `review`, `images`, `settings`, `shots`) takes its folder too: a folder that holds one `*.video.md` is
  that script. A folder with none, or with more than one, is an error that names the folder and what it holds. The
  video's name stays the script's: `migrate-an-app.video.md` makes `migrate-an-app.mp4`.
- **The brief** is `<name>.brief.md` beside the script, or `010-Brief.md` in the same folder when it holds no other
  script ([The Brief](#the-brief)): a folder of several scripts gives none of them its `010-Brief.md`. The other
  numbered documents are for people; the maker does not read them.
- **A video of no suite** lives in `.videos` at the repository's root, a folder per module
  (`.videos/test/test-pyramid/`): a video of slides alone needs no suite to record it. A scene is recorded only by the
  suite whose scenarios it runs, so a video with scenes stays in that suite's `VideoScripts`.
- **What is made goes to its own folder.** A script anywhere under a folder named `VideoScripts` or `.videos` writes to
  `VideoOutput/<the same path>` beside that folder: the video, the captions, the timeline, the pictures, a
  draft, the review page and the kept scenes. Nothing made is written among the scripts, except the shot pages. A
  folder that is named still wins: `--out`, `--recordings`, `BRUINET_RECORD_DIR`, the editor's or the Presenter's
  Recordings folder. A recording by a test run and a `stitch` from the command line use the same rule, so the scenes
  one keeps are where the other looks. A reel under `VideoScripts` goes to `VideoOutput` too.
- **A script elsewhere** writes where it did: `TestResults/recordings`.

### Finding A Video

`bruinet video list [<folder>]` lists every video under a folder, the repository the current folder is in when none
is named: each `*.video.md`, each `*.reel.md` and each brief whose script is not written yet, with its title and its
brief's kind and state, under its chapter. A chapter is one of Bruinet's modules, in this order: Test, Spec, Develop,
Migrate. A video's chapter is its brief's `Chapter` field; else the first folder under `.videos`
(`.videos/test/…` is `Test`); else `Migrate` for a video under a migration's record (a folder above it holds
`.migration`); else `Test`. A `Chapter` that is no module comes after the modules. Build output, test results, `VideoOutput` and caches (`CACHEDIR.TAG`, `pyvenv.cfg`) are
skipped. `--index` writes the same, without the states, as a table in `.videos/index.md` to commit: a state changes at
every step, a video's place does not. `--check` exits 1 when that file is not what `--index` would write.

### The Storyboard and a Page Per Shot

`bruinet video shots <script or folder> [--recordings <folder>]` writes the storyboard of a script beside it: the
list of all shots in `030-Storyboard.md`, a page for every part, named by a letter in the video's order and the
part's title (`030a-a-shop-on-web-forms.md`, `030b-nobody-dares-to-switch.md`; after `z` come `za`, `zb`, so the names
still sort), and each part's picture in `shots/` (`shots/030a-a-shop-on-web-forms.jpg`). They are Markdown, so they
read in an editor, in a pull request and on the forge, and what a person looks at to judge a shot before the video
is made: the list for the whole, the page for one shot.

| Where | What it holds |
| --- | --- |
| The list, in `030-Storyboard.md` | the count of shots, their seconds added up, how many are real and drawn; then the shots by act, each with its letter, title (a link to its page), beats and seconds, its picture, and the rows below but the act and the seconds |
| A shot's page | `Shot b of 25`, with All shots, Previous and Next; its picture, 960 wide; **Act**, its act and beats; **Seconds**; **Seen**, its `Seen` sentence; **Heard**, the words (a slide's line; a scene's intro, its steps' `Say` and its outro); **Made**, its kind and whether it is real or drawn; **Shows**, each claim its `Claim` names, with the brief's sentence; **Made with**, its own fields as the script writes them; and a scene's steps |

**The acts and the beats come from the words.** The command reads the words file beside the script (`020-*.md`): a
beat is a numbered heading (`### 7. The turn`, or `## 3a. The screen`), its words are its quoted lines (`> `), else
its plain lines, and its act is the unnumbered `##` heading above it. A part has every beat it says a sentence of: a shot
that joins two beats shows both (`beats 3a, 3b`), a beat spread over two shots is in both, and a line of the words
that is not said (`On screen: …`) is passed over. A part that says no beat is in the act of the part before it. A beat
of which no part says a sentence is a warning: the words and the maker's file have drifted apart. With no words
file the list has no acts.

**Real or drawn.** A part is real when it is recorded or reads what is there: a scene, or a slide with a `Still`, a
`Run`, an `Output`, a `Data` or a `Source`; **Made** says which (`Table, real: read from README.md`). Any other part is
drawn for the video (`Statement, drawn`).

**The storyboard is written by hand around its list.** The list stands between two comment lines, which the command
writes; everything outside them is the storyboard's own (what comes back, what the maker lacks, the questions) and is
kept. A storyboard without the lines gets the list at its end, with a warning; a folder without a storyboard gets one
with a short head.

**A part that cannot be made yet still has its page.** A script is written before everything it shows is there. A
part with an error of its own (a picture that is not there, `VID042`; a drawing's part or word, `VID041`, `VID045`;
a scene without its scenario, or with a scenario or step that is not found, `VID004`, `VID011` to `VID013`) gets a
page with no picture, a **Not made yet** row with the error's words, and its text; the command says so as a warning.
Any other error stops the command, and nothing is written.

**A link to a page that is gone.** A page's name holds its letter and its title, so a shot that is joined, moved or
renamed gets another name. The command reads the Markdown documents beside the script and warns of each link to a
shot's page that it did not write.

The pages, the list and `shots/` are written, not kept by hand, and are committed with the script: each page starts
with a comment that says so, running the command again writes them all again, and a page of a part that is gone is
removed (only a page that carries the comment; a file of your own with such a name is left), with its picture: the
command owns `shots/`. A file whose content is the same is not written again, and a picture is the same bytes when
its part is the same, so a run changes only what changed. The pages of the older HTML form (`040*.html`, with the
comment) are removed. A recording is on the machine it was made on: where a scene, or a slide's `Still`, has no kept
recording here, the picture in `shots/` is kept, and **Made** says it is an earlier run's, unless its page says that
picture was a card that stood in.

No voice is asked, so the storyboard is made without a key and without a cost: look at the shots with this command,
not with `video slides --draft`, which speaks every line. The seconds are then the check's, from the words, and
marked `about` (`at least` for a scene); once the video is made with the same parts they are the made video's. A
slide that moves shows how it stands with every part in, and the first of its `Pictures`, as a draft does.
### A Thumbnail

`Outputs | thumbnail` writes a frame from a quarter of the way in. For a video site or a page, `bruinet video
thumbnail <video>` takes the frame at a moment you choose (`--at 0:05`, the default), lays a title over it in the slides'
letters and accent (`--title`: the one idea, not the product's name; none when left out) and writes a 1280×720 PNG beside the video,
`<name>.thumbnail.png` (`--out` for another place). It needs the slides' drawer, as slides do.

## Reels

A reel (`*.reel.md`) is one video from several suites: its own slides, and the kept scenes of
video scripts in other suites, in the order it lists them. Nothing is run; each suite records
its script first with `BRUINET_RECORD_KEEP=1`, and the reel joins what they kept (AD-047).

```markdown
# Reel: The app and the website

| Field | Value |
| --- | --- |
| Voice | azure:coral |

## Slide: One product, two screens

| Field | Value |
| --- | --- |
| Layout | Title |

## Scenes: Exact.Construction.UITests › contacts-live.video.md

## Scenes: TestWeb/Bouw7.UITests › contacts-web.video.md

| Field | Value |
| --- | --- |
| Recordings | ../TestWeb/TestResults/recordings |
```

| Part | Means |
| --- | --- |
| `# Reel:` | the video's title |
| `Voice` | required (`VID051`): every scene must have been recorded in it (`VID056`); the slides are said in it |
| `Instructions`, `Beat` | a cloud voice's tone and the beat (ms) for the reel's slides |
| `## Slide:` | a slide as in a video script; its picture, data and `slides.css` relative to the reel |
| `## Scenes: <suite> › <script>` | every scene of that script, as kept (`>` works for `›`). The suite folder is found beside the reel, else at the repository's root; the script is its path in the suite, else the first file of that name in it outside `bin` and `obj` |
| `Recordings` | under a `Scenes` part: the suite's Recordings folder, relative to the reel, environment variables expanded |
| `Beside` | under a `Scenes` part: another Recordings folder with the same script's kept scenes, or up to three with a semicolon between; each scene is shown next to its namesakes from there ([One Scenario On Two Apps](#one-scenario-on-two-apps)) |
| `Labels` | with `Beside`: a name for each picture with a comma between, the part's own first |

A `Scenes` part takes its scenes from `<Recordings>\<script>.scenes\scene-NN`. Recordings is the
part's field, else `BRUINET_RECORD_DIR`, else `TestResults\recordings` at the suite's repository
(where the IDEs and Presenter record). A scene that is not kept stops the reel (`VID055`), as does
a script with errors (`VID054`). A slide of a script that has `Data` is drawn again from its file;
its other slides are taken as kept.

```powershell
bruinet video check showcase.reel.md
bruinet video reel showcase.reel.md --out showcase.mp4
```

The video, `.srt` and `.timeline.json` are made as for a script, a chapter per slide and scene,
numbered in reel order; the reel's slides are drawn into `<video>.reel` beside it. Without
`--out` the video is `<reel>.mp4` in `TestResults\recordings` of the reel's repository. Scenes are
scaled to the size of the first; start with a slide for 1080p.

### One Scenario On Two Apps

A script says nothing about which app it is recorded on. To show one scenario on two apps, an old one and its
replacement, record the same script once for each, each run with its own `BRUINET_RECORD_DIR` and
`BRUINET_RECORD_KEEP=1`. A reel then takes the script from both folders.

One after the other, with two `Scenes` parts of the same script:

```markdown
## Scenes: Flaskr.UITests › register.video.md

| Field | Value |
| --- | --- |
| Recordings | recordings/old |

## Scenes: Flaskr.UITests › register.video.md

| Field | Value |
| --- | --- |
| Recordings | recordings/new |
```

Or in one picture, with `Beside`:

```markdown
## Scenes: Flaskr.UITests › register.video.md

| Field | Value |
| --- | --- |
| Recordings | recordings/old |
| Beside | recordings/new |
| Labels | The old app, The new app |
```

The recording from `Recordings` is on the left and owns the clock: its lines, captions and chapters are the
scene's. Both start together and neither is cut: the scene lasts as long as the longer one, and the shorter one's
last picture is held. Each recording's touch marks are drawn on its own picture, at its own times; the same clicks may
be a moment apart ([the times](#one-scene-on-two-apps-in-a-script)). A scene's `Crop:` in the script is shown here too,
on every picture alike. A slide of the script is not compared. A
scene that is not kept in the `Beside` folder stops the reel (`VID055`). Drawing the picture needs the slide
drawer, as a slide does.

`Beside` may name up to three folders with a semicolon between, for one scenario on three or four screens:
`| Beside | recordings/android; recordings/windows; recordings/ios |` with
`| Labels | Browser, Android, Windows, iOS |`. The pictures are then a grid of two by two, each under its label, in
the order named, the part's own top left. As with two, the part's own recording owns the clock and the shorter ones
hold their last picture. Each folder must have the scene kept: a head that cannot be recorded here (iOS needs a Mac)
is recorded where it can be and its folder copied beside the others.

### One Scene On Two Apps In A Script

A reel takes all of a script's scenes. A video is one script, and it may show a single scene on two apps among its
other parts. The scene says so with `Compare:` and the two labels, and nothing else: no app, no host, no second
script and no folder (AD-067).

```markdown
## Scene: On both apps

Scenario: Features/catalog.feature.md#Delete-a-product
Compare: The old app, The new app
Crop: 0% 24% 100% 76%
```

Record the script twice, once for each app, each run with `BRUINET_RECORD_KEEP=1` and its own
`BRUINET_RECORD_DIR`. A run that records a script with a `Compare:` scene keeps its scenes and makes no video: it has
one app's recording only, and says so. Then stitch, and give the second folder there:

```
bruinet video stitch <script> --recordings recordings/old --beside recordings/new
```

- The recording of `--recordings` is on the left, under the first label, and owns the clock: its lines, captions and
  chapter are the scene's. The recording on the right is the scene of the same script, the same number and the same
  title in the `--beside` folder (`bruinet video revoice` takes `--beside` too).
- Without `--beside` the stitch stops and names the scene. With it, a scene that is not kept in that folder stops the
  stitch, naming the scene and the folder. Half a comparison is never made.
- `Compare:` together with `Beside:` is an error: the other half of the picture is given once.
- `Stacked: yes` puts the second recording below the first, each in a box the picture's whole width (1488 by 408),
  the labels at the left. It is for a wide, low part: side by side a part is never wider than 896, so its width
  binds; stacked its height does. The author chooses, since the words may say "on the left": nothing changes by
  itself when a `Crop:` changes. The stitch warns when the other arrangement would show the recordings a fifth
  larger. `Stacked:` without `Compare:` is an error.
- A draft (`bruinet video slides --draft` or `--skip-scenes`) shows a card for the scene, as for any scene.
- Drawing the picture needs the slide drawer, as a slide does.

`Crop:` is for any scene, compared or not: only that part of the recorded picture is shown (left, top, width and
height, in percent of the picture), fitted into the frame, or into its box, as the whole picture would be. In a
compared scene both recordings are cropped alike. A value that is not four percentages inside the picture, or keeps
less than 5% of it either way, is an error of the check. A mark on what was cut away is not drawn. `Crop:` is read
when the video is made, like `Speed`: changing it needs a new stitch, not a new recording.

A scene with a file or a drawing `Beside:` it may have a `Crop:` too: the part is cut out of the recorded picture
first and fitted into the left of the picture as a whole picture is, so the pane is never cut. The left is 1180
wide, so a part that is wide and low leaves bands above and below it; cut the width too to make the app larger. In
such a scene a mark on what was cut away is still drawn, outside the part: cut where nothing is touched.

**The marks.** Each recording's touch marks are drawn in its own box, from its own log: the same ring, pointer or
outline as in any scene, at the times that recording did them. A key's chip is the left recording's. A compared
scene is not zoomed, and `Focus` dims round the left recording's actions only.

**The times.** The two recordings are two runs, so they have two clocks (AD-024). Neither is sped or cut. One thing
is done to bring them together: when both ran the same steps and the right recording reaches a step before the
left one does, its picture is held there until the left one starts that step. So the right one never runs ahead at
a step's start. It is not pulled forward: when the right app is the slower one it stays behind, and within a step
each click comes when its own run made it. The same clicks may therefore be a moment apart; say "the same clicks",
not "at the same moment". A step's `Speed` is the left recording's and plays both pictures faster together.

## Recorders

| App | Recorded with | Note |
| --- | --- | --- |
| MAUI (Windows), WPF, WinForms | Windows.Graphics.Capture | records the window while it is covered; a minimized window gives no frames; Windows draws a yellow border around it |
| A Chromium page (Playwright, Blazor) | Chromium's screencast | headless or not |
| Android | `adb shell screenrecord` | restarted every 3 minutes and joined; a join may miss a fraction of a second |
| A monitor, or an area of one (a suite whose fixture or driver is `IRecordable` and answers `RecordingTarget.Monitor`, with or without a `Crop`) | Windows.Graphics.Capture | for an app of several windows, or one whose menus, dialogs and consoles belong in the picture: it records whatever is on that part of the screen, so the app has to be in front. A `Crop` of the monitor's work area leaves the taskbar out |
| An area with no monitor named (`Monitor(0, crop)`) | ffmpeg's screen region | the last resort: it records whatever covers the area |

Recording is not input (AD-005): no recorder focuses, activates or moves the app.

The recorders a suite cannot reference (`Bruinet.Narrator.Windows` for the Windows voices, the window recorder) are
looked for in `BRUINET_RECORDERS`, and when it is not set in a `recorders` folder beside the running program: the
command line's own, so `bruinet video slides` speaks with a Windows voice.

### Recording The Screen

A window recording shows one window. An app of several windows, or one whose point is what it starts (a
console, a browser), is recorded as a person sees it: the monitor it is on. `DesktopStage` (`Bruinet.FlaUI`)
is what such a suite's fixture uses:

```csharp
public sealed class MyAppFixture : WpfTestFixtureBase, IRecordable
{
    public MyAppFixture()
    {
        Stage = DesktopStage.ForWindow(() => Context.Driver.CurrentWindowHandle);
        Stage.Place(new Size(1920, 1080));
    }

    public DesktopStage Stage { get; }

    // The part of the monitor the app covers: its menus and dialogs are in the picture.
    public RecordingTarget? RecordingTarget => Stage.Frame();
}
```

| Member | Does |
| --- | --- |
| `Maximize()`, `IsInFront` | the app as large as its monitor, and whether it is the window in front. The stage does not bring it there: Bruinet's Windows layer takes no foreground and sends no input (AD-005). An app started shown (`BRUINET_AUT_WINDOW=shown`) usually is in front; a suite that must make sure does so in its own fixture |
| `Place(size)`, `Frame()` | a fixed size for the app's window, as it is seen, at the corner of its monitor's work area, and that part of the monitor as what to record: the same picture on every machine, 1920 by 1080 for a full HD video. A size the monitor cannot hold, or the app will not take, fails saying so |
| `WorkArea()` | what to record when the size does not matter: the app's monitor without the taskbar, in screen pixels |
| `Scale` | the monitor's display scaling: 1 at 100%, 1.25 at 125% |
| `DesktopStage.MoveTo(window, bounds)` | puts a window of another app inside the picture, without bringing it forward |
| `WindowsOfOtherApps()`, `DesktopStage.Windows()` | the visible windows of other processes, front first, with title and process: how a step finds the console the app opened. One read about now; the step waits with its own poll |
| `DesktopStage.Close(window)` | asks such a window to close when the scene is over |

An app the suite did not build is started with `CleanEnvironment = true` on its context options
([WPF](../platform-guides/wpf.md), [WinForms](../platform-guides/winforms.md)). Whatever is on that monitor is
recorded, so nothing else should be: notifications off, and no other window in front of the app.

A video is the screen's pixels. On a monitor at 125% a 1920 by 1080 picture holds what a 1536 by 864 screen
holds, and its text is a quarter larger than a viewer expects of full HD. A recording of a monitor says so in
its timeline's `warnings`; the size itself is right. For the usual look, record on a monitor (or a virtual
machine) at 100%.
