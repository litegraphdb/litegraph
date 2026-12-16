import { Edge, Node } from 'litegraphdb/dist/types/types';
import {
  SEED_MARKER,
  emptyCanvas,
  mergeEdges,
  mergeIntoCanvas,
  recordCanvasExpansion,
  removeFromCanvas,
  ringPosition,
  seedCanvasNodes,
  seedPosition,
  toDisplayNodes,
} from '@/lib/graph/canvas';

const node = (id: string, name = id): Node =>
  ({ GUID: id, Name: name, Labels: [], Tags: {} }) as unknown as Node;
const edge = (id: string, from: string, to: string): Edge =>
  ({ GUID: id, From: from, To: to, Name: id, Labels: [], Tags: {} }) as unknown as Edge;

describe('graph canvas state', () => {
  it('adds nodes up to the cap and reports the rest as dropped', () => {
    const outcome = mergeIntoCanvas(emptyCanvas(), [node('a'), node('b'), node('c')], [], null, 2);
    expect(outcome.added).toEqual(['a', 'b']);
    expect(outcome.dropped).toBe(1);
    expect(Object.keys(outcome.state.nodes)).toEqual(['a', 'b']);
  });

  it('keeps only edges whose two ends are on the canvas', () => {
    const outcome = mergeIntoCanvas(
      emptyCanvas(),
      [node('a'), node('b')],
      [edge('ab', 'a', 'b'), edge('ac', 'a', 'c'), edge('aa', 'a', 'a')],
      null,
      10
    );
    expect(Object.keys(outcome.state.edges).sort()).toEqual(['aa', 'ab']);
    expect(mergeEdges(outcome.state, [edge('cx', 'c', 'x')])).toBe(outcome.state);
  });

  it('places neighbors on a ring around their anchor and never moves existing nodes', () => {
    let state = mergeIntoCanvas(emptyCanvas(), [node('a')], [], null, 10).state;
    const anchor = state.positions.a;
    expect(anchor).toEqual(seedPosition(0));
    state = mergeIntoCanvas(state, [node('a'), node('b'), node('c')], [], 'a', 10).state;
    expect(state.positions.a).toEqual(anchor);
    expect(state.positions.b).toEqual(ringPosition(anchor, 0));
    expect(state.positions.c).toEqual(ringPosition(anchor, 1));
    const before = { ...state.positions };
    state = mergeIntoCanvas(state, [node('b'), node('d')], [], 'c', 10).state;
    expect(state.positions.b).toEqual(before.b);
    expect(state.positions.d).toEqual(ringPosition(before.c, 0));
  });

  it('spreads seeds without an anchor on a deterministic spiral', () => {
    const state = mergeIntoCanvas(emptyCanvas(), [node('a'), node('b')], [], null, 10).state;
    expect(state.positions.b).toEqual(seedPosition(1));
    expect(seedPosition(1)).not.toEqual(seedPosition(2));
  });

  it('fills a ring before starting the next, larger one', () => {
    const anchor = { x: 0, y: 0 };
    const first = ringPosition(anchor, 0);
    const nextRing = ringPosition(anchor, 12);
    expect(Math.hypot(nextRing.x, nextRing.y)).toBeGreaterThan(Math.hypot(first.x, first.y));
  });

  it('removes nodes with their edges, positions, and expansion records', () => {
    let state = mergeIntoCanvas(
      emptyCanvas(),
      [node('a'), node('b'), node('c')],
      [edge('ab', 'a', 'b'), edge('bc', 'b', 'c')],
      null,
      10
    ).state;
    state = seedCanvasNodes(state, ['a']);
    state = recordCanvasExpansion(state, 'b', ['a', 'c']);
    state = removeFromCanvas(state, ['b']);
    expect(Object.keys(state.nodes)).toEqual(['a', 'c']);
    expect(Object.keys(state.edges)).toEqual([]);
    expect(state.positions.b).toBeUndefined();
    expect(state.expansion.expanded.has('b')).toBe(false);
  });

  it('marks seeds and expanded nodes in labels and sizes', () => {
    let state = mergeIntoCanvas(
      emptyCanvas(),
      [node('a', 'Alpha'), node('b', 'Beta')],
      [],
      null,
      10
    ).state;
    state = seedCanvasNodes(state, ['a']);
    state = recordCanvasExpansion(state, 'a', ['b']);
    const [a, b] = toDisplayNodes(state);
    expect(a.label).toBe(`${SEED_MARKER} Alpha`);
    expect(a.canvasRole).toBe('seed-expanded');
    expect(b.label).toBe('Beta');
    expect(a.displaySize).toBeGreaterThan(b.displaySize || 0);
  });
});
