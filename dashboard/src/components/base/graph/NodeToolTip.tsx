'use client';
import LiteGraphCard from '@/components/base/card/Card';
import LiteGraphSpace from '@/components/base/space/Space';
import { useTranslations } from 'next-intl';
import React, { Dispatch, SetStateAction, useEffect, useState } from 'react';
import { GraphNodeTooltip } from './types';
import {
  CloseCircleFilled,
  EyeInvisibleOutlined,
  ExpandOutlined,
  MinusCircleOutlined,
  PlusCircleOutlined,
} from '@ant-design/icons';
import { defaultNodeTooltip } from './constant';
import LitegraphText from '@/components/base/typograpghy/Text';
import LitegraphFlex from '@/components/base/flex/Flex';
import JsonEditorWithAce from '@/components/inputs/json-editor/JsonEditorWithAce';
import FallBack from '@/components/base/fallback/FallBack';
import PageLoading from '@/components/base/loading/PageLoading';
import LitegraphButton from '@/components/base/button/Button';
import AddEditNode from '@/page/nodes/components/AddEditNode';
import { NodeType } from '@/types/types';
import DeleteNode from '@/page/nodes/components/DeleteNode';
import LitegraphTooltip from '@/components/base/tooltip/Tooltip';
import AddEditEdge from '@/page/edges/components/AddEditEdge';
import classNames from 'classnames';
import styles from './tooltip.module.scss';
import { useGetNodeByIdQuery } from '@/lib/store/slice/slice';
import { useEnumerateAndSearchTagQuery } from '@/lib/store/slice/slice';
import CopyButton from '@/components/base/copy-button/CopyButton';

type NodeTooltipProps = {
  tooltip: GraphNodeTooltip;
  setTooltip: Dispatch<SetStateAction<GraphNodeTooltip>>;
  graphId: string;
  // Local state update functions for graph viewer
  updateLocalNode?: (node: any) => void;
  addLocalNode?: (node: any) => void;
  removeLocalNode?: (nodeId: string) => void;
  updateLocalEdge?: (edge: any) => void;
  addLocalEdge?: (edge: any) => void;
  removeLocalEdge?: (edgeId: string) => void;
  // Current graph data for immediate updates
  currentNodes?: any[];
  currentEdges?: any[];
  // Explore/Search canvas actions for this node; omitted in the Full graph mode.
  canvasActions?: NodeCanvasActions;
};

export type NodeCanvasActions = {
  expanded: boolean;
  // How many nodes collapsing this node takes off the canvas.
  collapseCount: number;
  busy?: boolean;
  onExpand: () => void;
  onCollapse: () => void;
  onRemove: () => void;
};

