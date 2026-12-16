import { act, renderHook, waitFor } from '@testing-library/react';
import { Edge, Node } from 'litegraphdb/dist/types/types';
import { GraphCanvasDeps, useGraphCanvas } from '@/hooks/useGraphCanvas';
import { setEndpoint } from '@/lib/sdk/litegraph.service';
import { resetEdgesAmongSupport } from '@/lib/sdk/graphExplorer';
import { parseNodeGroupedByLabel } from '@/lib/graph/parser';
import { buildSmartDepthLayout } from '@/lib/graph/smartLayout';

const node = (id: string): Node =>
  ({ GUID: id, Name: id.toUpperCase(), Labels: [], Tags: {} }) as unknown as Node;
const labeled = (id: string): Node =>
  ({
    GUID: id,
    Name: id.toUpperCase(),
    Labels: [id === 'a' || id === 'd' ? 'Company' : 'Person'],
    Tags: {},
  }) as unknown as Node;
const edge = (id: string, from: string, to: string): Edge =>
  ({ GUID: id, From: from, To: to, Name: id, Labels: [], Tags: {} }) as unknown as Edge;

// A small graph: a - b, a - c, b - c, c - d, x - y.
const GRAPH_EDGES = [
  edge('ab', 'a', 'b'),
  edge('ac', 'a', 'c'),
  edge('bc', 'b', 'c'),
  edge('cd', 'c', 'd'),
  edge('xy', 'x', 'y'),
];

const neighborsOf = (id: string) =>
  GRAPH_EDGES.filter((e) => e.From === id || e.To === id).map((e) =>
    e.From === id ? e.To : e.From
  );

const fakeDeps = (overrides: Partial<GraphCanvasDeps> = {}): GraphCanvasDeps => ({
  readSubgraph: jest.fn(async (id: string) => ({
    Nodes: [node(id), ...neighborsOf(id).map(node)],
    Edges: GRAPH_EDGES.filter((e) => e.From === id || e.To === id),
  })),
  readEdgesAmong: jest.fn(async (ids: string[]) =>
    GRAPH_EDGES.filter((e) => ids.indexOf(e.From) >= 0 && ids.indexOf(e.To) >= 0)
  ),
  readNeighborhood: jest.fn(async (ids: string[]) => {
    const edges = GRAPH_EDGES.filter((e) => ids.indexOf(e.From) >= 0 || ids.indexOf(e.To) >= 0);
    const nodeIds = new Set<string>(ids);
    edges.forEach((e) => {
      nodeIds.add(e.From);
      nodeIds.add(e.To);
    });
    return { nodes: Array.from(nodeIds).map(node), edges };
  }),
  readNodes: jest.fn(async (ids: string[]) => ids.map(node)),
  ...overrides,
});

const setup = (deps: GraphCanvasDeps, maxNodes = 500) =>
  renderHook(() => useGraphCanvas({ graphGuid: 'g1', tenantGuid: 't1', maxNodes, deps }));

