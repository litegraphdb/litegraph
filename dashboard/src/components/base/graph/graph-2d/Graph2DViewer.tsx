import { SigmaContainer } from '@react-sigma/core';
import { createNodeBorderProgram } from '@sigma/node-border';
import { MultiDirectedGraph } from 'graphology';
import React, { Dispatch, SetStateAction, useEffect, useMemo, useRef, useState } from 'react';
import { createEdgeArrowProgram, EdgeRectangleProgram } from 'sigma/rendering';
import SigmaGraphLoader, { LayoutTransition, SigmaView } from './SigmaGraphLoader';
import { GraphEdgeTooltip, GraphNodeTooltip } from '../types';
import { EdgeData, NodeData } from '@/lib/graph/types';
import { uuid } from '@/utils/stringUtils';
import { useAppContext } from '@/hooks/appHooks';
import { LightGraphTheme } from '@/theme/theme';
import { drawHaloLabel, graphPalette } from './graphStyle';

// Nodes: an optional outer ring (expanded, seed, hovered, dragged), a ring in the background color that keeps
// overlapping nodes apart, then the fill.
const NodeRingProgram = createNodeBorderProgram({
  borders: [
    {
      size: { attribute: 'ringSize', defaultValue: 0, mode: 'pixels' },
      color: { attribute: 'ringColor' },
    },
    {
      size: { attribute: 'gapSize', defaultValue: 1.5, mode: 'pixels' },
      color: { attribute: 'gapColor' },
    },
    { size: { fill: true }, color: { attribute: 'color' } },
  ],
});

// Small arrow heads: about 6 px long and 5 px wide on the 0.8 px edges (see EDGE_SIZE).
const EdgeSmallArrowProgram = createEdgeArrowProgram({
  lengthToThicknessRatio: 8,
  widenessToThicknessRatio: 6,
});

const LABEL_FONT = LightGraphTheme.fontFamily;

