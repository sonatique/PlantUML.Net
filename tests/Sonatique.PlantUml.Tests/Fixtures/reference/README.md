# Reference pictures

The `*.svg` files are what PlantUML draws for the test diagrams, one folder for each kind of diagram.

- The first ones came from CanvasNet 0.4.2 (MIT, see `NOTICES.md`), unchanged. The ones added later, such as
  `class/20-names-in-links`, belong to diagrams written for this library.
- PlantUML's official MIT program `plantuml-mit-1.2026.10.jar` drew them, with Graphviz off. The graph diagrams
  (class, object, state, use case, component and deployment) were drawn with `-Playout=smetana`.
- The inputs were written for CanvasNet or for this library. The pictures contain no PlantUML source.

The test project reads them.
