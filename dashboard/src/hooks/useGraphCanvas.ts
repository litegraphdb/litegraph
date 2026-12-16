'use client';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { Edge, Node } from 'litegraphdb/dist/types/types';
import { MAX_VISUALIZABLE_NODES } from '@/constants/constant';
import {
  EDGES_AMONG_MAX_NODES,
  readEdgesAmongNodes,
  readNeighborhood,
  readNodesByGuid,
  readNodeSubgraph,
} from '@/lib/sdk/graphExplorer';
import {
  CanvasArrangement,
  CanvasState,
  FREE_ARRANGEMENT,
  arrangeCanvas,
  canvasEdgeCount,
  isSyntheticCanvasId,
  canvasNodeCount,
  canvasNodeName,
  emptyCanvas,
  mergeEdges,
  mergeIntoCanvas,
  recordCanvasExpansion,
  removeEdgesFromCanvas,
  removeFromCanvas,
  resetCanvasKeepingPositions,
  seedCanvasNodes,
  toDisplayEdges,
  toDisplayNodes,
} from '@/lib/graph/canvas';
import { LayoutViewport } from '@/lib/graph/packLayout';
import {
  collapseCount as expansionCollapseCount,
  isExpanded as expansionIsExpanded,
  isKept,
  isSeed as expansionIsSeed,
  planCollapse,
  rebuildPlan,
} from '@/lib/graph/expansion';
import { EdgeData, NodeData } from '@/lib/graph/types';

// A change of the canvas shape or size by more than this (as a log ratio, about 15%) lays the canvas out again.
const VIEWPORT_RELAYOUT_THRESHOLD = 0.15;
export type CanvasNoticeType = 'info' | 'warning' | 'error';

export interface CanvasNotice {
  text: string;
  type: CanvasNoticeType;
}

export interface CanvasMergeResult {
  added: string[];
  capped: boolean;
  /** True when a follow-up read failed and an error notice is showing. */
  failed: boolean;
}

/** The server reads the canvas needs; injectable for tests. */
export interface GraphCanvasDeps {
  /** A node and its direct neighbors (depth 1). */
  readSubgraph: (nodeGuid: string) => Promise<{ Nodes?: Node[] | null; Edges?: Edge[] | null }>;
  /** Edges with both ends in the set; `null` when the server does not support the request. */
  readEdgesAmong: (nodeGuids: string[]) => Promise<Edge[] | null>;
  /** Several start nodes, and their neighbors to `maxDepth`, in one request. */
  readNeighborhood: (
    nodeGuids: string[],
    maxDepth: number
  ) => Promise<{ nodes: Node[]; edges: Edge[] }>;
  /** Nodes by GUID; missing ones are left out. */
  readNodes: (nodeGuids: string[]) => Promise<Node[]>;
}

export interface UseGraphCanvasOptions {
  graphGuid: string;
  tenantGuid: string;
  /** Most nodes the canvas holds. Default MAX_VISUALIZABLE_NODES. */
  maxNodes?: number;
  deps?: Partial<GraphCanvasDeps>;
}

const errorText = (error: unknown, fallback: string): string => {
  const e = error as { Description?: string; message?: string; data?: { message?: string } };
  return e?.Description || e?.data?.message || e?.message || fallback;
};

/**
 * The working set for the Explore and Search canvases: nodes and edges keyed by GUID, the expansion record, and
 * positions. Merges enforce the node cap and keep edges only when both ends are on the canvas, then fetch the
 * edges among the canvas nodes so connections to nodes already shown appear.
 */
