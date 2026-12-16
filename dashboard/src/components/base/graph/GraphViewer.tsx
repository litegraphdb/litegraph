'use client';
import { Dispatch, SetStateAction, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { createPortal } from 'react-dom';
import Graph2DViewer from './graph-2d/Graph2DViewer';
import { useAppSelector } from '@/lib/store/hooks';
import { useAppContext } from '@/hooks/appHooks';
import { GraphEdgeTooltip, GraphNodeTooltip } from './types';
import NodeToolTip from './NodeToolTip';
import { RootState } from '@/lib/store/store';
import PageLoading from '../loading/PageLoading';
import EdgeToolTip from './EdgeTooltip';
import AddEditNode from '@/page/nodes/components/AddEditNode';
import AddEditEdge from '@/page/edges/components/AddEditEdge';
import FallBack, { FallBackEnums } from '../fallback/FallBack';
import styles from './graph.module.scss';
import { useLazyLoadEdgesAndNodes } from '@/hooks/entityHooks';
import GraphLoader3d from './GraphLoader3d';
import LitegraphFlex from '../flex/Flex';
import LitegraphText from '../typograpghy/Text';
import { Alert, Popconfirm, Segmented, Spin, Switch } from 'antd';
import ProgressBar from './ProgressBar';
import LitegraphTooltip from '../tooltip/Tooltip';
import ErrorBoundary from '@/hoc/ErrorBoundary';
import { getLegendsForNodes } from './utils';
import { MAX_VISUALIZABLE_NODES } from '@/constants/constant';
import {
  ClearOutlined,
  ControlOutlined,
  ExportOutlined,
  PlusOutlined,
  RedoOutlined,
} from '@ant-design/icons';
import LitegraphButton from '../button/Button';
import LitegraphDropdown from '../dropdown/Dropdown';
import LitegraphModal from '../modal/Modal';
import ExportSubgraphModal from './ExportSubgraphModal';
import { Node } from 'litegraphdb/dist/types/types';
import { EdgeData } from '@/lib/graph/types';
import { GraphViewMode, readCanvasArrangement, writeCanvasArrangement } from '@/hooks/useGraphMode';
import { CanvasLayout } from '@/lib/graph/canvas';
import { useGraphCanvas } from '@/hooks/useGraphCanvas';
import { CanvasNodeSearchResult } from '@/lib/sdk/graphExplorer';
import ExploreStartPanel from './explore/ExploreStartPanel';
import SearchStartPanel from './explore/SearchStartPanel';
import exploreStyles from './explore/explore.module.scss';
import { NodeData } from '@/lib/graph/types';
import { defaultEdgeTooltip, defaultNodeTooltip } from './constant';
import { buildCollapsibleDisplayGraph, DEFAULT_COLLAPSE_THRESHOLD } from '@/lib/graph/smartLayout';

// Clearing a canvas with more nodes than this asks first.
export const CLEAR_CANVAS_CONFIRM_THRESHOLD = 20;

const GraphViewer = ({
  nodeTooltip,
  edgeTooltip,
  setNodeTooltip,
  setEdgeTooltip,
  isAddEditNodeVisible,
  setIsAddEditNodeVisible,
  isAddEditEdgeVisible,
  setIsAddEditEdgeVisible,
  onRefetchReady,
  controlsPortalTarget,
  mode = 'full',
}: {
  nodeTooltip: GraphNodeTooltip;
  edgeTooltip: GraphEdgeTooltip;
  setNodeTooltip: Dispatch<SetStateAction<GraphNodeTooltip>>;
  setEdgeTooltip: Dispatch<SetStateAction<GraphEdgeTooltip>>;
  isAddEditNodeVisible: boolean;
  setIsAddEditNodeVisible: Dispatch<SetStateAction<boolean>>;
  isAddEditEdgeVisible: boolean;
  setIsAddEditEdgeVisible: Dispatch<SetStateAction<boolean>>;
  onRefetchReady?: (refetch: () => void) => void;
  controlsPortalTarget?: HTMLElement | null;
  /** How the canvas starts: every node (default), explore from a node, or seed from a search. */
  mode?: GraphViewMode;
}) => {
  const t = useTranslations('graphViewer');
  const tExplore = useTranslations('graphViewer.explore');
  const isFull = mode === 'full';
  const tImportExport = useTranslations('importExport');
  // Redux state for the list of graphs
  const [containerDivHeightAndWidth, setContainerDivHeightAndWidth] = useState<{
    height?: number;
    width?: number;
  }>({
    height: undefined,
    width: undefined,
  });
  const [show3d, setShow3d] = useState(false);
  const [topologicalSortNodes, setTopologicalSortNodes] = useState(false);
  const [showGraphHorizontal, setShowGraphHorizontal] = useState(false);
  const [showGraphLegend, setShowGraphLegend] = useState(true);
  const [showMoreThanSupportedNodesWarning, setShowMoreThanSupportedNodesWarning] = useState(true);
  const [showLabel, setShowLabel] = useState(false);
  const [groupDragging, setGroupDragging] = useState(false);
  const [collapseRelatedNodes, setCollapseRelatedNodes] = useState(true);
  const [expandedClusterIds, setExpandedClusterIds] = useState<Set<string>>(new Set());
  const [isControlsOpen, setIsControlsOpen] = useState(false);
  const [isExportSubgraphModalVisible, setIsExportSubgraphModalVisible] = useState(false);
  const [isSearchMoreVisible, setIsSearchMoreVisible] = useState(false);
  const selectedGraphRedux = useAppSelector((state: RootState) => state.liteGraph.selectedGraph);
  const tenant = useAppSelector((state: RootState) => state.liteGraph.tenant);
  const tenantGuid = (tenant as { GUID?: string } | null | undefined)?.GUID || '';
  const ref = useRef<HTMLDivElement>(null);
  // The canvas size the structured layouts take their shape from, in steps of 40 px so a resize by a few pixels
  // does not place the nodes again.
  const layoutViewport = useMemo(() => {
    const { width, height } = containerDivHeightAndWidth;
    if (!width || !height) return undefined;
    return {
      width: Math.max(40, Math.round(width / 40) * 40),
      height: Math.max(40, Math.round(height / 40) * 40),
    };
  }, [containerDivHeightAndWidth]);
  // The full graph is only loaded in the Full graph mode; the other modes build a canvas on demand.
  const fullGraph = useLazyLoadEdgesAndNodes(
    isFull ? selectedGraphRedux : '',
    showGraphHorizontal,
    topologicalSortNodes,
    MAX_VISUALIZABLE_NODES,
    layoutViewport
  );
  const {
    nodes,
    edges,
    rawEdges,
    refetch,
    isError,
    nodesFirstResult,
    edgesFirstResult,
    isLoading: isGraphLoading,
    isNodesLoading,
    isEdgesLoading,
    hasMoreThanSupportedNodes,
    isCyclic,
  } = fullGraph;
  const canvas = useGraphCanvas({ graphGuid: selectedGraphRedux || '', tenantGuid });
  const local = isFull
    ? {
        updateLocalNode: fullGraph.updateLocalNode,
        addLocalNode: fullGraph.addLocalNode,
        removeLocalNode: fullGraph.removeLocalNode,
        updateLocalEdge: fullGraph.updateLocalEdge,
        addLocalEdge: fullGraph.addLocalEdge,
        removeLocalEdge: fullGraph.removeLocalEdge,
      }
    : {
        updateLocalNode: canvas.updateLocalNode,
        addLocalNode: canvas.addLocalNode,
        removeLocalNode: canvas.removeLocalNode,
        updateLocalEdge: canvas.updateLocalEdge,
        addLocalEdge: canvas.addLocalEdge,
        removeLocalEdge: canvas.removeLocalEdge,
      };
  const isLoading = isFull ? isGraphLoading : canvas.isLoading;
  const activeNodes = isFull ? nodes : canvas.nodes;
  const activeEdges = isFull ? edges : canvas.edges;
  const { theme } = useAppContext();
  const legends = getLegendsForNodes(activeNodes, theme);
  // The layout shown in Controls: Full graph has label or depth; the canvas modes also free.
  const canvasArrangement = canvas.arrangement;
  const layoutValue: CanvasLayout = isFull
    ? topologicalSortNodes
      ? 'depth'
      : 'label'
    : canvasArrangement.layout;
  const layoutHorizontal = isFull ? showGraphHorizontal : canvasArrangement.horizontal;
  const layoutIsCyclic = isFull ? isCyclic : canvas.isCyclic;
  // Collapse related nodes applies under the depth layout, in every mode.
  const useLayouts = layoutValue === 'depth';

  const displayGraph = useMemo(() => {
    if (!useLayouts) {
      return {
        nodes: activeNodes,
        edges: activeEdges,
        collapsibleClusterIds: [] as string[],
        collapsedClusterIds: [] as string[],
        expandedClusterIds: [] as string[],
      };
    }

    return buildCollapsibleDisplayGraph(activeNodes, activeEdges, {
      collapseThreshold: DEFAULT_COLLAPSE_THRESHOLD,
      collapseRelatedNodes,
      expandedClusterIds,
      viewport: layoutViewport,
      horizontal: layoutHorizontal,
    });
  }, [
    activeNodes,
    activeEdges,
    useLayouts,
    collapseRelatedNodes,
    expandedClusterIds,
    layoutViewport,
    layoutHorizontal,
  ]);

  // The canvas modes lay out for the canvas size too.
  const setCanvasViewport = canvas.setViewport;
  useEffect(() => {
    if (layoutViewport) setCanvasViewport(layoutViewport);
  }, [layoutViewport, setCanvasViewport]);

  useEffect(() => {
    setShow3d(false);
  }, [selectedGraphRedux]);

  useEffect(() => {
    setExpandedClusterIds(new Set());
  }, [
    selectedGraphRedux,
    topologicalSortNodes,
    showGraphHorizontal,
    canvasArrangement.layout,
    canvasArrangement.horizontal,
  ]);

  // The canvas layout is remembered per graph and mode for the session.
  const setCanvasArrangement = canvas.setArrangement;
  useEffect(() => {
    if (isFull || !selectedGraphRedux) return;
    setCanvasArrangement(readCanvasArrangement(selectedGraphRedux, mode));
  }, [isFull, selectedGraphRedux, mode, setCanvasArrangement]);

  const handleLayoutChange = useCallback(
    (value: CanvasLayout) => {
      if (isFull) {
        setTopologicalSortNodes(value === 'depth');
        return;
      }
      const next = { layout: value, horizontal: canvasArrangement.horizontal };
      setCanvasArrangement(next);
      if (selectedGraphRedux) writeCanvasArrangement(selectedGraphRedux, mode, next);
    },
    [isFull, canvasArrangement.horizontal, setCanvasArrangement, selectedGraphRedux, mode]
  );

  const handleHorizontalChange = useCallback(
    (checked: boolean) => {
      if (isFull) {
        setShowGraphHorizontal(checked);
        return;
      }
      const next = { layout: canvasArrangement.layout, horizontal: checked };
      setCanvasArrangement(next);
      if (selectedGraphRedux) writeCanvasArrangement(selectedGraphRedux, mode, next);
    },
    [isFull, canvasArrangement.layout, setCanvasArrangement, selectedGraphRedux, mode]
  );

  useEffect(() => {
    if (!topologicalSortNodes || !collapseRelatedNodes) {
      setExpandedClusterIds(new Set());
    }
  }, [topologicalSortNodes, collapseRelatedNodes]);

  useEffect(() => {
    const handleResize = () => {
      setContainerDivHeightAndWidth({
        height: ref.current?.clientHeight,
        width: ref.current?.clientWidth,
      });
    };

    handleResize();
    // Follow the container, not only the window: it also changes size when a banner above it closes.
    const element = ref.current;
    if (typeof ResizeObserver !== 'undefined' && element) {
      const observer = new ResizeObserver(handleResize);
      observer.observe(element);
      return () => observer.disconnect();
    }
    window.addEventListener('resize', handleResize);
    return () => {
      window.removeEventListener('resize', handleResize);
    };
  }, []);

  const onRefetchReadyRef = useRef(onRefetchReady);
  onRefetchReadyRef.current = onRefetchReady;

  const canvasRefresh = canvas.refresh;
  const refreshFn = isFull ? refetch : canvasRefresh;
  useEffect(() => {
    if (refreshFn && onRefetchReadyRef.current) {
      onRefetchReadyRef.current(() => {
        void refreshFn();
      });
    }
  }, [refreshFn]);

  const clearGraphTooltips = useCallback(() => {
    setNodeTooltip(defaultNodeTooltip);
    setEdgeTooltip(defaultEdgeTooltip);
  }, [setNodeTooltip, setEdgeTooltip]);

  const handleDisplayNodeClick = useCallback(
    (node: NodeData, position: { x: number; y: number }) => {
      if (node.nodeKind === 'group' && node.groupTargetId) {
        clearGraphTooltips();
        setExpandedClusterIds((currentExpandedClusterIds) => {
          const nextExpandedClusterIds = new Set(currentExpandedClusterIds);
          nextExpandedClusterIds.add(node.groupTargetId || '');
          return nextExpandedClusterIds;
        });
        return;
      }

      if (node.nodeKind === 'group-anchor' && node.groupTargetId) {
        clearGraphTooltips();
        setExpandedClusterIds((currentExpandedClusterIds) => {
          const nextExpandedClusterIds = new Set(currentExpandedClusterIds);
          nextExpandedClusterIds.delete(node.groupTargetId || '');
          return nextExpandedClusterIds;
        });
        return;
      }

      setEdgeTooltip(defaultEdgeTooltip);
      setNodeTooltip({
        visible: true,
        nodeId: node.id,
        x: position.x,
        y: position.y,
      });
    },
    [clearGraphTooltips, setNodeTooltip, setEdgeTooltip]
  );

  const handleDisplayEdgeClick = useCallback(
    (edge: EdgeData, position: { x: number; y: number }) => {
      if (edge.isSynthetic) {
        clearGraphTooltips();
        return;
      }

      setNodeTooltip(defaultNodeTooltip);
      setEdgeTooltip({
        visible: true,
        edgeId: edge.id,
        x: position.x,
        y: position.y,
      });
    },
    [clearGraphTooltips, setNodeTooltip, setEdgeTooltip]
  );

  const handleToggle3d = useCallback(
    (checked: boolean) => {
      setShow3d(checked);
      setNodeTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
      setEdgeTooltip({ visible: false, edgeId: '', x: 0, y: 0 });
    },
    [setNodeTooltip, setEdgeTooltip]
  );

  const handleNodeDoubleClick = useCallback(
    (node: NodeData) => {
      // Group nodes of collapse related stand for several nodes; a single click opens or closes them instead.
      if (node.nodeKind === 'group' || node.nodeKind === 'group-anchor') return;
      clearGraphTooltips();
      canvas.toggle(node.id);
    },
    [clearGraphTooltips, canvas.toggle]
  );

  const handleExplorePick = useCallback(
    (node: Node) => {
      setIsSearchMoreVisible(false);
      void canvas.startFrom(node);
    },
    [canvas.startFrom]
  );

  const handleSearchResults = useCallback(
    async (result: CanvasNodeSearchResult, includeNeighbors: boolean) => {
      setIsSearchMoreVisible(false);
      const merged = await canvas.seedFromSearch(result.nodes, includeNeighbors);
      if (merged.failed) return;
      const found = result.truncated
        ? tExplore('searchTruncated', { shown: result.nodes.length, total: result.total })
        : tExplore('searchResults', { count: result.nodes.length });
      canvas.setNotice(
        merged.capped ? `${found} ${tExplore('capNotice', { max: canvas.maxNodes })}` : found,
        merged.capped || result.truncated ? 'warning' : 'info'
      );
    },
    [canvas.seedFromSearch, canvas.setNotice, canvas.maxNodes, tExplore]
  );

  const handleClearCanvas = useCallback(() => {
    clearGraphTooltips();
    canvas.clear();
  }, [clearGraphTooltips, canvas.clear]);

  const tooltipNodeOnCanvas =
    !isFull && nodeTooltip.visible && canvas.nodes.some((node) => node.id === nodeTooltip.nodeId);
  const nodeCanvasActions = tooltipNodeOnCanvas
    ? {
        expanded: canvas.isExpanded(nodeTooltip.nodeId),
        collapseCount: canvas.collapseCount(nodeTooltip.nodeId),
        busy: canvas.busyNodeId === nodeTooltip.nodeId,
        onExpand: () => {
          const id = nodeTooltip.nodeId;
          clearGraphTooltips();
          void canvas.expand(id);
        },
        onCollapse: () => {
          const id = nodeTooltip.nodeId;
          clearGraphTooltips();
          canvas.collapse(id);
        },
        onRemove: () => {
          const id = nodeTooltip.nodeId;
          clearGraphTooltips();
          canvas.remove([id]);
        },
      }
    : undefined;

  const busyName = canvas.busyNodeId
    ? canvas.nodes.find((node) => node.id === canvas.busyNodeId)?.label || canvas.busyNodeId
    : null;

  const renderStartPanel = (framed: boolean) => (
    <>
      {mode === 'search' ? (
        <SearchStartPanel
          graphGuid={selectedGraphRedux || ''}
          tenantGuid={tenantGuid}
          maxNodes={canvas.maxNodes}
          onResults={handleSearchResults}
          disabled={canvas.isLoading}
          framed={framed}
        />
      ) : (
        <ExploreStartPanel
          graphGuid={selectedGraphRedux || ''}
          tenantGuid={tenantGuid}
          onPick={handleExplorePick}
          disabled={canvas.busyNodeId !== null}
          framed={framed}
        />
      )}
    </>
  );

  const clearButton = (
    <LitegraphButton
      size="small"
      icon={<ClearOutlined />}
      onClick={canvas.nodeCount > CLEAR_CANVAS_CONFIRM_THRESHOLD ? undefined : handleClearCanvas}
      data-testid="canvas-clear"
    >
      {tExplore('clearCanvas')}
    </LitegraphButton>
  );

  const canvasOverlay = !isFull ? (
    <>
      <div className={exploreStyles.canvasStatus} data-testid="canvas-status" aria-live="polite">
        {tExplore('status', { nodes: canvas.nodeCount, edges: canvas.edgeCount })}
      </div>
      <div className={exploreStyles.canvasActions}>
        <LitegraphButton
          size="small"
          icon={<PlusOutlined />}
          onClick={() => setIsSearchMoreVisible(true)}
          data-testid="canvas-search-more"
        >
          {tExplore('searchMore')}
        </LitegraphButton>
        {canvas.nodeCount > CLEAR_CANVAS_CONFIRM_THRESHOLD ? (
          <Popconfirm
            title={tExplore('clearConfirmTitle')}
            description={tExplore('clearConfirmText', { count: canvas.nodeCount })}
            okText={tExplore('clearCanvas')}
            cancelText={tExplore('cancel')}
            onConfirm={handleClearCanvas}
          >
            {clearButton}
          </Popconfirm>
        ) : (
          clearButton
        )}
      </div>
      {(canvas.busyNodeId || canvas.isLoading) && (
        <LitegraphFlex align="center" gap={8} className={exploreStyles.canvasBusy} role="status">
          <Spin size="small" />
          <LitegraphText type="secondary" fontSize={12} data-testid="canvas-busy">
            {busyName ? tExplore('expanding', { name: busyName }) : tExplore('loading')}
          </LitegraphText>
        </LitegraphFlex>
      )}
    </>
  ) : null;

  const canvasNotice =
    !isFull && canvas.notice ? (
      <Alert
        type={canvas.notice.type}
        showIcon
        closable
        onClose={() => canvas.setNotice(null)}
        className={exploreStyles.canvasNotice}
        message={canvas.notice.text}
        data-testid="canvas-notice"
      />
    ) : null;

  const loadingIndicator = isNodesLoading ? (
    <div className={styles.progressContainer}>
      <ProgressBar
        loaded={nodes.length}
        total={Math.min(nodesFirstResult?.TotalRecords || 0, MAX_VISUALIZABLE_NODES)}
        label={t('loadingNodes')}
      />
    </div>
  ) : isEdgesLoading ? (
    <div className={styles.progressContainer}>
      <ProgressBar
        loaded={rawEdges.length}
        total={edgesFirstResult?.TotalRecords || 0}
        label={t('loadingEdges')}
      />
    </div>
  ) : null;

  const controlsDropdown = selectedGraphRedux ? (
    <LitegraphDropdown
      open={isControlsOpen}
      onOpenChange={setIsControlsOpen}
      trigger={['click']}
      placement="bottomLeft"
      popupRender={() => (
        <div
          className={styles.controlsDropdown}
          onClick={(event) => {
            event.stopPropagation();
          }}
        >
          <LitegraphFlex vertical gap={10}>
            {!isFull && (
              <>
                <LitegraphButton
                  type="text"
                  icon={<ExportOutlined />}
                  className={styles.controlsActionButton}
                  disabled={canvas.nodeCount === 0}
                  onClick={() => {
                    setIsExportSubgraphModalVisible(true);
                    setIsControlsOpen(false);
                  }}
                >
                  {tImportExport('exportSubgraph')}
                </LitegraphButton>
              </>
            )}
            {!isFull && <div className={styles.controlsDivider} />}
            <LitegraphFlex align="center" justify="space-between" className={styles.controlRow}>
              <span>{t('controls.threeD')}</span>
              <Switch
                disabled={isNodesLoading || isEdgesLoading}
                checked={show3d}
                onChange={handleToggle3d}
                size="small"
                data-testid="3d-switch"
              />
            </LitegraphFlex>
            {!show3d && (
              <>
                {/* How the nodes are arranged. Full graph: rows per label (the default) or by depth along the edges.
                    Explore and Search add Free (nodes stay where they were placed, the default). */}
                <LitegraphFlex vertical gap={6} className={styles.controlRow}>
                  <span>{t('controls.layout')}</span>
                  <Segmented<CanvasLayout>
                    block
                    size="small"
                    value={layoutValue}
                    onChange={handleLayoutChange}
                    data-testid="layout-switch"
                    options={[
                      ...(isFull
                        ? []
                        : [
                            {
                              value: 'free' as CanvasLayout,
                              label: (
                                <LitegraphTooltip title={t('controls.layoutFreeTooltip')}>
                                  <span data-testid="layout-free">{t('controls.layoutFree')}</span>
                                </LitegraphTooltip>
                              ),
                            },
                          ]),
                      {
                        value: 'label' as CanvasLayout,
                        label: (
                          <span data-testid="layout-label">{t('controls.layoutByLabel')}</span>
                        ),
                      },
                      {
                        value: 'depth' as CanvasLayout,
                        label: (
                          <LitegraphTooltip
                            title={layoutIsCyclic ? t('controls.depthAwareTooltip') : ''}
                          >
                            <span data-testid="layout-depth">{t('controls.layoutByDepth')}</span>
                          </LitegraphTooltip>
                        ),
                      },
                    ]}
                  />
                </LitegraphFlex>
                <LitegraphFlex align="center" justify="space-between" className={styles.controlRow}>
                  <span>{t('controls.horizontalLayout')}</span>
                  <Switch
                    size="small"
                    checked={layoutHorizontal}
                    disabled={layoutValue === 'free'}
                    onChange={handleHorizontalChange}
                    data-testid="layout-horizontal"
                  />
                </LitegraphFlex>
                {layoutValue === 'depth' && (
                  <LitegraphFlex
                    align="center"
                    justify="space-between"
                    className={styles.controlRow}
                  >
                    <LitegraphTooltip title={t('controls.collapseRelatedTooltip')}>
                      <span>{t('controls.collapseRelatedNodes')}</span>
                    </LitegraphTooltip>
                    <Switch
                      size="small"
                      checked={collapseRelatedNodes}
                      onChange={(checked) => setCollapseRelatedNodes(checked)}
                      data-testid="layout-collapse-related"
                    />
                  </LitegraphFlex>
                )}
              </>
            )}
            {!show3d && (
              <LitegraphFlex align="center" justify="space-between" className={styles.controlRow}>
                <span>{t('controls.dragByLabel')}</span>
                <Switch
                  size="small"
                  checked={groupDragging}
                  onChange={(checked) => setGroupDragging(checked)}
                />
              </LitegraphFlex>
            )}
            <LitegraphFlex align="center" justify="space-between" className={styles.controlRow}>
              <span>{t('controls.showGraphLegend')}</span>
              <Switch
                size="small"
                checked={showGraphLegend}
                onChange={(checked) => setShowGraphLegend(checked)}
              />
            </LitegraphFlex>
            <LitegraphFlex align="center" justify="space-between" className={styles.controlRow}>
              <span>{t('controls.showNodeName')}</span>
              <Switch
                size="small"
                checked={showLabel}
                onChange={(checked) => setShowLabel(checked)}
              />
            </LitegraphFlex>
            {useLayouts &&
              displayGraph.collapsibleClusterIds.length > 0 &&
              expandedClusterIds.size > 0 && (
                <>
                  <div className={styles.controlsDivider} />
                  <LitegraphButton
                    type="text"
                    icon={<RedoOutlined />}
                    className={styles.controlsActionButton}
                    onClick={() => {
                      setExpandedClusterIds(new Set());
                      setIsControlsOpen(false);
                    }}
                  >
                    {t('controls.collapseExpanded')}
                  </LitegraphButton>
                </>
              )}
          </LitegraphFlex>
        </div>
      )}
    >
      <LitegraphButton type="link" icon={<ControlOutlined />} weight={600}>
        {t('controls.button')}
      </LitegraphButton>
    </LitegraphDropdown>
  ) : null;

  const inlineControls = !controlsPortalTarget ? controlsDropdown : null;
  const shouldRenderToolbar = Boolean(loadingIndicator || inlineControls);
  const toolbarJustify =
    loadingIndicator && inlineControls
      ? 'space-between'
      : loadingIndicator
        ? 'flex-start'
        : 'flex-end';

  return (
    <div className={styles.viewerRoot}>
      {controlsPortalTarget && controlsDropdown
        ? createPortal(controlsDropdown, controlsPortalTarget)
        : null}
      {shouldRenderToolbar && (
        <LitegraphFlex
          justify={toolbarJustify}
          align="center"
          style={{ marginTop: '-10px' }}
          className="mb-sm"
        >
          {loadingIndicator}
          {inlineControls}
        </LitegraphFlex>
      )}
      <ErrorBoundary>
        <div className={styles.graphContainer} ref={ref}>
          <>
            {!isFull && canvas.nodeCount === 0 ? (
              canvas.isLoading || canvas.busyNodeId ? (
                <PageLoading />
              ) : (
                <div className={exploreStyles.startContainer}>{renderStartPanel(true)}</div>
              )
            ) : isFull && isError ? (
              <FallBack className={styles.emptyState} type={FallBackEnums.ERROR} retry={refetch}>
                {t('errorLoadingGraph')}
              </FallBack>
            ) : isFull && isLoading && nodes.length === 0 ? (
              <PageLoading />
            ) : isFull && !nodes.length && !isLoading ? (
              <FallBack className={styles.emptyState} type={FallBackEnums.EMPTY}>
                {t('noNodes')}
              </FallBack>
            ) : (
              <>
                {showGraphLegend && (
                  <LitegraphFlex className={styles.legendContainer} gap={15}>
                    {Object.values(legends).map((legend) => (
                      <LitegraphFlex key={legend.legend} align="center" gap={5}>
                        <div
                          className={styles.legendColor}
                          style={{ backgroundColor: legend.color }}
                        />
                        <span>{legend.legend}</span>
                      </LitegraphFlex>
                    ))}
                  </LitegraphFlex>
                )}
                {canvasOverlay}
                {isFull && showMoreThanSupportedNodesWarning && hasMoreThanSupportedNodes && (
                  <Alert
                    type="warning"
                    closable
                    onClose={() => {
                      setShowMoreThanSupportedNodesWarning(false);
                    }}
                    className={styles.moreThanSupportedNodes}
                    description={t('tooManyNodes', { count: MAX_VISUALIZABLE_NODES })}
                  />
                )}
                {show3d ? (
                  <GraphLoader3d
                    legends={legends}
                    nodes={activeNodes}
                    edges={activeEdges}
                    setTooltip={setNodeTooltip}
                    setEdgeTooltip={setEdgeTooltip}
                    ref={ref}
                    showLabels={showLabel}
                    containerDivHeightAndWidth={containerDivHeightAndWidth}
                  />
                ) : (
                  <Graph2DViewer
                    legends={legends}
                    show3d={show3d}
                    selectedGraphRedux={selectedGraphRedux}
                    nodes={displayGraph.nodes}
                    edges={displayGraph.edges}
                    gexfContent={''}
                    showGraphHorizontal={showGraphHorizontal}
                    topologicalSortNodes={topologicalSortNodes}
                    setTooltip={setNodeTooltip}
                    setEdgeTooltip={setEdgeTooltip}
                    nodeTooltip={nodeTooltip}
                    edgeTooltip={edgeTooltip}
                    showLabel={showLabel}
                    groupDragging={groupDragging}
                    onNodeClick={handleDisplayNodeClick}
                    onEdgeClick={handleDisplayEdgeClick}
                    onNodeDoubleClick={isFull ? undefined : handleNodeDoubleClick}
                    preserveView={!isFull}
                    animatePositions={!isFull}
                    fitAfterMove={layoutValue !== 'free'}
                  />
                )}
              </>
            )}
            {nodeTooltip.visible && (
              <NodeToolTip
                tooltip={nodeTooltip}
                setTooltip={setNodeTooltip}
                graphId={selectedGraphRedux}
                data-testid="node-tooltip"
                updateLocalNode={local.updateLocalNode}
                addLocalNode={local.addLocalNode}
                removeLocalNode={local.removeLocalNode}
                updateLocalEdge={local.updateLocalEdge}
                addLocalEdge={local.addLocalEdge}
                removeLocalEdge={local.removeLocalEdge}
                currentNodes={activeNodes}
                currentEdges={activeEdges}
                canvasActions={nodeCanvasActions}
              />
            )}
            {canvasNotice}
            {edgeTooltip.visible && (
              <EdgeToolTip
                tooltip={edgeTooltip}
                setTooltip={setEdgeTooltip}
                graphId={selectedGraphRedux}
                data-testid="edge-tooltip"
                updateLocalEdge={local.updateLocalEdge}
                addLocalEdge={local.addLocalEdge}
                removeLocalEdge={local.removeLocalEdge}
                currentNodes={activeNodes}
                currentEdges={activeEdges}
              />
            )}
          </>
        </div>
      </ErrorBoundary>

      {/* Add Node Modal */}
      {isAddEditNodeVisible && (
        <AddEditNode
          isAddEditNodeVisible={isAddEditNodeVisible}
          setIsAddEditNodeVisible={setIsAddEditNodeVisible}
          node={null}
          selectedGraph={selectedGraphRedux || ''}
          onNodeUpdated={async () => {
            // Refresh the graph data after node creation
            // The GraphViewer will automatically update through its local state
          }}
          updateLocalNode={local.updateLocalNode}
          addLocalNode={local.addLocalNode}
          removeLocalNode={local.removeLocalNode}
          currentNodes={activeNodes}
          currentEdges={activeEdges}
        />
      )}

      {/* Add Edge Modal */}
      {isAddEditEdgeVisible && (
        <AddEditEdge
          isAddEditEdgeVisible={isAddEditEdgeVisible}
          setIsAddEditEdgeVisible={setIsAddEditEdgeVisible}
          edge={null}
          selectedGraph={selectedGraphRedux || ''}
          onEdgeUpdated={async () => {
            // Refresh the graph data after edge creation
            // The GraphViewer will automatically update through its local state
          }}
          updateLocalEdge={local.updateLocalEdge}
          addLocalEdge={local.addLocalEdge}
          removeLocalEdge={local.removeLocalEdge}
          currentNodes={activeNodes}
          currentEdges={activeEdges}
        />
      )}

      {/* Search more: the start panel as a modal, adding seeds without clearing the canvas */}
      {!isFull && selectedGraphRedux && (
        <LitegraphModal
          title={
            mode === 'search'
              ? tExplore('searchMoreSearchTitle')
              : tExplore('searchMoreExploreTitle')
          }
          open={isSearchMoreVisible}
          onCancel={() => setIsSearchMoreVisible(false)}
          footer={null}
          width={600}
          destroyOnClose
        >
          {isSearchMoreVisible ? renderStartPanel(false) : null}
        </LitegraphModal>
      )}

      {/* Export Subgraph Modal: the Explore/Search canvas */}
      {!isFull && selectedGraphRedux && (
        <ExportSubgraphModal
          isVisible={isExportSubgraphModalVisible}
          setIsVisible={setIsExportSubgraphModalVisible}
          graphGuid={selectedGraphRedux}
          canvasNodeGuids={canvas.nodes.map((node) => node.id)}
        />
      )}
    </div>
  );
};

export default GraphViewer;