describe('useGraphCanvas', () => {
  it('starts from a node: seeds it and expands it once', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.startFrom(node('a'));
    });

    expect(result.current.nodeCount).toBe(3);
    expect(result.current.isSeed('a')).toBe(true);
    expect(result.current.isExpanded('a')).toBe(true);
    expect(deps.readSubgraph).toHaveBeenCalledWith('a');
    // b - c is not on a's expansion result; the edges/among fill adds it.
    expect(result.current.edges.map((e: { id: string }) => e.id).sort()).toEqual([
      'ab',
      'ac',
      'bc',
    ]);
  });

  it('keeps only edges whose two ends are on the canvas', async () => {
    const deps = fakeDeps({ readEdgesAmong: jest.fn(async () => null) });
    const { result } = setup(deps);

    await act(async () => {
      await result.current.merge(
        [node('a'), node('b')],
        [edge('ab', 'a', 'b'), edge('cd', 'c', 'd')]
      );
    });

    expect(result.current.edges.map((e: { id: string }) => e.id)).toEqual(['ab']);
  });

  it('stops at the cap and says how to make room', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps, 2);

    await act(async () => {
      await result.current.merge([node('a'), node('b'), node('c')], [], null, { seed: true });
    });

    expect(result.current.nodeCount).toBe(2);
    expect(result.current.notice?.type).toBe('warning');
    expect(result.current.notice?.text).toBe(
      'Showing 2 nodes, the most the canvas displays. Collapse or remove nodes to make room.'
    );
  });

  it('collapse keeps neighbors another expansion shares and reports how many it removes', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.startFrom(node('a')); // a: b, c
    });
    await act(async () => {
      await result.current.expand('c'); // c: a, b, d
    });
    expect(result.current.nodeCount).toBe(4);
    // Collapsing a removes nothing: b is also c's neighbor, c is expanded.
    expect(result.current.collapseCount('a')).toBe(0);
    // Collapsing c removes d only: a is a seed and b is still a's neighbor.
    expect(result.current.collapseCount('c')).toBe(1);

    act(() => {
      result.current.collapse('c');
    });
    expect(result.current.canvas.nodes.d).toBeUndefined();
    expect(result.current.canvas.nodes.b).toBeDefined();
    expect(result.current.isExpanded('c')).toBe(false);
  });

  it('remove forgets the removed nodes in the expansion record', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.startFrom(node('a'));
    });
    act(() => {
      result.current.remove(['a']);
    });

    expect(result.current.canvas.nodes.a).toBeUndefined();
    expect(result.current.isSeed('a')).toBe(false);
    expect(result.current.isExpanded('a')).toBe(false);
    expect(result.current.canvas.expansion.expanded.size).toBe(0);
    expect(result.current.edges.map((e: { id: string }) => e.id)).toEqual(['bc']);
  });

  it('seeds search results with their neighbors and records each seed as expanded', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.seedFromSearch([node('a'), node('x')], true);
    });

    expect(Object.keys(result.current.canvas.nodes).sort()).toEqual(['a', 'b', 'c', 'x', 'y']);
    expect(result.current.isExpanded('a')).toBe(true);
    expect(result.current.isExpanded('x')).toBe(true);
    expect(result.current.collapseCount('x')).toBe(1);
  });

  it('skips neighbors when the search results fill the canvas, leaving the seeds unexpanded', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps, 2);

    let outcome: { capped: boolean } | undefined;
    await act(async () => {
      outcome = await result.current.seedFromSearch([node('a'), node('x'), node('c')], true);
    });

    expect(deps.readNeighborhood).not.toHaveBeenCalled();
    expect(outcome?.capped).toBe(true);
    expect(Object.keys(result.current.canvas.nodes).sort()).toEqual(['a', 'x']);
    expect(result.current.isExpanded('a')).toBe(false);
    expect(result.current.isExpanded('x')).toBe(false);
  });

  it('leaves a seed unexpanded when none of its neighbors fit', async () => {
    const deps = fakeDeps();
    // Room for the two seeds and one neighbor: c (placed around a); x's neighbor y does not fit.
    const { result } = setup(deps, 3);

    await act(async () => {
      await result.current.seedFromSearch([node('a'), node('x')], true);
    });

    expect(result.current.nodeCount).toBe(3);
    expect(result.current.isExpanded('a')).toBe(true);
    expect(result.current.isExpanded('x')).toBe(false);
  });

  it('refresh rebuilds seeds and expansions and keeps positions', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.startFrom(node('a'));
    });
    const before = { ...result.current.canvas.positions };
    await act(async () => {
      await result.current.refresh();
    });

    expect(result.current.nodeCount).toBe(3);
    expect(result.current.isExpanded('a')).toBe(true);
    expect(result.current.canvas.positions).toEqual(before);
  });

  it('shows an error notice when an expansion fails', async () => {
    const deps = fakeDeps({
      readSubgraph: jest.fn(async () => {
        throw new Error('Server unavailable');
      }),
    });
    const { result } = setup(deps);

    await act(async () => {
      await result.current.merge([node('a')], [], null, { seed: true });
      await result.current.expand('a');
    });

    expect(result.current.notice).toEqual({ text: 'Server unavailable', type: 'error' });
    expect(result.current.busyNodeId).toBeNull();
  });

  it('clear empties the canvas', async () => {
    const deps = fakeDeps();
    const { result } = setup(deps);

    await act(async () => {
      await result.current.startFrom(node('a'));
    });
    act(() => {
      result.current.clear();
    });

    expect(result.current.nodeCount).toBe(0);
    expect(result.current.edgeCount).toBe(0);
  });

  describe('layouts', () => {
    type Positioned = { id: string; x: number; y: number };
    const positionsOf = (nodes: Positioned[]): Record<string, { x: number; y: number }> =>
      nodes.reduce(
        (all, n) => ({ ...all, [n.id]: { x: n.x, y: n.y } }),
        {} as Record<string, { x: number; y: number }>
      );
    const labeledDeps = () =>
      fakeDeps({
        readSubgraph: jest.fn(async (id: string) => ({
          Nodes: [labeled(id), ...neighborsOf(id).map(labeled)],
          Edges: GRAPH_EDGES.filter((e) => e.From === id || e.To === id),
        })),
      });
    const canvasNodes = (ids: string[]) => ids.map(labeled);
    const canvasEdges = (ids: string[]) =>
      GRAPH_EDGES.filter((e) => ids.indexOf(e.From) >= 0 && ids.indexOf(e.To) >= 0);
    const expected = (layout: Positioned[]) => positionsOf(layout);

    it('starts free and places each node around the node it came from', async () => {
      const { result } = setup(labeledDeps());
      expect(result.current.arrangement).toEqual({ layout: 'free', horizontal: false });
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      const placed = positionsOf(result.current.nodes);
      // The seed is at the center; its neighbors on the first ring around it.
      expect(placed.a).toEqual({ x: 0, y: 0 });
      expect(Math.round(Math.hypot(placed.b.x, placed.b.y))).toBe(110);
    });

    it('by label places every node with the Full graph label layout', async () => {
      const { result } = setup(labeledDeps());
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      act(() => result.current.setArrangement({ layout: 'label', horizontal: false }));
      const ids = ['a', 'b', 'c'];
      expect(positionsOf(result.current.nodes)).toEqual(
        expected(parseNodeGroupedByLabel(canvasNodes(ids), false))
      );

      act(() => result.current.setArrangement({ layout: 'label', horizontal: true }));
      expect(positionsOf(result.current.nodes)).toEqual(
        expected(parseNodeGroupedByLabel(canvasNodes(ids), true))
      );
    });

    it('by depth places every node with the Full graph depth layout and records clusters', async () => {
      const { result } = setup(labeledDeps());
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      act(() => result.current.setArrangement({ layout: 'depth', horizontal: false }));
      const ids = ['a', 'b', 'c'];
      const layout = buildSmartDepthLayout(canvasNodes(ids), canvasEdges(ids), false);
      expect(positionsOf(result.current.nodes)).toEqual(expected(layout.nodes));
      const a = result.current.nodes.find((n: { id: string }) => n.id === 'a');
      expect(a?.clusterId).toBe(layout.nodes.find((n) => n.id === 'a')?.clusterId);
      // Markers stay: the seed keeps its role (and so its ring).
      expect(a?.canvasRole).toBe('seed-expanded');
    });

    it('lays out again after an expand while structured', async () => {
      const deps = labeledDeps();
      const { result } = setup(deps);
      act(() => result.current.setArrangement({ layout: 'depth', horizontal: false }));
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      await act(async () => {
        await result.current.expand('c');
      });
      const ids = ['a', 'b', 'c', 'd'];
      expect(result.current.nodeCount).toBe(4);
      expect(positionsOf(result.current.nodes)).toEqual(
        expected(buildSmartDepthLayout(canvasNodes(ids), canvasEdges(ids), false).nodes)
      );

      // And after a collapse.
      act(() => {
        result.current.collapse('c');
      });
      expect(positionsOf(result.current.nodes)).toEqual(
        expected(
          buildSmartDepthLayout(canvasNodes(['a', 'b', 'c']), canvasEdges(['a', 'b', 'c']), false)
            .nodes
        )
      );
    });

    it('back to free keeps the positions and places new nodes around their anchor', async () => {
      const { result } = setup(labeledDeps());
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      act(() => result.current.setArrangement({ layout: 'label', horizontal: false }));
      const arranged = positionsOf(result.current.nodes);

      act(() => result.current.setArrangement({ layout: 'free', horizontal: false }));
      expect(positionsOf(result.current.nodes)).toEqual(arranged);
      expect(result.current.nodes.every((n: { clusterId?: string }) => !n.clusterId)).toBe(true);

      await act(async () => {
        await result.current.expand('c');
      });
      const after = positionsOf(result.current.nodes);
      // Existing nodes never move on expand; d is placed on the ring around c.
      expect({ a: after.a, b: after.b, c: after.c }).toEqual(arranged);
      expect(Math.round(Math.hypot(after.d.x - after.c.x, after.d.y - after.c.y))).toBe(110);
    });

    it('ignores the group nodes of collapse related in expand, collapse, toggle, and remove', async () => {
      const deps = labeledDeps();
      const { result } = setup(deps);
      await act(async () => {
        await result.current.startFrom(labeled('a'));
      });
      (deps.readSubgraph as jest.Mock).mockClear();
      const before = positionsOf(result.current.nodes);

      await act(async () => {
        await result.current.expand('group:cluster-1');
      });
      act(() => {
        result.current.toggle('group-anchor:cluster-1');
      });
      let removed: string[] = ['unset'];
      act(() => {
        removed = result.current.collapse('group:cluster-1');
        result.current.remove(['group:cluster-1', 'group-anchor:cluster-1']);
      });

      expect(deps.readSubgraph).not.toHaveBeenCalled();
      expect(removed).toEqual([]);
      expect(result.current.nodeCount).toBe(3);
      expect(positionsOf(result.current.nodes)).toEqual(before);
      expect(result.current.notice).toBeNull();
    });
  });

  describe('against a server without edges/among', () => {
    beforeEach(() => {
      setEndpoint('http://localhost:8701/');
      resetEdgesAmongSupport();
    });

    it('falls back quietly on 404 and keeps the edges the expansion carried', async () => {
      global.fetch = jest.fn().mockResolvedValue({
        ok: false,
        status: 404,
        statusText: 'Not Found',
        text: jest.fn().mockResolvedValue(''),
        json: jest.fn().mockResolvedValue({}),
      }) as jest.Mock;
      const deps = fakeDeps();
      // Use the real edges/among helper (raw fetch) instead of the fake.
      delete (deps as Partial<GraphCanvasDeps>).readEdgesAmong;
      const { result } = setup(deps);

      await act(async () => {
        await result.current.startFrom(node('a'));
      });
      await act(async () => {
        await result.current.expand('b');
      });

      expect(result.current.notice).toBeNull();
      // Only the edges the subgraph reads returned: a-b, a-c from a, and b-c from b.
      expect(result.current.edges.map((e: { id: string }) => e.id).sort()).toEqual([
        'ab',
        'ac',
        'bc',
      ]);
      // The route was asked once, then remembered as missing.
      expect(global.fetch).toHaveBeenCalledTimes(1);
      expect((global.fetch as jest.Mock).mock.calls[0][0]).toContain('/edges/among');
    });

    it('still reports other errors from edges/among', async () => {
      global.fetch = jest.fn().mockResolvedValue({
        ok: false,
        status: 500,
        statusText: 'Server Error',
        text: jest.fn().mockResolvedValue(JSON.stringify({ Description: 'Database offline' })),
      }) as jest.Mock;
      const deps = fakeDeps();
      delete (deps as Partial<GraphCanvasDeps>).readEdgesAmong;
      const { result } = setup(deps);

      await act(async () => {
        await result.current.startFrom(node('a'));
      });

      await waitFor(() =>
        expect(result.current.notice).toEqual({ text: 'Database offline', type: 'error' })
      );
    });

    it('reads the subgraph with a raw request, so a failed expansion shows only the notice', async () => {
      global.fetch = jest.fn().mockResolvedValue({
        ok: false,
        status: 500,
        statusText: 'Server Error',
        text: jest.fn().mockResolvedValue(JSON.stringify({ Description: 'Subgraph failed' })),
      }) as jest.Mock;
      const deps = fakeDeps();
      // The default readSubgraph: a raw fetch, not an RTK mutation (whose rejection the store middleware would also
      // show as a global error toast).
      delete (deps as Partial<GraphCanvasDeps>).readSubgraph;
      const { result } = setup(deps);

      await act(async () => {
        await result.current.merge([node('a')], [], null, { seed: true });
        await result.current.expand('a');
      });

      expect(result.current.notice).toEqual({ text: 'Subgraph failed', type: 'error' });
      expect(global.fetch).toHaveBeenCalledTimes(1);
      expect((global.fetch as jest.Mock).mock.calls[0][0]).toBe(
        'http://localhost:8701/v1.0/tenants/t1/graphs/g1/nodes/a/subgraph?maxDepth=1&maxNodes=500&maxEdges=0&inclsub=true'
      );
    });
  });
});
