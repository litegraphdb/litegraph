'use client';
import { useCallback, useEffect, useState } from 'react';
import { MAX_VISUALIZABLE_NODES } from '@/constants/constant';
import { sdk } from '@/lib/sdk/litegraph.service';
import {
  CANVAS_LAYOUTS,
  CanvasArrangement,
  CanvasLayout,
  FREE_ARRANGEMENT,
} from '@/lib/graph/canvas';

/**
 * What the home page shows: the overview (statistics and common tasks), or the canvas started with every node,
 * from one node (explore), or from a search.
 */
export type GraphViewMode = 'overview' | 'full' | 'explore' | 'search';

export const GRAPH_VIEW_MODES: GraphViewMode[] = ['overview', 'full', 'explore', 'search'];

/** True for the modes that show the graph canvas. */
export const isCanvasMode = (mode: GraphViewMode | null | undefined): boolean =>
  !!mode && mode !== 'overview';

const STORAGE_PREFIX = 'litegraph.graphViewMode.';

/** The sessionStorage key that remembers the chosen mode for a graph. */
export const graphModeStorageKey = (graphGuid: string): string => `${STORAGE_PREFIX}${graphGuid}`;

/** True when the Full graph mode is not available for a graph with `nodeCount` nodes. */
export const isFullGraphDisabled = (
  nodeCount: number | null,
  maxNodes: number = MAX_VISUALIZABLE_NODES
): boolean => nodeCount !== null && nodeCount > maxNodes;

/**
 * The default mode for a selected graph: Full graph when its node count is within the cap (or unknown, as before
 * v10.4), otherwise Explore. Never a disabled mode. (With no graph selected the home page shows the overview.)
 */
export const defaultGraphMode = (
  nodeCount: number | null,
  maxNodes: number = MAX_VISUALIZABLE_NODES
): GraphViewMode => (isFullGraphDisabled(nodeCount, maxNodes) ? 'explore' : 'full');

const readStoredMode = (graphGuid: string): GraphViewMode | null => {
  try {
    const value = window.sessionStorage.getItem(graphModeStorageKey(graphGuid));
    return GRAPH_VIEW_MODES.indexOf(value as GraphViewMode) >= 0 ? (value as GraphViewMode) : null;
  } catch {
    return null;
  }
};

const writeStoredMode = (graphGuid: string, mode: GraphViewMode): void => {
  try {
    window.sessionStorage.setItem(graphModeStorageKey(graphGuid), mode);
  } catch {
    // Storage can be unavailable (private mode, quota); the mode then lasts until the graph changes.
  }
};

const defaultReadNodeCount = async (graphGuid: string): Promise<number | null> => {
  const stats = await sdk.Graph.readStatistic(graphGuid);
  return typeof stats?.Nodes === 'number' ? stats.Nodes : null;
};

/**
 * The home canvas mode for the selected graph. Reads the graph's node count (`graphs/{g}/stats`) for the Full
 * graph gate; while it loads `mode` is null. The chosen mode is remembered per graph for the session; a remembered
 * Full graph on a graph that grew past the cap falls back to the default.
 */
export const useGraphMode = (
  graphGuid: string | null | undefined,
  readNodeCount: (graphGuid: string) => Promise<number | null> = defaultReadNodeCount,
  maxNodes: number = MAX_VISUALIZABLE_NODES
) => {
  // The settled answer for one graph; while it belongs to another graph (or none yet) the count is loading.
  const [settled, setSettled] = useState<{
    graphGuid: string;
    nodeCount: number | null;
    mode: GraphViewMode;
  } | null>(null);

  useEffect(() => {
    if (!graphGuid) return undefined;
    let cancelled = false;
    const settle = (count: number | null) => {
      if (cancelled) return;
      const stored = readStoredMode(graphGuid);
      const usable = stored && !(stored === 'full' && isFullGraphDisabled(count, maxNodes));
      setSettled({
        graphGuid,
        nodeCount: count,
        mode: usable ? (stored as GraphViewMode) : defaultGraphMode(count, maxNodes),
      });
    };
    readNodeCount(graphGuid).then(settle, () => settle(null));
    return () => {
      cancelled = true;
    };
  }, [graphGuid, maxNodes]);

  const current = graphGuid && settled?.graphGuid === graphGuid ? settled : null;
  const nodeCount = current ? current.nodeCount : null;
  const mode = current ? current.mode : null;
  const isCountLoading = !!graphGuid && !current;

  const setMode = useCallback(
    (next: GraphViewMode) => {
      if (!graphGuid || !current) return;
      if (next === 'full' && isFullGraphDisabled(current.nodeCount, maxNodes)) return;
      writeStoredMode(graphGuid, next);
      setSettled({ ...current, mode: next });
    },
    [graphGuid, current, maxNodes]
  );

  return {
    mode,
    setMode,
    nodeCount,
    isCountLoading,
    fullGraphDisabled: isFullGraphDisabled(nodeCount, maxNodes),
    maxNodes,
  };
};

/** The sessionStorage key that remembers the canvas layout (free, by label, by depth) for a graph in one mode. */
export const canvasArrangementStorageKey = (graphGuid: string, mode: GraphViewMode): string =>
  `litegraph.canvasLayout.${graphGuid}.${mode}`;

/** The canvas layout remembered for a graph and mode, or free when none (or an unreadable one) is stored. */
export const readCanvasArrangement = (
  graphGuid: string,
  mode: GraphViewMode
): CanvasArrangement => {
  try {
    const raw = window.sessionStorage.getItem(canvasArrangementStorageKey(graphGuid, mode));
    if (!raw) return FREE_ARRANGEMENT;
    const value = JSON.parse(raw) as Partial<CanvasArrangement>;
    if (!value || CANVAS_LAYOUTS.indexOf(value.layout as CanvasLayout) < 0) return FREE_ARRANGEMENT;
    return { layout: value.layout as CanvasLayout, horizontal: !!value.horizontal };
  } catch {
    return FREE_ARRANGEMENT;
  }
};

/** Remembers the canvas layout for a graph and mode for the session. */
export const writeCanvasArrangement = (
  graphGuid: string,
  mode: GraphViewMode,
  arrangement: CanvasArrangement
): void => {
  try {
    window.sessionStorage.setItem(
      canvasArrangementStorageKey(graphGuid, mode),
      JSON.stringify(arrangement)
    );
  } catch {
    // Storage can be unavailable; the layout then lasts until the graph or mode changes.
  }
};
