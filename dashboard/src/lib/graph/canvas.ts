// The working set of the Explore and Search canvases: nodes and edges keyed by GUID, where each node is drawn, and
// the expansion record (why each node is on the canvas). Pure functions over an immutable state; the
// useGraphCanvas hook keeps the state and does the fetching.

import { Edge, Node } from 'litegraphdb/dist/types/types';
import { buildNodeData, parseEdge, parseNodeGroupedByLabel } from './parser';
import { buildSmartDepthLayout } from './smartLayout';
import { LayoutViewport } from './packLayout';
import { EdgeData, NodeData, Point } from './types';
import {
  ExpansionState,
  addSeeds,
  emptyExpansion,
  forgetNodes,
  isExpanded,
  isSeed,
  recordExpansion,
} from './expansion';

/** Distance between seeds placed around the canvas center (sigma graph units). */
export const SEED_SPACING = 260;
/** Radius of the first ring of nodes placed around the node they came from. */
export const RING_RADIUS = 110;
/** How many nodes the first ring around a node holds; each further ring holds `RING_GROWTH` more. */
export const RING_FIRST_CAPACITY = 12;
export const RING_GROWTH = 6;

/** Drawn sizes: expanded nodes are largest, seeds next, everything else the default. */
export const EXPANDED_NODE_SIZE = 11;
export const SEED_NODE_SIZE = 9;
export const MEMBER_NODE_SIZE = 7;

/** Label markers: seeds get a bullet prefix, expanded nodes a minus suffix. */
export const SEED_MARKER = '\u2022';

/**
 * How the canvas places its nodes. `free`: each node stays where it was placed (new nodes go around the node they
 * came from). `label` and `depth`: every node is placed by the Full graph layouts (rows per label, or layers along the
 * edges), again after every change.
 */
export type CanvasLayout = 'free' | 'label' | 'depth';

export const CANVAS_LAYOUTS: CanvasLayout[] = ['free', 'label', 'depth'];

export interface CanvasArrangement {
  layout: CanvasLayout;
  /** Layers left to right instead of top to bottom (`label` and `depth` only). */
  horizontal: boolean;
}

export const FREE_ARRANGEMENT: CanvasArrangement = { layout: 'free', horizontal: false };

/** What the depth layout found for a node: its cluster (for collapse related) and layer. */
export interface CanvasLayoutInfo {
  clusterId?: string;
  clusterLabel?: string;
  depth?: number;
  componentId?: string;
}

export interface CanvasState {
  /** Nodes on the canvas, keyed by GUID, in the order they were added. */
  nodes: Record<string, Node>;
  /** Edges on the canvas, keyed by GUID; both ends are always on the canvas. */
  edges: Record<string, Edge>;
  /** Where each node is drawn. Kept on refresh so returning nodes come back to the same place. */
  positions: Record<string, Point>;
  /** Placement counters: seeds placed so far, and nodes placed so far around each anchor. */
  seedSlots: number;
  ringSlots: Record<string, number>;
  expansion: ExpansionState;
  /** Set by the depth layout: each node's cluster and layer. Absent in the other layouts. */
  layoutInfo?: Record<string, CanvasLayoutInfo>;
  /** Set by the depth layout: whether the canvas's edges form a cycle. */
  isCyclic?: boolean;
}

export interface MergeOutcome {
  state: CanvasState;
  /** GUIDs that were not on the canvas before and now are. */
  added: string[];
  /** How many new nodes were left out because the canvas was full. */
  dropped: number;
}

export const emptyCanvas = (): CanvasState => ({
  nodes: {},
  edges: {},
  positions: {},
  seedSlots: 0,
  ringSlots: {},
  expansion: emptyExpansion(),
});

export const canvasNodeCount = (state: CanvasState): number => Object.keys(state.nodes).length;

export const canvasEdgeCount = (state: CanvasState): number => Object.keys(state.edges).length;

/** The seed slot `index` on a sunflower spiral around the canvas center: deterministic and evenly spread. */
export const seedPosition = (index: number): Point => {
  if (index === 0) return { x: 0, y: 0 };
  const angle = index * 2.399963229728653; // golden angle in radians
  const radius = SEED_SPACING * Math.sqrt(index);
  return { x: radius * Math.cos(angle), y: radius * Math.sin(angle) };
};

/**
 * Ring slot `index` around `anchor`: the first ring holds RING_FIRST_CAPACITY nodes, each next ring RING_GROWTH
 * more at a larger radius. Deterministic, so the same expansion always lands in the same place.
 */
export const ringPosition = (anchor: Point, index: number): Point => {
  let slot = index;
  let ring = 0;
  let capacity = RING_FIRST_CAPACITY;
  while (slot >= capacity) {
    slot -= capacity;
    ring += 1;
    capacity = RING_FIRST_CAPACITY + ring * RING_GROWTH;
  }
  const radius = RING_RADIUS * (1 + ring * 0.6);
  // Offset alternate rings by half a slot so their nodes do not line up behind one another.
  const angle = (2 * Math.PI * (slot + (ring % 2) * 0.5)) / capacity - Math.PI / 2;
  return { x: anchor.x + radius * Math.cos(angle), y: anchor.y + radius * Math.sin(angle) };
};

