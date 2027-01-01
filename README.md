# PlantUML.Net

Draws PlantUML diagrams as SVG in .NET, with no Java, no Graphviz and no server.

This library is not connected with the PlantUML project.

```
dotnet add package Sonatique.PlantUml
```

There is no package on nuget.org yet: `dotnet pack src/Sonatique.PlantUml -c Release` builds one from this repository.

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
- Comments, and the language of PlantUML's preprocessor, which the next part lists.
- A diagram inside a text: the lines from `{{` to `}}` in a note, a title, the body of a class and so on, up to three
  deep.

## The preprocessor

The lines that start with `!` are worked out before the diagram is read, as in PlantUML:

- Variables: `!$x = 1 + 2`, and `!$x ?= "value"` for one that has no value yet. `!global`, `!local` and `!undef`. A
  value is a whole number, a text or JSON, which can take several lines, and `$x.name[0]` is a path into it.
- Macros: `!define NAME value`, `!define NAME(a, b="x") text`, and `!definelong` for several lines.
- Conditions: `!if`, `!ifdef`, `!ifndef`, `!elseif` and `!else`. Loops: `!while`, and `!foreach` over a list or the
  names in an object.
- `!function` and `!procedure`, with defaults (`$a=1`), arguments by their names (`$p(1, $b=2)`), `!unquoted` and
  `!final`.
- Parts that are used again (`!startsub`, `!includesub`), and files that your program gives (`!include`,
  `!include_once`, `!include_many`).
- `!assert`, `!exit`, `@pause`, `@unpause` and `@append`. `!log` and `!dump_memory` are read, and write nothing.
- Most built-in functions, such as `%upper("a")`, `%splitstr("a,b", ",")` or `%json_add($x, "name", 1)`.

What to know:

- There are only whole numbers, as in PlantUML. A number with a full stop is a text here, so `1.5 + 1` is `1.51`, and
  `10.5 > 9.5` is not true. PlantUML loses the digits before the full stop.
- `!else if x` is an `!else` with a remark, as in PlantUML. The word is `!elseif`.
- A mistake in a function, a procedure or a macro has the line in it, not the one of the call. A mistake in what a
  function or a macro of one line gives has the place of the call. A mistake in a file has the line of its `!include`,
  and the message names the file and the line there.
- Lines that are passed over without a word, as in PlantUML: a line of the diagram inside a `!function`; what stands
  outside `@startuml` and `@enduml`, so all diagrams of an included file but the first (`!include a.puml!NAME` takes
  another one); a second `!include` of the same file (`!include_many` takes it again); all lines behind an `@pause`
  without its `@unpause`; a header between two `---` at the start; what stands between two comments in one line
  (`/' a '/ A -> B /' b '/`); and the lines of a `!foreach` over a name without a value, a number or a text.
- Words that are passed over in the same way: those behind `!else`, `@pause`, `@startuml`, `@enduml` and the end of a
  block (`!endif x`); those behind the name of an `!ifndef` (`!ifndef A && B` asks only for `A`); a name without a value
  and the second name behind `!undef`; an `!endfunction` or `!endprocedure` that ends nothing; and the name in
  `!include a.puml!NAME` when the file has no `@startuml`. An `!if` whose last branch is drawn needs no `!endif`.
- A name without a value is a text, so `!if $nope` holds, and `!if $nope == 1` does not. A key that is not in a JSON
  value (`$o.nmae`) and `%get_variable_value("$nope")` give an empty text. `%json_remove` and `%json_set` change nothing
  when the list has no such item, and `%json_remove` when the object has no such key.
- The case of letters comes from .NET. In a program with `InvariantGlobalization` or `UseNls` some letters come out in
  another way: `%upper("ſ")` is `S`, but `ſ` there.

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

What the library cannot draw ends in a `PlantUmlException`, and is not left out without a word. The known forms that are
left out all the same stand under "The preprocessor" and "Good to know". The `Message` of the exception is the reason.
`Line` and `Column` give the place in your text, counted from 1. Both are 0 when the reason has no place. Refused are:

- other kinds of diagrams (mind maps, Gantt, timing, `@startjson` and so on), and activity diagrams of the old syntax
  (`(*) --> "a"`);
- `!theme`, `<style>`, the files that PlantUML brings along (`!include <C4/C4>`), `!import` and `!includedef`;
- functions of the preprocessor whose result does not come from the text alone, such as `%date()`, `%random()`,
  `%getenv("X")` and `%load_json("x.json")`, and a few others: `%reverse_hsluv_color("red")`, and those that ask for the
  themes and the files that PlantUML brings along;
- most of what PlantUML's preprocessor passes over without a word, for example one of the two values in `!$x = 5 6`, a
  `!while` without its `!endwhile`, a text behind the call of a macro of several lines, or the second turn of a loop
  inside a `!startsub` part;
- pictures (`<img:...>`, `<qrcode:...>`), sprites, emoji (`<:smile:>`) and formulas (`<math>`, `<latex>`) in a text;
- a block without its end, such as `loop` without `end`, and a second diagram in the same text;
- statements that PlantUML reads but does not draw, for example a participant that gets another kind after its first
  message, or an arrow with two texts (`then (yes)` and then `-> x;`).

