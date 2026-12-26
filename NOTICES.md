# Notices

The code of this library comes from CanvasNet 0.4.2, and its table of text widths from the Liberation fonts. The library is not affiliated with, and is not endorsed by,
any of the projects named here. Their names only say where the code comes from.

## Origins

| Project | Version | Licence | Copyright | Licence file |
| ------- | ------- | ------- | --------- | ------------ |
| CanvasNet | 0.4.2 (commit 755a2ee2) | MIT | Copyright (c) 2026 DEMA Consulting | `licenses/LICENSE-canvasnet.txt` |
| dagre-d3-es (derived from dagre, graphlib and dagre-d3 by Chris Pettitt) | 7.0.14 | MIT | Copyright (c) 2012-2014 Chris Pettitt (dagre, graphlib); Copyright (c) 2013 Chris Pettitt (dagre-d3); Copyright (c) 2022-2024 Thibaut Lassalle, David Newell, Alois Klink, Sidharth Vinod and dagre-es contributors | `licenses/LICENSE-dagre.txt` |
| lodash (`lodash-es`, as used by dagre-d3-es) | 4.18.1 | MIT | Copyright OpenJS Foundation and other contributors | `licenses/LICENSE-lodash.txt` |
| Liberation fonts (Sans, Serif, Mono) | 2.1.5 | SIL OFL 1.1 | Digitized data copyright (c) 2010 Google Corporation with Reserved Font Arimo, Tinos and Cousine. Copyright (c) 2012 Red Hat, Inc. with Reserved Font Name Liberation. | `licenses/LICENSE-liberation.txt` |

## What is ported

| Our unit | What is ported from which files |
| -------- | ------------------------------- |
| `Graph`, `GraphEdge`, `GraphAlgorithms` (`Graphlib/`) | dagre-d3-es: `graphlib/graph.js` (directed, multi and compound graphs: nodes, edges, parents, children, default labels, `filterNodes`, the edge keys and the key order of the objects it keeps everything in) and the traversals of `graphlib/alg/` (`dfs`, `preorder`, `postorder`) |
| `DagreLayout` (`Dagre/`: `DagreLayout.cs`, `DagreLayout.Util.cs`, `DagreGraph.cs`, `LayoutModel.cs`) | dagre-d3-es: `dagre/layout.js` (`layout`, `runLayout`, `buildLayoutGraph` with the attribute defaults, `makeSpaceForEdgeLabels`, `removeSelfEdges`, `injectEdgeLabelProxies`, `assignRankMinMax`, `removeEdgeLabelProxies`, `insertSelfEdges`, `positionSelfEdges`, `removeBorderNodes`, `fixupEdgeLabelCoords`, `translateGraph`, `assignNodeIntersects`, `reversePointsForReversedEdges`, `updateInputGraph`) and `dagre/util.js` (`addDummyNode`, `simplify`, `asNonCompoundGraph`, `intersectRect`, `buildLayerMatrix`, `normalizeRanks`, `removeEmptyRanks`, `addBorderNode`, `maxRank`) |
| `DagreAcyclic` (`Dagre/`) | dagre-d3-es: `dagre/acyclic.js`, `dagre/greedy-fas.js` and `dagre/data/list.js` |
| `DagreRanker` (`Dagre/`: `DagreRanker.cs`, `.FeasibleTree.cs`, `.NetworkSimplex.cs`) | dagre-d3-es: `dagre/rank/index.js`, `rank/util.js` (`longestPath`, `slack`), `rank/feasible-tree.js` and `rank/network-simplex.js` (cut values, low/lim numbering, leave and enter edges, exchange, rank update) |
| `DagreNesting` (`Dagre/`) | dagre-d3-es: `dagre/nesting-graph.js`, `dagre/parent-dummy-chains.js` and `dagre/add-border-segments.js` |
| `DagreNormalizer` (`Dagre/`) | dagre-d3-es: `dagre/normalize.js` |
| `DagreOrdering` (`Dagre/`: `DagreOrdering.cs`, `.Sort.cs`, `.CrossCount.cs`, `.Constraints.cs`) | dagre-d3-es: `dagre/order/index.js`, `init-order.js`, `build-layer-graph.js`, `sort-subgraph.js`, `barycenter.js`, `resolve-conflicts.js`, `sort.js`, `cross-count.js` and `add-subgraph-constraints.js` |
| `DagrePositioning` (`Dagre/`: `DagrePositioning.cs`, `.BrandesKoepf.cs`) | dagre-d3-es: `dagre/position/index.js` and `dagre/position/bk.js` (type-1 and type-2 conflicts, vertical alignment, horizontal compaction with the block graph, smallest-width alignment, alignment of coordinates, balance, `sep`) |
| `DagreCoordinateSystem` (`Dagre/`) | dagre-d3-es: `dagre/coordinate-system.js` |
| `Lodash`, `LayoutWorkMeter` (`Dagre/`) | lodash: the semantics that dagre's results depend on: `_.sortBy` (`baseSortBy`, `compareAscending`, `compareMultiple`), the extremum functions (`baseExtremum` behind `_.min`, `_.max`, `_.minBy`) and the shared counter of `_.uniqueId`. `Lodash.Sort` also reproduces the steps of V8's `Array.prototype.sort` (TimSort: natural runs, binary insertion to the minimum run length, the run-merge order), reimplemented from the published algorithm |
| `FontWidths` with `widths.bin` (`Scenegraph/`) | Liberation fonts: the advance width of every character, the average width, the width of the empty box, and the ascent, descent and line gap. No font file and no glyph outline is taken |

## Original work of CanvasNet

The following is CanvasNet's own work, and comes under its licence:

- The abstract work meter (the caller supplies the failures) and the work budget of `LayoutWorkMeter`.
- The tests and their diagnostics. The dagre tests under `Dagre/` include cases ported from the test files of
  dagre-d3-es (`*.test.js`, MIT, same copyright notices as `licenses/LICENSE-dagre.txt`).
- The inputs of the dagre stage goldens (`Fixtures/upstream-vectors/dagre-layouts.json` of the tests), made by a
  seeded generator. Their expected values are the results of dagre-d3-es.

The JavaScript key order of `ObjectKeyMap` (`Graphlib/`) follows the ECMAScript specification.