const NodeToolTip = ({
  tooltip,
  setTooltip,
  graphId,
  updateLocalNode,
  addLocalNode,
  removeLocalNode,
  updateLocalEdge,
  addLocalEdge,
  removeLocalEdge,
  currentNodes,
  currentEdges,
  canvasActions,
}: NodeTooltipProps) => {
  const t = useTranslations('graphViewer');
  const tCommon = useTranslations('common');
  const [isExpanded, setIsExpanded] = useState<boolean>(false);

  // Find the current node data from local state first, fallback to API if not found
  const localNodeData = currentNodes?.find((node: any) => node.id === tooltip.nodeId);

  // Check if this is for adding a new node
  const isAddingNewNode = tooltip.nodeId === 'new';

  const {
    data: node,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetNodeByIdQuery(
    {
      graphId,
      nodeId: tooltip.nodeId,
      request: { includeSubordinates: true },
    },
    {
      // Fetch details for existing nodes; skip only when adding new or missing ids
      skip: !graphId || !tooltip.nodeId || isAddingNewNode,
    }
  );

  // Display API node (shows loader until it arrives)
  const displayNode = node;

  // Fetch tags separately since they are not included in the node response
  const {
    data: tagsData,
    isLoading: isTagsLoading,
    refetch: refetchTags,
  } = useEnumerateAndSearchTagQuery(
    {
      MaxResults: 1000, // Fetch more tags to ensure we get all relevant ones
      GraphGUID: graphId,
    },
    {
      skip: !graphId || tooltip.nodeId === 'new',
    }
  );

  // Filter tags by NodeGUID
  const nodeTags = tagsData?.Objects?.filter((tag) => tag.NodeGUID === tooltip.nodeId) || [];

  // Merge tags data with displayNode
  const nodeWithTags = displayNode
    ? {
        ...displayNode,
        Tags: nodeTags.reduce(
          (acc, tag) => {
            acc[tag.Key] = tag.Value;
            return acc;
          },
          {} as Record<string, string>
        ),
      }
    : displayNode;

  // const { refetch: fetchGexfByGraphId } = useGetGraphGexfContentQuery(graphId);

  // State for AddEditDeleteNode visibility and selected node
  const [isAddEditNodeVisible, setIsAddEditNodeVisible] = useState<boolean>(false);
  const [isDeleteModelVisible, setIsDeleteModelVisible] = useState<boolean>(false);
  const [isAddEditEdgeVisible, setIsAddEditEdgeVisible] = useState<boolean>(false);
  const [selectedNode, setSelectedNode] = useState<NodeType | null | undefined>(undefined);

  // Callback for handling node update
  const handleNodeUpdate = async () => {
    if (graphId && tooltip.nodeId) {
      try {
        const refetchPromises = [];

        // Only refetch node if the query is not skipped
        if (!isAddingNewNode) {
          refetchPromises.push(refetch());
        }

        // Only refetch tags if the query is not skipped
        if (!isAddingNewNode) {
          refetchPromises.push(refetchTags());
        }

        if (refetchPromises.length > 0) {
          await Promise.all(refetchPromises);
        }

        // Don't clear the tooltip immediately - let the user see the updated information
        // The tooltip will be updated with new data from the refetch
      } catch (error) {
        console.warn('Some queries could not be refetched:', error);
        // Continue with the update process even if refetch fails
      }
    }
  };

  // Callback for handling node deletion
  const handleNodeDelete = async () => {
    // await fetchGexfByGraphId();

    // Clear the tooltip after deletion
    setTooltip(defaultNodeTooltip);
  };

  // Callback for handling edge update
  const handleEdgeUpdate = async () => {
    // await fetchGexfByGraphId();

    // Clear node tooltip
    setTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
  };

  // Refresh tags when tooltip becomes visible for an existing node
  useEffect(() => {
    if (tooltip.visible && tooltip.nodeId && tooltip.nodeId !== 'new' && graphId) {
      // Only refetch if the query is not skipped
      if (!isAddingNewNode) {
        refetchTags();
      }
    }
  }, [tooltip.visible, tooltip.nodeId, graphId, refetchTags, isAddingNewNode]);

  useEffect(() => {
    if (!tooltip.visible) {
      return;
    }

    const handleOutsideClick = (event: MouseEvent | TouchEvent) => {
      const target = event.target;
      if (!(target instanceof globalThis.Element)) {
        return;
      }

      if (target.closest('[data-tooltip-boundary="node-information"]')) {
        return;
      }

      setTooltip(defaultNodeTooltip);
    };

    document.addEventListener('mousedown', handleOutsideClick);
    document.addEventListener('touchstart', handleOutsideClick);

    return () => {
      document.removeEventListener('mousedown', handleOutsideClick);
      document.removeEventListener('touchstart', handleOutsideClick);
    };
  }, [setTooltip, tooltip.visible]);

  return (
    <>
      <LiteGraphSpace
        key={`node-tooltip-${tooltip.nodeId}-${nodeWithTags?.LastUpdateUtc || 'new'}`}
        direction="vertical"
        size={16}
        className={classNames(styles.tooltipContainer)}
        data-tooltip-boundary="node-information"
        style={{
          top: tooltip.y,
          left: tooltip.x,
        }}
      >
        <LiteGraphCard
          title={
            <LitegraphText weight={600} fontSize={18}>
              {t('node.title')}
            </LitegraphText>
          }
          extra={
            <LitegraphFlex gap={10}>
              <LitegraphTooltip title={t('node.expand')} placement="bottom">
                <ExpandOutlined
                  className="cursor-pointer"
                  onClick={() => {
                    setSelectedNode(nodeWithTags as any);
                    setIsExpanded(true);
                    setIsAddEditNodeVisible(true);
                  }}
                />
              </LitegraphTooltip>
              <CloseCircleFilled
                className="cursor-pointer"
                onClick={() => setTooltip(defaultNodeTooltip)}
              />
            </LitegraphFlex>
          }
          style={{ width: 300 }}
        >
          {canvasActions && !isAddingNewNode && (
            <LitegraphFlex gap={4} wrap="wrap" className="mb-sm" data-testid="node-canvas-actions">
              {canvasActions.expanded ? (
                <LitegraphButton
                  size="small"
                  icon={<MinusCircleOutlined />}
                  onClick={canvasActions.onCollapse}
                  data-testid="node-canvas-collapse"
                >
                  {t('node.collapse', { count: canvasActions.collapseCount })}
                </LitegraphButton>
              ) : (
                <LitegraphButton
                  size="small"
                  type="primary"
                  icon={<PlusCircleOutlined />}
                  loading={canvasActions.busy}
                  onClick={canvasActions.onExpand}
                  data-testid="node-canvas-expand"
                >
                  {t('node.expandNeighbors')}
                </LitegraphButton>
              )}
              <LitegraphButton
                size="small"
                icon={<EyeInvisibleOutlined />}
                onClick={canvasActions.onRemove}
                data-testid="node-canvas-remove"
              >
                {t('node.removeFromView')}
              </LitegraphButton>
            </LitegraphFlex>
          )}
          {/* If error then fallback displays */}
          {isLoading || isFetching ? (
            // If not error but API is in loading state then dispalys loader
            <PageLoading withoutWhiteBG />
          ) : error ? (
            <FallBack retry={refetch}>
              {error ? tCommon('states.somethingWentWrong') : tCommon('states.cantViewDetails')}
            </FallBack>
          ) : isAddingNewNode ? (
            // Show Add Node form
            <LitegraphFlex vertical>
              <LitegraphText>
                <strong>{t('node.addNew')}</strong>
              </LitegraphText>
              <LitegraphButton
                type="primary"
                onClick={() => {
                  setSelectedNode(null); // null means new node
                  setIsAddEditNodeVisible(true);
                }}
                className="mt-2"
              >
                {t('node.openAddForm')}
              </LitegraphButton>
            </LitegraphFlex>
          ) : (
            // Ready to show data after API is ready
            <LitegraphFlex vertical>
              <LitegraphFlex vertical className="card-details">
                <LitegraphText data-testid="node-guid">
                  <strong>{t('node.guid')}: </strong>
                  <span data-testid="node-guid-value" style={{ fontFamily: 'monospace' }}>
                    {nodeWithTags?.GUID}
                  </span>{' '}
                  <CopyButton
                    text={nodeWithTags?.GUID || ''}
                    tooltipTitle={tCommon('copy.copyGuid')}
                  />
                </LitegraphText>
                <LitegraphText>
                  <strong>{t('node.name')}: </strong>
                  {nodeWithTags?.Name}
                </LitegraphText>

                <LitegraphText>
                  <strong>{t('node.labels')}: </strong>
                  {`${nodeWithTags?.Labels?.length ? nodeWithTags?.Labels?.join(', ') : tCommon('states.none')}`}
                </LitegraphText>

                {/* <LitegraphText>
                  <strong>Vectors: </strong>
                  {pluralize(node?.Vectors?.length || 0, 'vector')}
                </LitegraphText> */}

                <LitegraphText>
                  <strong>{t('node.tags')}: </strong>
                  {(() => {
                    const tags = nodeWithTags?.Tags || {};
                    const tagKeys = Object.keys(tags);

                    return tagKeys.length > 0 ? (
                      <JsonEditorWithAce
                        key={JSON.stringify(tags)}
                        value={tags}
                        mode="view" // Use 'view' mode to make it read-only
                        mainMenuBar={false} // Hide the menu bar
                        statusBar={false} // Hide the status bar
                        navigationBar={false} // Hide the navigation bar
                        enableSort={false}
                        enableTransform={false}
                      />
                    ) : (
                      <LitegraphText>{tCommon('states.none')}</LitegraphText>
                    );
                  })()}
                </LitegraphText>
              </LitegraphFlex>
              {/* Buttons */}
              <LitegraphFlex className="pt-3" gap={10} justify="space-between">
                <LitegraphTooltip title={t('node.updateTooltip')} placement="bottom">
                  <LitegraphButton
                    type="link"
                    onClick={() => {
                      setSelectedNode(nodeWithTags);
                      setIsAddEditNodeVisible(true);
                    }}
                  >
                    {tCommon('actions.update')}
                  </LitegraphButton>
                </LitegraphTooltip>

                <LitegraphTooltip title={t('node.deleteTooltip')} placement="bottom">
                  <LitegraphButton
                    type="link"
                    onClick={() => {
                      setSelectedNode(nodeWithTags);
                      setIsDeleteModelVisible(true);
                    }}
                  >
                    {tCommon('actions.delete')}
                  </LitegraphButton>
                </LitegraphTooltip>

                <LitegraphTooltip title={t('node.addEdgeTooltip')} placement="bottom">
                  <LitegraphButton
                    type="link"
                    onClick={() => {
                      setIsAddEditEdgeVisible(true);
                    }}
                  >
                    {t('node.addEdge')}
                  </LitegraphButton>
                </LitegraphTooltip>
              </LitegraphFlex>
            </LitegraphFlex>
          )}
        </LiteGraphCard>
      </LiteGraphSpace>

      {/* AddEditNode Component On Update*/}
      {selectedNode !== undefined && (
        <AddEditNode
          isAddEditNodeVisible={isAddEditNodeVisible}
          setIsAddEditNodeVisible={setIsAddEditNodeVisible}
          node={selectedNode as any}
          selectedGraph={graphId}
          readonly={isExpanded}
          onNodeUpdated={handleNodeUpdate} // Pass callback to handle updates
          onClose={() => {
            setIsExpanded(false);
            setSelectedNode(undefined);
            // Close the tooltip if it was for adding a new node
            if (tooltip.nodeId === 'new') {
              setTooltip({ visible: false, nodeId: '', x: 0, y: 0 });
            }
          }}
          updateLocalNode={updateLocalNode}
          addLocalNode={addLocalNode}
          removeLocalNode={removeLocalNode}
          currentNodes={currentNodes}
          currentEdges={currentEdges}
        />
      )}

      {/* DeleteNode Component On Delete*/}
      <DeleteNode
        title={t('node.deleteConfirmTitle', { name: selectedNode?.Name || '' })}
        paragraphText={t('node.deleteConfirmText')}
        isDeleteModelVisible={isDeleteModelVisible}
        setIsDeleteModelVisible={setIsDeleteModelVisible}
        selectedNode={selectedNode}
        setSelectedNode={setSelectedNode}
        onNodeDeleted={handleNodeDelete}
        removeLocalNode={removeLocalNode}
      />

      {/* AddEditEdge Component On Add*/}
      <AddEditEdge
        isAddEditEdgeVisible={isAddEditEdgeVisible}
        setIsAddEditEdgeVisible={setIsAddEditEdgeVisible}
        edge={null}
        selectedGraph={graphId}
        onEdgeUpdated={handleEdgeUpdate} // Pass callback to handle updates
        fromNodeGUID={tooltip?.nodeId}
        updateLocalEdge={updateLocalEdge}
        addLocalEdge={addLocalEdge}
        removeLocalEdge={removeLocalEdge}
        currentNodes={currentNodes}
        currentEdges={currentEdges}
      />
    </>
  );
};

export default NodeToolTip;