interface Graph2DViewerProps {
  show3d: boolean;
  selectedGraphRedux: string;
  nodes: NodeData[];
  edges: EdgeData[];
  gexfContent: string;
  setTooltip: Dispatch<SetStateAction<GraphNodeTooltip>>;
  setEdgeTooltip: Dispatch<SetStateAction<GraphEdgeTooltip>>;
  nodeTooltip: GraphNodeTooltip;
  edgeTooltip: GraphEdgeTooltip;
  showGraphHorizontal: boolean;
  topologicalSortNodes: boolean;
  showLabel: boolean;
  groupDragging?: boolean;
  legends?: Record<string, { legend: string; color: string }>;
  onNodeClick?: (node: NodeData, position: { x: number; y: number }) => void;
  onEdgeClick?: (edge: EdgeData, position: { x: number; y: number }) => void;
  onNodeDoubleClick?: (node: NodeData) => void;
  // Keeps the camera when the nodes change (the canvas modes), instead of fitting the whole graph again.
  preserveView?: boolean;
  // Nodes that change position move there (the canvas modes); with `fitAfterMove`, the camera then frames the graph.
  animatePositions?: boolean;
  fitAfterMove?: boolean;
}
const Graph2DViewer = ({
  show3d,
  selectedGraphRedux,
  nodes,
  edges,
  gexfContent,
  setTooltip,
  setEdgeTooltip,
  nodeTooltip,
  edgeTooltip,
  showGraphHorizontal,
  topologicalSortNodes,
  showLabel,
  groupDragging = false,
  legends = {},
  onNodeClick,
  onEdgeClick,
  onNodeDoubleClick,
  preserveView = false,
  animatePositions = false,
  fitAfterMove = false,
}: Graph2DViewerProps) => {
  const [refId, setRefId] = useState<string>(uuid());
  const { theme } = useAppContext();
  const viewRef = useRef<SigmaView | null>(null);

  useEffect(() => {
    viewRef.current = null;
  }, [selectedGraphRedux, preserveView]);

  const settings = useMemo(() => {
    const palette = graphPalette(theme);
    return {
      enableEdgeEvents: true,
      defaultNodeType: 'ring',
      defaultEdgeType: 'arrow',
      defaultNodeColor: palette.unknownNode,
      defaultEdgeColor: palette.edge,
      nodeProgramClasses: { ring: NodeRingProgram, circle: NodeRingProgram },
      edgeProgramClasses: { arrow: EdgeSmallArrowProgram, line: EdgeRectangleProgram },
      labelFont: LABEL_FONT,
      labelSize: 12,
      labelWeight: '600',
      labelDensity: 0.6,
      labelRenderedSizeThreshold: 0,
      renderLabels: true,
      renderEdgeLabels: showLabel,
      edgeLabelFont: LABEL_FONT,
      edgeLabelSize: 11,
      edgeLabelColor: { color: palette.labelMuted },
      zIndex: true,
      // The container can be momentarily zero-sized while the page lays out (or while the canvas unmounts).
      allowInvalidContainer: true,
      // Thin, antialiased edges (sigma's default minimum is 1.7 px).
      minEdgeThickness: 0.8,
      antiAliasingFeather: 1,
      minCameraRatio: 0.05,
      maxCameraRatio: 10,
      stagePadding: 56,
      // Labels sit under the node with a halo in the background color. Nodes marked forceLabel (seeds, expanded
      // nodes, the hovered neighborhood) always get one; the rest only with "show labels" on.
      defaultDrawNodeLabel: (
        context: CanvasRenderingContext2D,
        data: { x: number; y: number; size: number; label: string | null; forceLabel?: boolean },
        drawSettings: { labelSize: number; labelWeight: string; labelFont: string }
      ) => {
        if (!showLabel && !data.forceLabel) return;
        drawHaloLabel(context, data, {
          font: `${drawSettings.labelWeight} ${drawSettings.labelSize}px ${drawSettings.labelFont}`,
          color: palette.label,
          halo: palette.background,
        });
      },
      defaultDrawNodeHover: (
        context: CanvasRenderingContext2D,
        data: { x: number; y: number; size: number; label: string | null },
        drawSettings: { labelSize: number; labelFont: string }
      ) => {
        drawHaloLabel(context, data, {
          font: `700 ${drawSettings.labelSize}px ${drawSettings.labelFont}`,
          color: palette.label,
          halo: palette.background,
        });
      },
    };
  }, [theme, showLabel]);

  // Where each node was drawn last, and the transition from there to the current nodes. The transition is made once
  // per nodes array (a remount of the sigma container reuses it, and it is marked done once played).
  const lastPositionsRef = useRef<Map<string, { x: number; y: number }>>(new Map());
  const transitionRef = useRef<{ nodes: NodeData[]; transition: LayoutTransition } | null>(null);
  if (animatePositions && transitionRef.current?.nodes !== nodes) {
    transitionRef.current = {
      nodes,
      transition: { from: lastPositionsRef.current, fit: fitAfterMove, done: false },
    };
  }
  useEffect(() => {
    lastPositionsRef.current = new Map(
      (nodes || []).map((node) => [node.id, { x: node.x, y: node.y }])
    );
  }, [nodes]);

  useEffect(() => {
    // An emptied canvas starts over with a fitted camera.
    if (!nodes || nodes.length === 0) viewRef.current = null;
    setRefId(uuid());
    // console.log('nodes on graph 2d viewer', { nodes, edges });
  }, [nodes, edges, showGraphHorizontal, theme, topologicalSortNodes, showLabel]);

  return (
    <SigmaContainer
      className={show3d ? 'd-none' : ''}
      key={refId} // Force re-render when the context changes
      style={{ height: '100%' }}
      settings={settings}
      graph={MultiDirectedGraph}
    >
      <SigmaGraphLoader
        gexfContent={''}
        setTooltip={setTooltip}
        setEdgeTooltip={setEdgeTooltip}
        nodeTooltip={nodeTooltip}
        edgeTooltip={edgeTooltip}
        nodes={nodes}
        edges={edges}
        groupDragging={groupDragging}
        legends={legends}
        onNodeClick={onNodeClick}
        onEdgeClick={onEdgeClick}
        onNodeDoubleClick={onNodeDoubleClick}
        viewRef={preserveView ? viewRef : undefined}
        showLabel={showLabel}
        transition={animatePositions ? transitionRef.current?.transition : null}
      />
    </SigmaContainer>
  );
};

export default Graph2DViewer;
