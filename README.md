# PlantUML.Net

Draws PlantUML diagrams as SVG in .NET, with no Java, no Graphviz and no server.

This library is not connected with the PlantUML project.

```
dotnet add package Sonatique.PlantUml
```

It needs .NET 10 and no other package.

## Example

```csharp
using Sonatique.PlantUml;

var source = """
    @startuml
    Alice -> Bob : Hello
    Bob --> Alice : Hi
    @enduml
    """;

try
{
    var svg = PlantUmlDiagram.ToSvg(source);
    Console.WriteLine(svg);
}
catch (PlantUmlException e)
{
    Console.Error.WriteLine($"Line {e.Line}, column {e.Column}: {e.Message}");
}
```

`ToSvg` also takes a `CancellationToken`. A canceled call throws `OperationCanceledException`. There is no time limit
of its own, so pass a token with a timeout if the text comes from others.

## What is drawn

Eight kinds of diagrams. The library knows a large part of what PlantUML 1.2026.10 reads in them, but not all of it.

**Sequence diagrams**

- Participants of all eight shapes, with `as`, `order`, a colour, a stereotype or a text in `[ ]`. Boxes, also inside
  each other. `create`, `destroy`, `hide unlinked` and `hide footbox`.
- Messages with their arrow heads, line styles and colours: to the sender itself, from and to the border (`[->`, `->]`,
  `?->`), to several receivers (`A -> B & C`), slanted (`A ->(20) B`), and side by side (`& B -> C`).
- `activate`, `deactivate`, `return` and `autoactivate`, with the short forms `++`, `--`, `**` and `!!`. `autonumber`
  with several levels and a format.
- Groups: `alt`, `opt`, `loop`, `par`, `par2`, `break`, `critical`, `group` and `partition`. `ref over`.
- Notes at a message, at one or more participants or across all of them, also as `hnote` and `rnote`.
- Dividers (`== x ==`), delays (`...`), spaces (`|||`), and anchors with a measure (`{a} <-> {b} : 10 s`).

**Activity diagrams**, in the new syntax only

- Actions in all shapes (`:x; <<input>>`) and as a list (`- x`). `start`, `stop`, `end`, `kill`, `detach` and connectors
  (`(A)`).
- `if` with `elseif`, `switch`, `while`, `repeat` with `backward`, `break`, and `label` with `goto`.
- `fork` and `split`, also with `end merge` or `end fork {and}`. Swimlanes.
- Arrows with texts, colours and line styles. Notes. The frames `partition`, `group`, `package`, `rectangle` and `card`.

**Class and object diagrams**

- All kinds of classes (`class`, `interface`, `enum`, `struct`, `circle`, `diamond` and so on), `object`, `map` and
  `json`. The elements of the other kinds after `allowmixing`.
- Members with their visibility, `{static}`, `{abstract}` and separators. Type parameters, `extends`, `implements`, and
  stereotypes with a spot.
- Links with their ends, labels, cardinalities, qualifiers, directions, colours and line styles. Links to a member
  (`A::x --> B`), association classes (`(A, B) .. C`), lollipops (`foo ()- A`) and `constraint on links`.
- Packages, namespaces and other frames, `together` and `set separator`.
- Notes at an element, a member, a frame or a link.

**State diagrams**

- States with descriptions, states in states, concurrent regions (`--` and `||`), and `frame`.
- `[*]`, `[H]`, `[H*]`, choices, forks, joins, bars (`==x==`), entry and exit points, pins and expansions.
- Transitions with labels, directions, colours and line styles. Notes. `map` and `json`.

**Use case, component and deployment diagrams**

- All symbols from `actor` to `usecase`, their short forms (`[x]`, `(x)`, `:x:`, `() x`), and texts of several lines.
- Symbols as frames, `together`, and ports (`port`, `portin`, `portout`). `archimate` without its icons, `map` and
  `json`.
- Links with their ends, labels, cardinalities, directions, colours and line styles. Notes.

**All kinds**

- `title`, `header`, `footer`, `caption`, `legend`, `mainframe` and `scale`.
- The colours of an element and its parts (`#pink;line:red;text:blue`), and `skinparam` for colours, fonts and the width
  of lines.
- `left to right direction`, `skinparam linetype ortho` and `polyline`, and `hide`, `show`, `remove` and `restore` by a
  name, a stereotype, a tag or `@unlinked`, in all kinds but sequence and activity diagrams.
- `newpage`, in all kinds but activity and state diagrams, as in PlantUML.
- Comments, and of the preprocessor: variables (`!$x = 1 + 2`, `!$x ?= "value"`), also with JSON values and their paths
  (`$x.name[0]`), macros with and without parameters (`!define NAME value`, `!define NAME(a) text`, `!definelong`),
  `!undef`, `!assert`, conditions (`!if`, `!ifdef`, `!ifndef`, `!elseif`, `!else`), loops (`!while`, `!foreach`),
  functions and procedures (`!function`, `!procedure`), parts that are used again (`!startsub`, `!includesub`), files
  that your program gives (`!include`), and most built-in functions, such as `%upper("a")`.