/** Adds edges whose two ends are both on the canvas; others are ignored. Existing edges are refreshed. */
export const mergeEdges = (state: CanvasState, edges: Edge[] | null | undefined): CanvasState => {
  if (!edges || edges.length === 0) return state;
  let next: Record<string, Edge> | null = null;
  for (const edge of edges) {
    if (!edge?.GUID) continue;
    if (!state.nodes[edge.From] || !state.nodes[edge.To]) continue;
    if (!next) next = { ...state.edges };
    next[edge.GUID] = edge;
  }
  return next ? { ...state, edges: next } : state;
};

/**
 * Merges nodes and edges into the canvas. Nodes already on the canvas are refreshed in place and never move; new
 * nodes are placed on a ring around `anchorId` (or on the seed spiral when there is no anchor) until the canvas
 * holds `maxNodes`, and the rest are dropped. Edges are kept only when both ends are on the canvas.
 */
export const mergeIntoCanvas = (
  state: CanvasState,
  nodes: Node[] | null | undefined,
  edges: Edge[] | null | undefined,
  anchorId: string | null,
  maxNodes: number
): MergeOutcome => {
  const nextNodes = { ...state.nodes };
  const positions = { ...state.positions };
  const ringSlots = { ...state.ringSlots };
  let seedSlots = state.seedSlots;
  let count = Object.keys(nextNodes).length;
  const added: string[] = [];
  let dropped = 0;
  const anchorPosition = anchorId ? positions[anchorId] : undefined;

  for (const node of nodes || []) {
    if (!node?.GUID) continue;
    if (nextNodes[node.GUID]) {
      nextNodes[node.GUID] = node;
      continue;
    }
    if (added.indexOf(node.GUID) >= 0) continue;
    if (count >= maxNodes) {
      dropped += 1;
      continue;
    }
    nextNodes[node.GUID] = node;
    count += 1;
    added.push(node.GUID);
    if (positions[node.GUID]) continue;
    if (anchorId && anchorPosition && node.GUID !== anchorId) {
      const slot = ringSlots[anchorId] || 0;
      positions[node.GUID] = ringPosition(anchorPosition, slot);
      ringSlots[anchorId] = slot + 1;
    } else {
      positions[node.GUID] = seedPosition(seedSlots);
      seedSlots += 1;
    }
  }

  const merged: CanvasState = { ...state, nodes: nextNodes, positions, ringSlots, seedSlots };
  return { state: mergeEdges(merged, edges), added, dropped };
};

/** Marks the given nodes (those on the canvas) as seeds. */
export const seedCanvasNodes = (state: CanvasState, ids: string[]): CanvasState => {
  const onCanvas = ids.filter((id) => !!state.nodes[id]);
  const expansion = addSeeds(state.expansion, onCanvas);
  return expansion === state.expansion ? state : { ...state, expansion };
};

/** Records that `id` was expanded and returned `neighborIds`; only neighbors on the canvas are recorded. */
export const recordCanvasExpansion = (
  state: CanvasState,
  id: string,
  neighborIds: string[]
): CanvasState => ({
  ...state,
  expansion: recordExpansion(
    state.expansion,
    id,
    neighborIds.filter((n) => !!state.nodes[n])
  ),
});

/** Takes nodes off the canvas with their edges, their positions, and their place in the expansion record. */
export const removeFromCanvas = (state: CanvasState, ids: string[]): CanvasState => {
  const gone = new Set(ids.filter((id) => !!state.nodes[id]));
  if (gone.size === 0) return state;
  const nodes: Record<string, Node> = {};
  for (const id of Object.keys(state.nodes)) {
    if (!gone.has(id)) nodes[id] = state.nodes[id];
  }
  const edges: Record<string, Edge> = {};
  for (const id of Object.keys(state.edges)) {
    const edge = state.edges[id];
    if (!gone.has(edge.From) && !gone.has(edge.To)) edges[id] = edge;
  }
  const positions: Record<string, Point> = {};
  for (const id of Object.keys(state.positions)) {
    if (!gone.has(id)) positions[id] = state.positions[id];
  }
  return {
    ...state,
    nodes,
    edges,
    positions,
    expansion: forgetNodes(state.expansion, Array.from(gone)),
  };
};

/** Takes edges off the canvas; their end nodes stay. */
export const removeEdgesFromCanvas = (state: CanvasState, ids: string[]): CanvasState => {
  const gone = new Set(ids);
  const edges: Record<string, Edge> = {};
  let changed = false;
  for (const id of Object.keys(state.edges)) {
    if (gone.has(id)) changed = true;
    else edges[id] = state.edges[id];
  }
  return changed ? { ...state, edges } : state;
};