There are limits: 50,000 characters for a diagram, 4,096 for one of its texts, 2,000 elements, 500 links or messages, 32
levels of nesting, and 8,192 pixels for a side of the picture. A diagram that needs too much work to lay out is refused
too. In nested packages this begins at about 200 elements with 400 links. A diagram inside a text counts against the
limits of the one around it, and a mistake in it refuses the whole text.

The 50,000 characters are counted after the preprocessor. Before it, the text and its files have at most 200,000
characters together. There can be 100 files, 32 of them inside each other, and 200 calls inside each other. The loops of
a text, a file or a body have about 1,000 turns together, as in PlantUML. A text that needs too much work to expand is
refused.

## Good to know

- Class, object, state, use case, component and deployment diagrams are laid out with the rules of dagre, not with
  Graphviz. The elements, texts and links are those of PlantUML, but they stand at other places. A label stands beside
  its own line where there is room. A line can still run through a label or an element, above all where there are many
  links.
- Where this page compares these diagrams with PlantUML, it means PlantUML with its built-in layout
  (`!pragma layout smetana`), not with Graphviz.
- The pages of a diagram stand below one another in one SVG. PlantUML writes a file for each page.
- Some settings of the look are passed over without a word: `skin rose`, `!pragma`, `!option`, a `skinparam` for one
  stereotype (`BackgroundColor<<a>>`), and each `skinparam` that the library does not know, such as `shadowing`,
  `roundCorner`, `handwritten`, `monochrome` or `wrapWidth`. So are `!assume`, `minwidth`, `page` and `rotate`, as in
  PlantUML.
- A `skinparam` between two messages or two actions counts for the whole diagram, not only for what comes after it.
- Of a gradient (`#red/blue`) only the first colour is drawn.
- `hide` and `remove` with a name that is not in the diagram change nothing, as in PlantUML. `hide [A]` does not hide
  the component `[A]`, but `hide A` does.
- A `goto` to a later `label` or to another swimlane shows no arrow, as in PlantUML.
- Of several texts for one place one is drawn, as in PlantUML: the last `title`, `header`, `footer`, `caption`, `legend`
  and `mainframe`, the last name of a swimlane, and for an element that is declared twice the name, the stereotypes and
  the type parameter of one declaration. An element that an arrow names first can keep that name: `A --> B` and then
  `class "Order book" as B` shows `B`. In a class diagram `package "Web shop" as "Shop" {` shows `Shop`.
- Not drawn either, as in PlantUML: the stereotype of a note, a link, a message, an action, a partition, a state or a
  box with its title in quotes; the tip of an address (`{tip}`); the name of a swimlane that stands alone; the members
  of a `circle` and all texts of a `diamond`; and in a text an icon or a colour that does not exist (`<&nope>`,
  `<color:nope>`).
- The two points above name the forms that are known. There can be more.
- The label of a link between a note and an element is drawn. PlantUML leaves it out. Some other texts are drawn too for
  which PlantUML shows an error.
- The room for a text is measured with the Liberation fonts, on every computer. The SVG names its fonts and does not
  hold them, so the letters can look a little different on a computer without them.

## No files, no network

The library reads no file and no address. For an `!include` your program gives a function, which gets the name of a file
and returns its text, or null to refuse it. Without the function an `!include` is refused in every form.

**The names come from the author of the diagram, so treat them as input from a stranger.** The author can read each file
that your function gives, whatever it is: its text stands in the drawing, or in the message of a refusal.

The function below gives the files in one folder and in those below it, and follows the links there. A link can lead out
of the folder. So choose a folder that holds nothing else, and no link that you do not know. It reads UTF-8, or what a
byte order mark says, and gives no file of more than 200,000 characters, the most that a diagram and its files can have:

```csharp
static string? ReadInFolder(string folder, string? name)
{
    if (name is null || name.StartsWith("../", StringComparison.Ordinal))
    {
        return null;
    }

    // The folder ends with a separator, so that "docs" does not stand for "docs-old" too
    var root = Path.GetFullPath(folder);
    root = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
    var path = Path.GetFullPath(Path.Join(root, name));
    if (!path.StartsWith(root, StringComparison.Ordinal) || !File.Exists(path))
    {
        return null;
    }

    // One character more than a diagram and its files can have: some files, such as a device, never end
    using var file = File.OpenText(path);
    var text = new char[200_001];
    var length = file.ReadBlock(text);
    return length < text.Length ? new string(text, 0, length) : null;
}
```

Call it with `PlantUmlDiagram.ToSvg(source, name => ReadInFolder(folder, name))`. A name is a path from the folder of
the diagram, with `/` between the folders. An address, a drive, a path from the root and a name with a `:` are refused
before your function is asked. The documentation of `ToSvg` says more about the names and the exceptions.

The SVG has no script and no links. An address written as `[[...]]` is never opened. In a text its label is drawn blue
and underlined, but not as a link; in other places it is left out.

The SVG text does not depend on the culture, the machine or the installed fonts. Several threads can draw at once.

## Origins

The library began with the code of CanvasNet. Parts of it are ported from PlantUML, from dagre-d3-es (derived from
dagre, graphlib and dagre-d3) and from lodash. The table of text widths comes from the Liberation fonts, and the icons
come from Open Iconic. `NOTICES.md` in the package names the versions, the copyrights and the licences.

## Licence

MIT.