- A diagram inside a text: the lines from `{{` to `}}` in a note, a title, the body of a class and so on, up to three
  deep.

## Marks in texts

A name, a message, a member, a note or a title can hold PlantUML's marks:

- `**bold**`, `//italic//`, `""monospaced""`, `--struck--`, `__underlined__` and `~~waved~~`.
- `<b>`, `<i>`, `<u>`, `<s>`, `<w>`, `<color:red>`, `<back:yellow>`, `<size:20>`, `<font:serif>`, `<sub>`, `<sup>`,
  `<plain>`.
- Headings (`= x`), lists (`* x`, `# x`), rules (`----`, `====`, `....`, `____`, `-- x --`), tables (`|= a | b |`),
  trees (`|_ x`) and `<code>` blocks, each at the start of a line.
- The icons of Open Iconic (`<&heart>`) and characters by their number (`&#8734;`, `<U+221E>`).

A pair such as `**` must open and close on one line. A tag that is not closed counts to the end of its line. A `~`
before a mark keeps the mark as it is written. A tag that is no mark is drawn as text, for example `List<String>`.

## What is refused

A diagram is never drawn in part. What the library cannot draw ends in a `PlantUmlException`. Its `Message` is the
reason. `Line` and `Column` give the place in your text, counted from 1. Both are 0 when the reason has no place.
Refused are:

- other kinds of diagrams (mind maps, Gantt, timing, `@startjson` and so on), and activity diagrams of the old syntax
  (`(*) --> "a"`);
- `!theme`, `<style>`, and functions of the preprocessor whose result is not that of the text alone, such as
  `%date()`;
- pictures (`<img:...>`, `<qrcode:...>`), sprites, emoji (`<:smile:>`) and formulas (`<math>`, `<latex>`) in a text;
- a block without its end, such as `loop` without `end`, and a second diagram in the same text;
- statements that PlantUML reads but does not draw, for example a participant that gets another kind after its first
  message, or an arrow with two texts (`then (yes)` and then `-> x;`).

There are limits: 50,000 characters for a diagram, 4,096 for one of its texts, 2,000 elements, 500 links or messages, 32
levels of nesting, and 8,192 pixels for a side of the picture. A diagram that needs too much work to lay out is refused
too. In nested packages this begins at about 200 elements with 400 links. A diagram inside a text counts against the
limits of the one around it, and a mistake in it refuses the whole text.

## Good to know

- Class, object, state, use case, component and deployment diagrams are laid out with the rules of dagre, not with
  Graphviz. The elements, texts and links are those of PlantUML, but they stand at other places. A label stands beside
  its own line where there is room. A line can still run through a label or an element, above all where there are many
  links.
- Where this page compares these diagrams with PlantUML, it means PlantUML with its built-in layout
  (`!pragma layout smetana`), not with Graphviz.
- The pages of a diagram stand below one another in one SVG. PlantUML writes a file for each page.
- Some settings of the look are passed over without a word: `skin rose`, `!pragma`, a `skinparam` for one stereotype
  (`BackgroundColor<<a>>`), and each `skinparam` that the library does not know, such as `shadowing`, `roundCorner`,
  `handwritten`, `monochrome` or `wrapWidth`.
- A `skinparam` between two messages or two actions counts for the whole diagram, not only for what comes after it.
- Of a gradient (`#red/blue`) only the first colour is drawn.
- `hide` and `remove` with a name that is not in the diagram change nothing, as in PlantUML. `hide [A]` does not hide
  the component `[A]`, but `hide A` does.
- A `goto` to a later `label` or to another swimlane shows no arrow, as in PlantUML.
- The label of a link between a note and an element is drawn. PlantUML leaves it out. Some other texts are drawn too for
  which PlantUML shows an error.
- The room for a text is measured with the Liberation fonts, on every computer. The SVG names its fonts and does not
  hold them, so the letters can look a little different on a computer without them.

## No files, no network

The library reads no file and no address. For an `!include` your program gives a function, which gets the name of a file
and returns its text: `PlantUmlDiagram.ToSvg(source, include)`. The names come from the author of the diagram: the
documentation of `ToSvg` says which ones to turn down, and has a function to copy that gives only the files of one folder.
Without the function an `!include` is refused in every form.

The SVG has no script and no links. An address written as `[[...]]` is never opened. In a text its label is drawn blue
and underlined, but not as a link; in other places it is left out.

The SVG text does not depend on the culture, the machine or the installed fonts. Several threads can draw at once.

## Origins

The library began with the code of CanvasNet. Parts of it are ported from PlantUML, from dagre-d3-es (derived from
dagre, graphlib and dagre-d3) and from lodash. The table of text widths comes from the Liberation fonts, and the icons
come from Open Iconic. `NOTICES.md` in the package names the versions, the copyrights and the licences.

## Licence

MIT.