/** Empties the canvas but keeps positions and placement counters, so a rebuild puts nodes back where they were. */
export const resetCanvasKeepingPositions = (state: CanvasState): CanvasState => ({
  ...state,
  nodes: {},
  edges: {},
  expansion: emptyExpansion(),
});

/**
 * Places every node by the arrangement's layout (the same functions the Full graph mode uses) and returns the state
 * with the new positions. The free layout keeps the positions as they are and drops what the depth layout recorded.
 */
export const arrangeCanvas = (
  state: CanvasState,
  arrangement: CanvasArrangement,
  viewport?: LayoutViewport
): CanvasState => {
  if (arrangement.layout === 'free') {
    if (!state.layoutInfo && state.isCyclic === undefined) return state;
    return { ...state, layoutInfo: undefined, isCyclic: undefined };
  }
  const ids = Object.keys(state.nodes);
  if (ids.length === 0) return { ...state, layoutInfo: undefined, isCyclic: undefined };
  const nodes = ids.map((id) => {
    const node = state.nodes[id];
    return { ...node, Labels: node.Labels || [], Tags: node.Tags || {} } as Node;
  });
  const positions = { ...state.positions };
  // Seeds and expanded nodes are always labeled: the layouts make room for their labels.
  const labels: Record<string, string> = {};
  ids.forEach((id) => {
    const role = canvasRole(state, id);
    if (role !== 'member') labels[id] = decorateLabel(canvasNodeName(state.nodes[id], id), role);
  });
  const options = { viewport, labels };
  if (arrangement.layout === 'label') {
    parseNodeGroupedByLabel(nodes, arrangement.horizontal, options).forEach((node) => {
      positions[node.id] = { x: node.x, y: node.y };
    });
    return { ...state, positions, layoutInfo: undefined, isCyclic: undefined };
  }
  const edges = Object.keys(state.edges).map((id) => state.edges[id]);
  const layout = buildSmartDepthLayout(nodes, edges, arrangement.horizontal, options);
  const layoutInfo: Record<string, CanvasLayoutInfo> = {};
  layout.nodes.forEach((node) => {
    positions[node.id] = { x: node.x, y: node.y };
    layoutInfo[node.id] = {
      clusterId: node.clusterId,
      clusterLabel: node.clusterLabel,
      depth: node.depth,
      componentId: node.componentId,
    };
  });
  return { ...state, positions, layoutInfo, isCyclic: layout.isCyclic };
};

/**
 * Whether an id names a node drawn only for collapse related (a group standing for several nodes, or the anchor of an
 * opened group). Such nodes are not on the canvas and cannot be expanded, collapsed, or removed.
 */
export const isSyntheticCanvasId = (id: string): boolean =>
  id.startsWith('group:') || id.startsWith('group-anchor:');

/** The display role of a node: seed, expanded, both, or only returned by an expansion. */
export const canvasRole = (state: CanvasState, id: string): NodeData['canvasRole'] => {
  const seed = isSeed(state.expansion, id);
  const expanded = isExpanded(state.expansion, id);
  if (seed && expanded) return 'seed-expanded';
  if (expanded) return 'expanded';
  if (seed) return 'seed';
  return 'member';
};

/** The label drawn for a node: `• name` for seeds; expanded nodes are marked by a ring, not in the label. */
export const decorateLabel = (name: string, role: NodeData['canvasRole']): string => {
  const seed = role === 'seed' || role === 'seed-expanded';
  // An expanded node is shown with a ring (see SigmaGraphLoader); the label carries only the seed marker.
  return `${seed ? `${SEED_MARKER} ` : ''}${name}`;
};

/** A node's name for labels and notices, falling back to the start of its GUID. */
export const canvasNodeName = (node: Node | undefined, id: string): string =>
  node?.Name || id.slice(0, 8);

/** The nodes to draw, with positions, markers, and sizes. */
export const toDisplayNodes = (state: CanvasState): NodeData[] =>
  Object.keys(state.nodes).map((id) => {
    const node = state.nodes[id];
    const position = state.positions[id] || { x: 0, y: 0 };
    const role = canvasRole(state, id);
    const data = buildNodeData(
      { ...node, Labels: node.Labels || [], Tags: node.Tags || {} },
      { x: position.x, y: position.y, z: 0 }
    );
    const emphasized = role !== 'member';
    return {
      ...data,
      ...(state.layoutInfo?.[id] || {}),
      label: decorateLabel(canvasNodeName(node, id), role),
      canvasRole: role,
      displaySize:
        role === 'expanded' || role === 'seed-expanded'
          ? EXPANDED_NODE_SIZE
          : role === 'seed'
            ? SEED_NODE_SIZE
            : MEMBER_NODE_SIZE,
      alwaysShowLabel: emphasized,
    };
  });

/** The edges to draw. */
export const toDisplayEdges = (state: CanvasState): EdgeData[] =>
  parseEdge(Object.keys(state.edges).map((id) => state.edges[id]));
