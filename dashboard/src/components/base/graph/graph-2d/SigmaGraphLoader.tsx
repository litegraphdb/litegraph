'use client';

import {
  Dispatch,
  MutableRefObject,
  SetStateAction,
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react';
import Graph from 'graphology';
import { CameraState } from 'sigma/types';
import { animateNodes } from 'sigma/utils';
import { useLoadGraph, useRegisterEvents, useSigma } from '@react-sigma/core';
import { GraphEdgeTooltip, GraphNodeTooltip } from '../types';
import { calculateTooltipPosition } from '@/utils/appUtils';
import { EdgeData, NodeData } from '@/lib/graph/types';
import { useAppContext } from '@/hooks/appHooks';
import {
  DIMMED_ALPHA,
  EDGE_HIGHLIGHT_SIZE,
  EDGE_SIZE,
  graphPalette,
  nodeRadius,
  typeColor,
  fadeToward,
} from './graphStyle';

/** The part of a sigma view that keeps nodes in place on screen when the graph is loaded again. */
export interface SigmaView {
  bbox: { x: [number, number]; y: [number, number] };
  camera: CameraState;
  nodeCount: number;
}

/**
 * Moving the drawn nodes from where they were (`from`) to their new positions: the nodes start at `from` and are
 * animated over LAYOUT_TRANSITION_MS; with `fit`, the camera then frames the whole graph. `done` is set once played,
 * so loading the same nodes again (a remount) does not replay it.
 */
export interface LayoutTransition {
  from: Map<string, { x: number; y: number }>;
  fit: boolean;
  done: boolean;
}

interface GraphLoaderProps {
  gexfContent: string;
  setTooltip: Dispatch<SetStateAction<GraphNodeTooltip>>;
  setEdgeTooltip: Dispatch<SetStateAction<GraphEdgeTooltip>>;
  nodeTooltip: GraphNodeTooltip;
  edgeTooltip: GraphEdgeTooltip;
  nodes: NodeData[];
  edges: EdgeData[];
  groupDragging?: boolean;
  legends?: Record<string, { legend: string; color: string }>;
  onNodeClick?: (node: NodeData, position: { x: number; y: number }) => void;
  onEdgeClick?: (edge: EdgeData, position: { x: number; y: number }) => void;
  // When set, double-clicking a node calls it instead of sigma's default double-click zoom.
  onNodeDoubleClick?: (node: NodeData) => void;
  // When set, the view (bounding box and camera) is saved here and restored on the next load, so nodes that were
  // already shown keep their place on screen instead of the camera fitting the new graph.
  viewRef?: MutableRefObject<SigmaView | null>;
  // When false, only seeds, expanded nodes, and the hovered neighborhood are labeled.
  showLabel?: boolean;
  // When set (and not yet played), nodes move from their previous positions instead of appearing at the new ones.
  transition?: LayoutTransition | null;
}

/** How long nodes take to move to a new layout. */
export const LAYOUT_TRANSITION_MS = 300;

// Sigma's double-click window (DOUBLE_CLICK_TIMEOUT in sigma/core/captors/mouse).
const NODE_DOUBLE_CLICK_WINDOW_MS = 300;

// Zoom-out applied when nodes added to a kept view fall outside it: a little room around the graph, quickly.
const VIEW_REVEAL_MARGIN = 1.25;
const VIEW_REVEAL_DURATION_MS = 300;

// Most neighbors labeled when a node is hovered.
const HOVER_LABEL_LIMIT = 24;

// Page coordinates of a mouse or touch event, for placing tooltips.
const clientPoint = (original: MouseEvent | TouchEvent | undefined): { x: number; y: number } => {
  if (!original) return { x: 0, y: 0 };
  if ('clientX' in original) return { x: original.clientX, y: original.clientY };
  const touch = original.changedTouches?.[0] || original.touches?.[0];
  return touch ? { x: touch.clientX, y: touch.clientY } : { x: 0, y: 0 };
};

const GraphLoader = ({
  gexfContent,
  setTooltip,
  setEdgeTooltip,
  nodeTooltip,
  edgeTooltip,
  nodes,
  edges,
  groupDragging = false,
  legends = {},
  onNodeClick,
  onEdgeClick,
  onNodeDoubleClick,
  viewRef,
  showLabel = true,
  transition = null,
}: GraphLoaderProps) => {
  const { theme } = useAppContext();
  const loadGraph = useLoadGraph();
  const sigma = useSigma();
  const graph = new Graph({ multi: true, allowSelfLoops: true });
  const animationFrameRef = useRef<number | undefined>(undefined);
  const registerEvents = useRegisterEvents();
  const [draggedNode, setDraggedNode] = useState<string | null>(null);
  const [draggedEdge, setDraggedEdge] = useState<string | null>(null);
  // NEW refs for group dragging
  const draggedNodeRef = useRef<string | null>(null);
  const draggedSetRef = useRef<Set<string>>(new Set()); // node + siblings
  const startPosRef = useRef<Map<string, { x: number; y: number }>>(new Map());
  const dragStartGraphPosRef = useRef<{ x: number; y: number } | null>(null);

  const isDraggingRef = useRef(false);
  const pendingClickRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const cancelPendingClick = useCallback(() => {
    if (pendingClickRef.current !== null) {
      clearTimeout(pendingClickRef.current);
      pendingClickRef.current = null;
    }
  }, []);

  useEffect(
    () => () => {
      if (pendingClickRef.current !== null) clearTimeout(pendingClickRef.current);
    },
    []
  );

  const saveView = useCallback(() => {
    if (!viewRef) return;
    const bbox = sigma.getCustomBBox() || sigma.getBBox();
    const nodeCount = sigma.getGraph().order;
    // A single point (one node, or a box taken from one) has no extent to keep.
    if (nodeCount < 2 || (bbox.x[1] <= bbox.x[0] && bbox.y[1] <= bbox.y[0])) {
      viewRef.current = null;
      return;
    }
    viewRef.current = {
      bbox: { x: [bbox.x[0], bbox.x[1]], y: [bbox.y[0], bbox.y[1]] },
      camera: sigma.getCamera().getState(),
      nodeCount,
    };
  }, [sigma, viewRef]);

  // After a kept view, nodes added outside it are brought into view with a short zoom-out instead of a jump.
  const revealOffscreenNodes = useCallback(() => {
    const { width, height } = sigma.getDimensions();
    let minX = Infinity;
    let maxX = -Infinity;
    let minY = Infinity;
    let maxY = -Infinity;
    let offscreen = false;
    sigma.getGraph().forEachNode((node) => {
      const data = sigma.getNodeDisplayData(node);
      if (!data) return;
      minX = Math.min(minX, data.x);
      maxX = Math.max(maxX, data.x);
      minY = Math.min(minY, data.y);
      maxY = Math.max(maxY, data.y);
      const point = sigma.framedGraphToViewport(data);
      if (point.x < 0 || point.y < 0 || point.x > width || point.y > height) offscreen = true;
    });
    if (!offscreen || !Number.isFinite(minX)) return;
    const camera = sigma.getCamera();
    const ratio = Math.max(maxX - minX, maxY - minY, camera.getState().ratio) * VIEW_REVEAL_MARGIN;
    if (!Number.isFinite(ratio) || ratio <= 0) return;
    camera.animate(
      { x: (minX + maxX) / 2, y: (minY + maxY) / 2, ratio },
      { duration: VIEW_REVEAL_DURATION_MS }
    );
  }, [sigma]);

  useEffect(() => {
    if (!viewRef) return;
    const camera = sigma.getCamera();
    camera.on('updated', saveView);
    return () => {
      camera.removeListener('updated', saveView);
    };
  }, [sigma, viewRef, saveView]);

  // Hovering a node (or dragging one) highlights it and its neighbors and dims the rest; hovering an edge
  // highlights the edge. Kept in refs and applied by the reducers, so hovering does not reload the graph.
  const hoveredNodeRef = useRef<string | null>(null);
  const hoveredEdgeRef = useRef<string | null>(null);

  useEffect(() => {
    const palette = graphPalette(theme);
    const focusOf = (): { node: string; near: Set<string> } | null => {
      const graph = sigma.getGraph();
      const node = hoveredNodeRef.current;
      if (!node || !graph.hasNode(node)) return null;
      return { node, near: new Set<string>([node, ...graph.neighbors(node)]) };
    };
    sigma.setSetting('nodeReducer', (node, data) => {
      const focus = focusOf();
      const result = { ...data };
      if (data.highlighted || (focus && focus.node === node)) {
        result.ringSize = 2.5;
        result.ringColor = palette.ring;
        result.gapSize = 2;
        result.forceLabel = true;
        result.zIndex = 2;
        result.highlighted = false;
      }
      if (focus && focus.node !== node) {
        if (focus.near.has(node)) {
          // Neighbors are labeled while there are few enough to read; a hub's neighborhood stays unlabeled.
          if (focus.near.size <= HOVER_LABEL_LIMIT) result.forceLabel = true;
          result.zIndex = Math.max(1, (data.zIndex as number) || 0);
        } else {
          result.color = fadeToward(data.color as string, palette.background, DIMMED_ALPHA);
          result.ringColor = fadeToward(
            (data.ringColor as string) || palette.background,
            palette.background,
            DIMMED_ALPHA
          );
          result.label = null;
          result.forceLabel = false;
          result.zIndex = 0;
        }
      }
      return result;
    });
    sigma.setSetting('edgeReducer', (edge, data) => {
      const graph = sigma.getGraph();
      const focus = focusOf();
      const result = { ...data };
      const touchesFocus =
        !!focus && (graph.source(edge) === focus.node || graph.target(edge) === focus.node);
      if (hoveredEdgeRef.current === edge || touchesFocus) {
        result.color = palette.edgeHighlight;
        result.size = EDGE_HIGHLIGHT_SIZE;
        result.zIndex = 1;
      } else if (focus) {
        result.color = fadeToward(palette.edge, palette.background, 0.3);
        result.zIndex = 0;
      }
      if (!showLabel && hoveredEdgeRef.current !== edge) result.label = null;
      return result;
    });
  }, [sigma, theme, showLabel]);

  // The canvas follows its container's size (a banner above it closing, a panel opening), not only the window's.
  useEffect(() => {
    const container = sigma.getContainer();
    if (typeof ResizeObserver === 'undefined' || !container) return;
    const observer = new ResizeObserver(() => {
      // A container collapsed to zero (unmounting, or hidden) has nothing to draw; sigma throws on it.
      if (container.offsetWidth === 0 || container.offsetHeight === 0) return;
      sigma.resize();
      sigma.refresh({ skipIndexation: true });
    });
    observer.observe(container);
    return () => observer.disconnect();
  }, [sigma]);

  // Reset the tooltips while zoom in-zoom out
  useEffect(() => {
    const sigmaInstance = sigma.getCamera(); // Access the camera
    const handleCameraUpdate = () => {
      // Clear all tooltips when zoom or pan occurs
      setTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
      setEdgeTooltip({ visible: false, edgeId: '', x: 0, y: 0 });
    };

    // Attach the event listener for camera updates
    sigmaInstance.on('updated', handleCameraUpdate);

    // Cleanup the event listener on unmount
    return () => {
      sigmaInstance.removeListener('updated', handleCameraUpdate);
    };
  }, [sigma]);

  useEffect(() => {
    const palette = graphPalette(theme);
    const nodeIds = new Set(nodes.map((node) => node.id));
    const degree = new Map<string, number>();
    edges.forEach((edge) => {
      if (!nodeIds.has(edge.source) || !nodeIds.has(edge.target)) return;
      degree.set(edge.source, (degree.get(edge.source) || 0) + 1);
      if (edge.target !== edge.source) degree.set(edge.target, (degree.get(edge.target) || 0) + 1);
    });

    // A layout change moves the nodes that were already drawn from where they were; new nodes appear in place.
    const moving = transition && !transition.done && transition.from.size > 0 ? transition : null;
    const targets: Record<string, { x: number; y: number }> = {};
    nodes.forEach((node) => {
      const role = node.canvasRole;
      const expanded = role === 'expanded' || role === 'seed-expanded';
      const seed = role === 'seed';
      // A group of collapse related (closed or the anchor of an opened one) is drawn a little larger, with a ring.
      const group = node.nodeKind === 'group' || node.nodeKind === 'group-anchor';
      const start = moving?.from.get(node.id);
      if (start && (start.x !== node.x || start.y !== node.y)) {
        targets[node.id] = { x: node.x, y: node.y };
      }
      graph.addNode(node.id, {
        x: start && targets[node.id] ? start.x : node.x,
        y: start && targets[node.id] ? start.y : node.y,
        size: group
          ? nodeRadius(degree.get(node.id) || 0) + 2
          : nodeRadius(degree.get(node.id) || 0) + (expanded || seed ? 1 : 0),
        label: node.label,
        color: legends[node.type]?.color || typeColor(node.type, theme),
        // An expanded node has a ring in the primary color; a seed that is not expanded a neutral one.
        ringSize: expanded ? 2 : seed || group ? 1.5 : 0,
        ringColor: expanded ? palette.ring : palette.seedRing,
        gapSize: expanded || seed || group ? 2 : 1.5,
        gapColor: palette.background,
        forceLabel: !!node.alwaysShowLabel,
        zIndex: expanded || seed || group ? 1 : 0,
        vx: 0,
        vy: 0,
        isDragging: false,
        alwaysShowLabel: node.alwaysShowLabel,
        canvasRole: role,
      });
    });

    edges.forEach((edge) => {
      if (graph.hasNode(edge.source) && graph.hasNode(edge.target)) {
        graph.addEdgeWithKey(edge.id, edge.source, edge.target, {
          size: EDGE_SIZE,
          label: edge.label || edge.relationType || edge.id,
          color: palette.edge,
          type: 'arrow',
        });
      } else {
        console.warn(
          `Skipping edge ${edge.id}: source node ${edge.source} or target node ${edge.target} not found in graph`
        );
      }
    });

    loadGraph(graph);

    if (viewRef) {
      const saved = viewRef.current;
      // Only a view with an extent is kept (see saveView): after a single node the camera fits the new graph.
      if (saved && graph.order > 0) {
        sigma.setCustomBBox(saved.bbox);
        // Process again now: a refresh already scheduled by loadGraph would otherwise keep the fitted extent.
        sigma.refresh();
        sigma.getCamera().setState(saved.camera);
        if (!moving) revealOffscreenNodes();
      }
      saveView();
    }

    // After a structured layout the camera frames the new layout: sigma normalizes against the graph's own extent
    // again (and keeps doing so while the nodes move, so the graph stays in view) and the camera returns to its
    // fitted state, where nodes are drawn at their normal size.
    const fitting = !!transition && transition.fit && !transition.done;
    if (fitting && graph.order > 0) {
      sigma.setCustomBBox(null);
      sigma.refresh();
      sigma.getCamera().animatedReset({ duration: LAYOUT_TRANSITION_MS });
    }

    // The transition is marked played only when it has run to the end: a load undone before then (React runs effects
    // twice in development) plays it again instead of restoring the view from before it.
    let stopTransition: (() => void) | null = null;
    if (transition && !transition.done) {
      const active = transition;
      const finish = () => {
        stopTransition = null;
        active.done = true;
        if (active.fit) sigma.refresh();
        else revealOffscreenNodes();
      };
      if (moving && Object.keys(targets).length > 0) {
        stopTransition = animateNodes(
          sigma.getGraph(),
          targets,
          { duration: LAYOUT_TRANSITION_MS, easing: 'quadraticInOut' },
          finish
        );
      } else {
        const frame = requestAnimationFrame(finish);
        stopTransition = () => cancelAnimationFrame(frame);
      }
    }

    return () => {
      if (stopTransition) stopTransition();
      if (animationFrameRef.current) {
        cancelAnimationFrame(animationFrameRef.current);
      }
      sigma.removeAllListeners();
      graph.clear();
    };
  }, [gexfContent, loadGraph, sigma, nodes?.length, edges?.length]);

  useEffect(() => {
    const graph = sigma.getGraph();

    registerEvents({
      downNode: (e) => {
        // highlight as you already do
        setDraggedNode(e.node);
        isDraggingRef.current = false;
        graph.setNodeAttribute(e.node, 'highlighted', true);
        // ---- NEW: prepare group-drag state
        e.preventSigmaDefault?.();
        const startPointer = sigma.viewportToGraph({ x: e.event.x, y: e.event.y });
        dragStartGraphPosRef.current = startPointer;
        const selectedNode = nodes.find((node) => node.id === e.node);
        // Define "siblings": here we use graph neighbors; adjust if your domain differs
        const siblings =
          groupDragging && selectedNode?.type
            ? nodes.filter((node) => node.type === selectedNode?.type)
            : [];
        const draggedSet = new Set<string>([e.node, ...siblings.map((node) => node.id)]);

        draggedNodeRef.current = e.node;
        draggedSetRef.current = draggedSet;

        // Snapshot starting positions
        const starts = new Map<string, { x: number; y: number }>();
        draggedSet.forEach((id) => {
          const attrs =
            typeof graph.getNodeAttributes === 'function'
              ? graph.getNodeAttributes(id)
              : nodes.find((node) => node.id === id);
          if (!attrs || typeof attrs.x !== 'number' || typeof attrs.y !== 'number') return;
          starts.set(id, { x: attrs.x, y: attrs.y });
        });
        startPosRef.current = starts;
      },

      mousemovebody: (e) => {
        // ---- NEW: apply delta to the dragged set
        if (draggedNodeRef.current && dragStartGraphPosRef.current) {
          isDraggingRef.current = true;
          if (nodeTooltip?.visible) {
            setTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
          }
          if (edgeTooltip?.visible) {
            setEdgeTooltip({ visible: false, edgeId: '', x: 0, y: 0 });
          }
          const nowGraph = sigma.viewportToGraph({ x: e.x, y: e.y });
          const dx = nowGraph.x - dragStartGraphPosRef.current.x;
          const dy = nowGraph.y - dragStartGraphPosRef.current.y;

          const graph = sigma.getGraph();
          const starts = startPosRef.current;
          const draggedSet = draggedSetRef.current;

          // Update all nodes in one paint cycle
          draggedSet.forEach((id) => {
            const s = starts.get(id);
            if (!s) return;
            graph.setNodeAttribute(id, 'x', s.x + dx);
            graph.setNodeAttribute(id, 'y', s.y + dy);
          });

          // stop camera panning
          e.preventSigmaDefault();
          e.original?.preventDefault?.();
          e.original?.stopPropagation?.();
        }

        // If you later add edge dragging, keep your existing branch:
        if (draggedEdge) {
          e.preventSigmaDefault();
          e.original?.preventDefault?.();
          e.original?.stopPropagation?.();
        }
      },

      mouseup: () => {
        // clear old highlighting
        if (draggedNode) {
          sigma.getGraph().removeNodeAttribute(draggedNode, 'highlighted');
        }

        // ---- NEW: clear group-drag state
        draggedNodeRef.current = null;
        draggedSetRef.current.clear();
        startPosRef.current.clear();
        dragStartGraphPosRef.current = null;

        // your existing state clears
        if (draggedNode) setDraggedNode(null);
        if (draggedEdge) {
          sigma.getGraph().removeEdgeAttribute(draggedEdge, 'highlighted');
          setDraggedEdge(null);
        }
      },

      mousedown: () => {
        if (!sigma.getCustomBBox()) sigma.setCustomBBox(sigma.getBBox());
      },

      // clickNode / enterEdge / clickEdge / leaveEdge unchanged...
      clickNode: (event) => {
        if (isDraggingRef.current) {
          isDraggingRef.current = false;
          return;
        }
        const { x, y } = clientPoint(event.event?.original);
        const node = event.node;
        const { x: tooltipX, y: tooltipY } = calculateTooltipPosition(x, y);
        const clickedNode = nodes.find((currentNode) => currentNode.id === node);

        const openTooltip = () => {
          if (clickedNode && onNodeClick) {
            onNodeClick(clickedNode, { x: tooltipX, y: tooltipY });
            return;
          }
          setTooltip({ visible: true, nodeId: node, x: tooltipX, y: tooltipY });
          setEdgeTooltip({ visible: false, edgeId: '', x: 0, y: 0 });
        };

        if (!onNodeDoubleClick) {
          openTooltip();
          return;
        }
        // The tooltip opens under the pointer and would swallow the second click of a double-click, so wait until
        // a double-click can no longer follow.
        cancelPendingClick();
        pendingClickRef.current = setTimeout(() => {
          pendingClickRef.current = null;
          openTooltip();
        }, NODE_DOUBLE_CLICK_WINDOW_MS);
      },

      doubleClickNode: (event) => {
        if (!onNodeDoubleClick) return;
        event.preventSigmaDefault();
        cancelPendingClick();
        const clickedNode = nodes.find((currentNode) => currentNode.id === event.node);
        if (clickedNode) onNodeDoubleClick(clickedNode);
      },

      // ...rest of your handlers unchanged
      enterNode: (event) => {
        hoveredNodeRef.current = event.node;
        sigma.refresh({ skipIndexation: true });
      },
      leaveNode: () => {
        hoveredNodeRef.current = null;
        sigma.refresh({ skipIndexation: true });
      },
      enterEdge: (event) => {
        hoveredEdgeRef.current = event.edge;
        sigma.refresh({ skipIndexation: true });
      },
      clickEdge: (event) => {
        const { x, y } = clientPoint(event.event?.original);
        const edgeId = event.edge;
        const { x: tooltipX, y: tooltipY } = calculateTooltipPosition(x, y);
        const clickedEdge = edges.find((currentEdge) => currentEdge.id === edgeId);

        if (clickedEdge && onEdgeClick) {
          onEdgeClick(clickedEdge, { x: tooltipX, y: tooltipY });
          return;
        }

        setEdgeTooltip({ visible: true, edgeId, x: tooltipX, y: tooltipY });
        setTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
      },
      leaveEdge: () => {
        hoveredEdgeRef.current = null;
        sigma.refresh({ skipIndexation: true });
      },
    });
  }, [
    registerEvents,
    sigma,
    nodeTooltip?.visible,
    edgeTooltip?.visible,
    draggedNode,
    draggedEdge,
    theme,
    groupDragging,
    nodes,
    edges,
    onNodeClick,
    onEdgeClick,
    onNodeDoubleClick,
    cancelPendingClick,
  ]);
  return null;
};

export default GraphLoader;
