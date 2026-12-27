# Reference pictures

The `*.svg` files are what PlantUML draws for the test diagrams, one folder for each kind of diagram. The test project
reads them.

## Which files are ours

The first pictures of each folder came from CanvasNet 0.4.2 (MIT, see `NOTICES.md`), unchanged. All others belong to
diagrams written for this library.

| Folder | From CanvasNet | Ours |
| ------ | -------------- | ---- |
| `sequence` | `01` to `19` | from `20` on |
| `activity` | `01` to `22` | from `23` on |
| `class` | `01` to `14` | from `15` on |
| `object` | `01` to `04` | from `05` on |
| `state` | `01` to `13` | from `20` on |
| `usecase` | `01` to `07` | from `08` on |
| `component` | `01` to `08` | from `09` on |
| `deployment` | `01` to `06` | from `20` on |

The pictures hold no source code of PlantUML. Those from CanvasNet hold the text of their diagram, in `plantuml-src`.

## How they are drawn

PlantUML's official MIT program draws them. In the folder `Fixtures`, with an absolute path for `<out>`:

```
java -jar plantuml-mit-1.2026.10.jar -tsvg -charset UTF-8 -nometadata -o <out> sequence/*.puml
java -jar plantuml-mit-1.2026.10.jar -tsvg -charset UTF-8 -nometadata -Playout=smetana -o <out> class/*.puml
```

- The first command is for sequence and activity diagrams, the second one for all other kinds. `-Playout=smetana` takes
  the layout that is built into the program, so no Graphviz is needed.
- The option reaches neither the later pages nor a diagram inside a text. Their sources say `!pragma layout smetana`
  instead.
- The diagrams with others inside their texts (such as `51-diagrams-in-texts`) need `-Dfile.encoding=UTF-8` before
  `-jar`, because PlantUML writes the inner pictures in the encoding of the machine. The others are drawn without it: it
  changes the width of the font `courier` in `sequence/26-marks`.
- A diagram with pages has one picture for each page: `50-pages.svg`, `50-pages_001.svg` and so on. For a graph diagram
  the program writes only the first page. The other ones come from the same program through its Java interface.
- The widths of the texts come from the fonts of the machine. These pictures were drawn on Windows.