export const useGraphCanvas = ({
  graphGuid,
  tenantGuid,
  maxNodes = MAX_VISUALIZABLE_NODES,
  deps,
}: UseGraphCanvasOptions) => {
  const t = useTranslations('graphViewer.explore');
  const [canvas, setCanvas] = useState<CanvasState>(emptyCanvas);
  const canvasRef = useRef<CanvasState>(canvas);
  const [notice, setNoticeState] = useState<CanvasNotice | null>(null);
  const [busyNodeId, setBusyNodeId] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const generationRef = useRef(0);
  const [arrangement, setArrangementState] = useState<CanvasArrangement>(FREE_ARRANGEMENT);
  const arrangementRef = useRef<CanvasArrangement>(arrangement);
  const viewportRef = useRef<LayoutViewport | undefined>(undefined);

  const resolved: GraphCanvasDeps = useMemo(
    () => ({
      readSubgraph:
        deps?.readSubgraph ||
        ((nodeGuid: string) => readNodeSubgraph(tenantGuid, graphGuid, nodeGuid, 1, maxNodes, 0)),
      readEdgesAmong:
        deps?.readEdgesAmong ||
        ((nodeGuids: string[]) => readEdgesAmongNodes(tenantGuid, graphGuid, nodeGuids)),
      readNeighborhood:
        deps?.readNeighborhood ||
        ((nodeGuids: string[], maxDepth: number) =>
          readNeighborhood(tenantGuid, graphGuid, nodeGuids, maxDepth, maxNodes)),
      readNodes:
        deps?.readNodes ||
        ((nodeGuids: string[]) => readNodesByGuid(tenantGuid, graphGuid, nodeGuids)),
    }),
    [deps, graphGuid, tenantGuid, maxNodes]
  );

  // The canvas is read by async handlers, so the ref is updated with the state, not after render. Under the label and
  // depth layouts every change places all nodes again, so the structure stays consistent.
  const commit = useCallback((next: CanvasState) => {
    const arranged = arrangeCanvas(next, arrangementRef.current, viewportRef.current);
    canvasRef.current = arranged;
    setCanvas(arranged);
  }, []);

  /**
   * The size of the canvas in pixels. The label and depth layouts take its shape; a change of shape (not a few pixels)
   * places the nodes again.
   */
  const setViewport = useCallback(
    (next: LayoutViewport) => {
      if (!(next.width > 0) || !(next.height > 0)) return;
      const current = viewportRef.current;
      viewportRef.current = next;
      const changed =
        !current ||
        Math.abs(Math.log(next.width / next.height) - Math.log(current.width / current.height)) >
          VIEWPORT_RELAYOUT_THRESHOLD ||
        Math.abs(Math.log(next.width / current.width)) > VIEWPORT_RELAYOUT_THRESHOLD;
      if (!changed) {
        viewportRef.current = current;
        return;
      }
      if (arrangementRef.current.layout !== 'free') commit(canvasRef.current);
    },
    [commit]
  );

  /**
   * Chooses how the canvas places its nodes and applies it now. Back to free, the nodes stay where the last layout put
   * them and new nodes are placed around the node they came from again.
   */
  const setArrangement = useCallback(
    (next: CanvasArrangement) => {
      const current = arrangementRef.current;
      if (current.layout === next.layout && current.horizontal === next.horizontal) return;
      arrangementRef.current = next;
      setArrangementState(next);
      commit(canvasRef.current);
    },
    [commit]
  );

  const setNotice = useCallback((text: string | null, type: CanvasNoticeType = 'info') => {
    setNoticeState(text ? { text, type } : null);
  }, []);

  const capNotice = useCallback(() => t('capNotice', { max: maxNodes }), [t, maxNodes]);

  // A new graph starts from an empty canvas; responses still in flight for the old graph are ignored.
  useEffect(() => {
    generationRef.current += 1;
    // Resetting on a graph change is the point of this effect; it runs once per graph.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    commit(emptyCanvas());
    setNoticeState(null);
    setBusyNodeId(null);
    setIsLoading(false);
  }, [graphGuid, commit]);

  /** Fetches the edges among every canvas node and adds them; a server without the route is skipped quietly. */
  const fillEdges = useCallback(async (): Promise<boolean> => {
    const ids = Object.keys(canvasRef.current.nodes);
    if (ids.length < 2 || ids.length > EDGES_AMONG_MAX_NODES) return true;
    const generation = generationRef.current;
    try {
      const edges = await resolved.readEdgesAmong(ids);
      if (generation !== generationRef.current || !edges) return true;
      commit(mergeEdges(canvasRef.current, edges));
      return true;
    } catch (error) {
      if (generation !== generationRef.current) return true;
      setNotice(errorText(error, t('edgesFailed')), 'error');
      return false;
    }
  }, [resolved, commit, setNotice, t]);

  const applyMerge = useCallback(
    (nodes: Node[], edges: Edge[], anchorId: string | null, seed: boolean): CanvasMergeResult => {
      const outcome = mergeIntoCanvas(canvasRef.current, nodes, edges, anchorId, maxNodes);
      let next = outcome.state;
      if (seed)
        next = seedCanvasNodes(
          next,
          nodes.map((n) => n.GUID)
        );
      commit(next);
      return { added: outcome.added, capped: outcome.dropped > 0, failed: false };
    },
    [commit, maxNodes]
  );

  /**
   * Merges nodes and edges into the canvas (see mergeIntoCanvas), shows the cap notice when nodes were dropped,
   * and fetches the edges between the new nodes and the canvas.
   */
  const merge = useCallback(
    async (
      nodes: Node[],
      edges: Edge[] = [],
      anchorId: string | null = null,
      options: { seed?: boolean } = {}
    ): Promise<CanvasMergeResult> => {
      const result = applyMerge(nodes, edges, anchorId, !!options.seed);
      if (result.capped) setNotice(capNotice(), 'warning');
      if (result.added.length > 0) result.failed = !(await fillEdges());
      return result;
    },
    [applyMerge, capNotice, fillEdges, setNotice]
  );

  /** Expands a node: loads its direct neighbors around it and records the expansion. */
  const expand = useCallback(
    async (id: string): Promise<void> => {
      if (isSyntheticCanvasId(id)) return;
      const generation = generationRef.current;
      const name = canvasNodeName(canvasRef.current.nodes[id], id);
      setBusyNodeId(id);
      try {
        const sub = await resolved.readSubgraph(id);
        if (generation !== generationRef.current || !canvasRef.current.nodes[id]) return;
        const nodes = (sub?.Nodes || []).filter((n) => !!n?.GUID);
        const neighborIds = nodes.map((n) => n.GUID).filter((n) => n !== id);
        const outcome = mergeIntoCanvas(canvasRef.current, nodes, sub?.Edges || [], id, maxNodes);
        commit(recordCanvasExpansion(outcome.state, id, neighborIds));
        if (outcome.dropped > 0) setNotice(capNotice(), 'warning');
        else if (neighborIds.length === 0) setNotice(t('noNeighbors', { name }), 'info');
        else setNotice(null);
        if (outcome.added.length > 0) await fillEdges();
      } catch (error) {
        if (generation !== generationRef.current) return;
        setNotice(errorText(error, t('expandFailed', { name })), 'error');
      } finally {
        if (generation === generationRef.current) setBusyNodeId(null);
      }
    },
    [resolved, commit, maxNodes, setNotice, capNotice, fillEdges, t]
  );

  /** Collapses a node's expansion: removes the nodes it returned that nothing else keeps. */
  const collapse = useCallback(
    (id: string): string[] => {
      if (isSyntheticCanvasId(id)) return [];
      const current = canvasRef.current;
      const plan = planCollapse(current.expansion, id);
      const next = removeFromCanvas({ ...current, expansion: plan.state }, plan.removeIds);
      commit(next);
      const name = canvasNodeName(current.nodes[id], id);
      setNotice(plan.removeIds.length === 0 ? t('collapsedNothing', { name }) : null, 'info');
      return plan.removeIds;
    },
    [commit, setNotice, t]
  );

  const toggle = useCallback(
    (id: string) => {
      if (isSyntheticCanvasId(id)) return;
      if (expansionIsExpanded(canvasRef.current.expansion, id)) collapse(id);
      else void expand(id);
    },
    [collapse, expand]
  );

  /** Takes nodes off the canvas (nothing is deleted). */
  const remove = useCallback(
    (ids: string[]) => {
      const real = ids.filter((id) => !isSyntheticCanvasId(id));
      if (real.length === 0) return;
      commit(removeFromCanvas(canvasRef.current, real));
    },
    [commit]
  );

  /** Empties the canvas. */
  const clear = useCallback(() => {
    generationRef.current += 1;
    commit(emptyCanvas());
    setNoticeState(null);
    setBusyNodeId(null);
    setIsLoading(false);
  }, [commit]);

  /** Seeds a node and expands it once (the Explore start). */
  const startFrom = useCallback(
    async (node: Node) => {
      await merge([node], [], null, { seed: true });
      if (canvasRef.current.nodes[node.GUID]) await expand(node.GUID);
    },
    [merge, expand]
  );

  /**
   * Seeds search results; with `includeNeighbors`, also loads their direct neighbors in one request and records
   * each seed's neighbors as its expansion, so collapsing a seed works like collapsing an expanded node.
   */
  const seedFromSearch = useCallback(
    async (nodes: Node[], includeNeighbors: boolean): Promise<CanvasMergeResult> => {
      const generation = generationRef.current;
      const seedResult = applyMerge(nodes, [], null, true);
      let added = [...seedResult.added];
      let capped = seedResult.capped;
      let failed = false;
      // A canvas the seeds already filled has no room for neighbors: skip the read, and leave the seeds unexpanded so
      // that expanding one later says why nothing was added.
      const roomForNeighbors = canvasNodeCount(canvasRef.current) < maxNodes;
      if (includeNeighbors && !roomForNeighbors) capped = true;
      if (includeNeighbors && roomForNeighbors && nodes.length > 0) {
        setIsLoading(true);
        try {
          const seedIds = nodes.map((n) => n.GUID).filter((id) => !!canvasRef.current.nodes[id]);
          const hood = await resolved.readNeighborhood(seedIds, 1);
          if (generation !== generationRef.current) return { added, capped, failed };
          const seedSet = new Set(seedIds);
          const byId: Record<string, Node> = {};
          hood.nodes.forEach((n) => {
            if (n?.GUID) byId[n.GUID] = n;
          });
          // Each seed's neighbors are the nodes an edge joins it to; a neighbor is placed around the first seed
          // that reaches it.
          const neighborsOf: Record<string, string[]> = {};
          const placedAround: Record<string, string> = {};
          hood.edges.forEach((edge) => {
            const pairs: [string, string][] = [
              [edge.From, edge.To],
              [edge.To, edge.From],
            ];
            pairs.forEach(([seedId, other]) => {
              if (!seedSet.has(seedId) || other === seedId) return;
              (neighborsOf[seedId] = neighborsOf[seedId] || []).push(other);
              if (!seedSet.has(other) && !placedAround[other]) placedAround[other] = seedId;
            });
          });
          let state = canvasRef.current;
          for (const seedId of seedIds) {
            const group = Object.keys(placedAround)
              .filter((other) => placedAround[other] === seedId && byId[other])
              .map((other) => byId[other]);
            const outcome = mergeIntoCanvas(state, group, [], seedId, maxNodes);
            state = outcome.state;
            added = added.concat(outcome.added);
            if (outcome.dropped > 0) capped = true;
          }
          state = mergeEdges(state, hood.edges);
          for (const seedId of seedIds) {
            const neighbors = neighborsOf[seedId] || [];
            // A seed none of whose neighbors fit on the canvas stays unexpanded.
            const anyPlaced = neighbors.some((id) => !!state.nodes[id]);
            if (neighbors.length === 0 || anyPlaced) {
              state = recordCanvasExpansion(state, seedId, neighbors);
            }
          }
          commit(state);
        } catch (error) {
          if (generation === generationRef.current) {
            setNotice(errorText(error, t('neighborsFailed')), 'error');
            failed = true;
          }
        } finally {
          if (generation === generationRef.current) setIsLoading(false);
        }
      }
      if (added.length > 0 && !(await fillEdges())) failed = true;
      return { added, capped, failed };
    },
    [applyMerge, resolved, maxNodes, commit, setNotice, fillEdges, t]
  );

  /**
   * Rebuilds the canvas from the server (rebuildPlan): seeds are read again, expanded nodes re-expanded. Nodes keep
   * their positions; nodes that were deleted on the server drop out.
   */
  const refresh = useCallback(async () => {
    const before = canvasRef.current;
    const plan = rebuildPlan(before.expansion);
    // Nodes nothing keeps any more (their expander was removed from view) are read again as seeds.
    const orphans = Object.keys(before.nodes).filter((id) => !isKept(before.expansion, id));
    if (plan.length === 0 && orphans.length === 0) return;
    generationRef.current += 1;
    const generation = generationRef.current;
    commit(resetCanvasKeepingPositions(before));
    setNoticeState(null);
    setIsLoading(true);
    let failure: unknown = null;
    try {
      const seedsOnly = plan
        .filter((step) => step.seed && !step.expand)
        .map((step) => step.id)
        .concat(orphans);
      if (seedsOnly.length > 0) {
        try {
          const found = await resolved.readNodes(seedsOnly);
          if (generation !== generationRef.current) return;
          applyMerge(
            found.filter((n) => seedsOnly.indexOf(n.GUID) >= 0),
            [],
            null,
            true
          );
        } catch (error) {
          failure = failure || error;
        }
      }
      for (const step of plan.filter((s) => s.expand)) {
        try {
          const sub = await resolved.readSubgraph(step.id);
          if (generation !== generationRef.current) return;
          const nodes = (sub?.Nodes || []).filter((n) => !!n?.GUID);
          if (!nodes.some((n) => n.GUID === step.id)) continue;
          const outcome = mergeIntoCanvas(
            canvasRef.current,
            nodes,
            sub?.Edges || [],
            step.id,
            maxNodes
          );
          let next = recordCanvasExpansion(
            outcome.state,
            step.id,
            nodes.map((n) => n.GUID).filter((n) => n !== step.id)
          );
          if (step.seed) next = seedCanvasNodes(next, [step.id]);
          commit(next);
          if (outcome.dropped > 0) setNotice(capNotice(), 'warning');
        } catch (error) {
          failure = failure || error;
        }
      }
      if (failure) setNotice(errorText(failure, t('refreshFailed')), 'error');
      await fillEdges();
    } finally {
      if (generation === generationRef.current) setIsLoading(false);
    }
  }, [resolved, commit, applyMerge, maxNodes, setNotice, capNotice, fillEdges, t]);

  // Local mirrors for the Add/Update/Delete node and edge forms: a created node becomes a seed, a created edge is
  // added when both ends are on the canvas.
  const addLocalNode = useCallback(
    (data: NodeData & { Labels?: string[]; Tags?: Record<string, string> }) => {
      const node = {
        GUID: data.id,
        Name: data.label,
        Labels: data.Labels || data.labels || [],
        Tags: data.Tags || data.tags || {},
      } as unknown as Node;
      void merge([node], [], null, { seed: true });
    },
    [merge]
  );

  const updateLocalNode = useCallback(
    (data: NodeData) => {
      const current = canvasRef.current.nodes[data.id];
      if (!current) return;
      const labels = data.type && data.type !== 'default' ? [data.type] : current.Labels;
      commit({
        ...canvasRef.current,
        nodes: {
          ...canvasRef.current.nodes,
          [data.id]: { ...current, Name: data.label, Labels: labels } as Node,
        },
      });
    },
    [commit]
  );

  const removeLocalNode = useCallback((id: string) => remove([id]), [remove]);

  const addLocalEdge = useCallback(
    (data: EdgeData & { Labels?: string[]; Tags?: Record<string, string> }) => {
      const edge = {
        GUID: data.id,
        From: data.source,
        To: data.target,
        Name: data.label,
        Cost: data.cost,
        Labels: data.Labels || data.labels || [],
        Tags: data.Tags || data.tags || {},
      } as unknown as Edge;
      commit(mergeEdges(canvasRef.current, [edge]));
    },
    [commit]
  );

  const updateLocalEdge = useCallback(
    (data: EdgeData) => {
      const current = canvasRef.current.edges[data.id];
      if (!current) return;
      const edge = {
        ...current,
        From: data.source,
        To: data.target,
        Name: data.label,
        Cost: data.cost,
      } as Edge;
      const without = removeEdgesFromCanvas(canvasRef.current, [data.id]);
      commit(mergeEdges(without, [edge]));
    },
    [commit]
  );

  const removeLocalEdge = useCallback(
    (id: string) => commit(removeEdgesFromCanvas(canvasRef.current, [id])),
    [commit]
  );

  const nodes = useMemo(() => toDisplayNodes(canvas), [canvas]);
  const edges = useMemo(() => toDisplayEdges(canvas), [canvas]);

  return {
    canvas,
    nodes,
    edges,
    nodeCount: canvasNodeCount(canvas),
    edgeCount: canvasEdgeCount(canvas),
    maxNodes,
    notice,
    setNotice,
    busyNodeId,
    isLoading,
    isExpanded: (id: string) => expansionIsExpanded(canvas.expansion, id),
    isSeed: (id: string) => expansionIsSeed(canvas.expansion, id),
    collapseCount: (id: string) => expansionCollapseCount(canvas.expansion, id),
    arrangement,
    setArrangement,
    setViewport,
    isCyclic: !!canvas.isCyclic,
    merge,
    expand,
    collapse,
    toggle,
    remove,
    clear,
    refresh,
    startFrom,
    seedFromSearch,
    addLocalNode,
    updateLocalNode,
    removeLocalNode,
    addLocalEdge,
    updateLocalEdge,
    removeLocalEdge,
  };
};

export type GraphCanvas = ReturnType<typeof useGraphCanvas>;
