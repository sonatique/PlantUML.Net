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

- Sequence diagrams
- Activity diagrams (the new syntax only)
- Class diagrams
- Object diagrams
- State diagrams
- Use case diagrams
- Component diagrams
- Deployment diagrams

For each kind, the library knows a subset of PlantUML's language, not all of it.

`newpage` begins a new page in all kinds but activity and state diagrams, as in PlantUML. The pages of a diagram stand
below one another in one SVG. `autonewpage` begins no page, as in PlantUML.

A text can hold a diagram: the lines from `{{` to `}}` in a note, a title, the body of a class and so on. It is drawn in
the text, up to three deep. It counts against the same limits as the diagram around it, and an error in it refuses the
whole text.

## What is refused

Anything else ends in a `PlantUmlException`: another kind of diagram, a statement that cannot be read or is not
supported, or a diagram that is too large. Its `Message` is the reason. `Line` and `Column` give the place in your text,
counted from 1. Both are 0 when the reason has no place.

A diagram is never drawn in part. Some details of the look are passed over, such as `!pragma`, `skin rose`,
shadows, or a `skinparam` that the library does not know. The label of a link between a note and an element is drawn,
which PlantUML leaves out.

In an activity diagram, a `goto` to a later `label` or over swimlanes shows no arrow, as in PlantUML. A `break` in a
`switch`, `fork`, `split` or frame ends the branch there.

`hide` and `remove` take out what they name. As in PlantUML, one that names nothing in the diagram changes nothing:
`hide [A]` does not hide the component `[A]`, but `hide A` does. A note on a member of a class (`note right of A::name`)
is left out when the member is hidden.

In a text, a picture (`<img:...>`, `<qrcode:...>`, a sprite, an emoji such as `<:smile:>`) and a formula (`<math>`,
`<latex>`) are refused. The icons of Open Iconic (`<&heart>`) are drawn. Some marks are read in another way than by
PlantUML. One example: `<text fill=red>` is drawn as written.

## No files, no network

The library reads no file and no address. An `!include` in the diagram, in every form, is refused. The SVG has no script and no links.
An address written as `[[...]]` is never opened. In a text its label is drawn blue and underlined, but not as a link; in
other places it is left out or refused.

The SVG text does not depend on the culture, the machine or the installed fonts. Several threads can draw at once.

## Origins

The code comes from CanvasNet, which ported parts of it from PlantUML, from dagre-d3-es (derived from dagre, graphlib
and dagre-d3) and from lodash. The table of text widths comes from the Liberation fonts, and the icons come from Open
Iconic. `NOTICES.md` in the package names the versions, the copyrights and the licences.

## Licence

MIT.
