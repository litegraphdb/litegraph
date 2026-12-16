import '@testing-library/jest-dom';
import React from 'react';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import GraphViewer, { CLEAR_CANVAS_CONFIRM_THRESHOLD } from '@/components/base/graph/GraphViewer';
import { GraphEdgeTooltip, GraphNodeTooltip } from '@/components/base/graph/types';
import { GraphViewMode } from '@/hooks/useGraphMode';
import { createMockInitialState } from '../../../store/mockStore';
import { renderWithRedux } from '../../../store/utils';

jest.mock('@react-sigma/core', () => ({
  SigmaContainer: ({ children }: any) => <div data-testid="sigma-container">{children}</div>,
}));

jest.mock('@/components/base/graph/graph-2d/SigmaGraphLoader', () => {
  return function MockGraphLoader(props: any) {
    return (
      <div data-testid="graph-loader" data-nodes={JSON.stringify(props.nodes)}>
        {props.nodes.map((node: any) => (
          <button
            key={node.id}
            data-testid={`dbl-${node.id}`}
            onClick={() => props.onNodeDoubleClick?.(node)}
          >
            {node.label}
          </button>
        ))}
      </div>
    );
  };
});

jest.mock('@/components/base/graph/GraphLoader3d', () => {
  return function MockGraphLoader3d() {
    return <div data-testid="graph-loader-3d" />;
  };
});

jest.mock('@/components/base/graph/NodeToolTip', () => {
  return function MockNodeToolTip(props: any) {
    const actions = props.canvasActions;
    return (
      <div data-testid="node-tooltip">
        {actions && (
          <>
            <button onClick={actions.onExpand}>expand</button>
            <button onClick={actions.onCollapse}>{`collapse ${actions.collapseCount}`}</button>
            <button onClick={actions.onRemove}>remove</button>
          </>
        )}
      </div>
    );
  };
});

jest.mock('@/components/base/graph/EdgeTooltip', () => {
  return function MockEdgeToolTip() {
    return <div data-testid="edge-tooltip" />;
  };
});

jest.mock('@/page/nodes/components/AddEditNode', () => {
  return function MockAddEditNode(props: any) {
    return (
      <button
        data-testid="add-edit-node"
        onClick={() => props.addLocalNode({ id: 'new-node', label: 'New', type: 'default' })}
      />
    );
  };
});

jest.mock('@/page/edges/components/AddEditEdge', () => {
  return function MockAddEditEdge() {
    return <div data-testid="add-edit-edge" />;
  };
});

jest.mock('@/hooks/entityHooks', () => ({
  useLazyLoadEdgesAndNodes: jest.fn(),
  useCurrentTenant: () => ({ GUID: 't1' }),
}));

jest.mock('@/lib/store/hooks', () => ({
  useAppSelector: jest.fn(),
  useAppDispatch: jest.fn(),
}));

jest.mock('@/hooks/useGraphCanvas', () => ({
  useGraphCanvas: jest.fn(),
}));

jest.mock('@/lib/sdk/graphExplorer', () => {
  const actual = jest.requireActual('@/lib/sdk/graphExplorer');
  return { ...actual, readMostConnectedNodes: jest.fn() };
});

const explorer = jest.requireMock('@/lib/sdk/graphExplorer');

const displayNode = (id: string) => ({ id, label: id, type: 'T', x: 0, y: 0, z: 0, vx: 0, vy: 0 });

const makeCanvas = (overrides: Record<string, unknown> = {}) => ({
  nodes: [],
  edges: [],
  nodeCount: 0,
  edgeCount: 0,
  maxNodes: 500,
  notice: null,
  setNotice: jest.fn(),
  busyNodeId: null,
  isLoading: false,
  isExpanded: jest.fn(() => false),
  isSeed: jest.fn(() => false),
  collapseCount: jest.fn(() => 0),
  merge: jest.fn(),
  expand: jest.fn(),
  collapse: jest.fn(),
  toggle: jest.fn(),
  remove: jest.fn(),
  clear: jest.fn(),
  refresh: jest.fn(),
  startFrom: jest.fn(),
  seedFromSearch: jest.fn(async () => ({ added: [], capped: false, failed: false })),
  addLocalNode: jest.fn(),
  updateLocalNode: jest.fn(),
  removeLocalNode: jest.fn(),
  addLocalEdge: jest.fn(),
  updateLocalEdge: jest.fn(),
  removeLocalEdge: jest.fn(),
  arrangement: { layout: 'free', horizontal: false },
  setArrangement: jest.fn(),
  isCyclic: false,
  ...overrides,
});

const hiddenTooltip: GraphNodeTooltip = { visible: false, nodeId: '', x: 0, y: 0 };
const hiddenEdgeTooltip: GraphEdgeTooltip = { visible: false, edgeId: '', x: 0, y: 0 };

const renderViewer = (
  mode: GraphViewMode,
  nodeTooltip: GraphNodeTooltip = hiddenTooltip,
  extra: Partial<React.ComponentProps<typeof GraphViewer>> = {}
) => {
  const setNodeTooltip = jest.fn();
  const onRefetchReady = jest.fn();
  const utils = renderWithRedux(
    <GraphViewer
      mode={mode}
      isAddEditNodeVisible={false}
      setIsAddEditNodeVisible={jest.fn()}
      nodeTooltip={nodeTooltip}
      edgeTooltip={hiddenEdgeTooltip}
      setNodeTooltip={setNodeTooltip}
      setEdgeTooltip={jest.fn()}
      isAddEditEdgeVisible={false}
      setIsAddEditEdgeVisible={jest.fn()}
      onRefetchReady={onRefetchReady}
      {...extra}
    />,
    createMockInitialState()
  );
  return { ...utils, setNodeTooltip, onRefetchReady };
};

describe('GraphViewer in the Explore and Search modes', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    const { useAppSelector, useAppDispatch } = require('@/lib/store/hooks');
    useAppSelector.mockImplementation((selector: (state: unknown) => unknown) =>
      selector({ liteGraph: { selectedGraph: 'g1', tenant: { GUID: 't1' } } })
    );
    useAppDispatch.mockReturnValue(jest.fn());
    const { useLazyLoadEdgesAndNodes } = require('@/hooks/entityHooks');
    useLazyLoadEdgesAndNodes.mockReturnValue({
      nodes: [],
      edges: [],
      rawEdges: [],
      refetch: jest.fn(),
      isError: false,
      isLoading: false,
      isNodesLoading: false,
      isEdgesLoading: false,
    });
    explorer.readMostConnectedNodes.mockResolvedValue([
      { GUID: 'hub', Name: 'Hub', Labels: [], EdgesTotal: 42 },
    ]);
  });

  it('does not load the full graph outside the Full graph mode', () => {
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(makeCanvas());
    renderViewer('explore');
    const { useLazyLoadEdgesAndNodes } = require('@/hooks/entityHooks');
    expect(useLazyLoadEdgesAndNodes.mock.calls[0][0]).toBe('');
  });

  it('shows the explore start state with suggestions and seeds the picked node', async () => {
    const canvas = makeCanvas();
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore');

    expect(screen.getByTestId('explore-start')).toBeInTheDocument();
    fireEvent.click(await screen.findByRole('button', { name: 'Start from Hub' }));
    expect(canvas.startFrom).toHaveBeenCalledWith(expect.objectContaining({ GUID: 'hub' }));
  });

  it('shows the search form in the Search mode', () => {
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(makeCanvas());
    renderViewer('search');
    expect(screen.getByTestId('search-start')).toBeInTheDocument();
  });

  it('draws the canvas with counts, actions, and the notice', () => {
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(
      makeCanvas({
        nodes: [displayNode('a'), displayNode('b')],
        nodeCount: 2,
        edgeCount: 1,
        notice: { text: 'Showing 500 nodes', type: 'warning' },
      })
    );
    renderViewer('explore');

    expect(screen.getByTestId('canvas-status')).toHaveTextContent('2 nodes · 1 edge');
    expect(screen.getByTestId('canvas-search-more')).toBeInTheDocument();
    expect(screen.getByTestId('canvas-clear')).toBeInTheDocument();
    expect(screen.getByTestId('canvas-notice')).toHaveTextContent('Showing 500 nodes');
  });

  it('toggles expansion on double-click', () => {
    const canvas = makeCanvas({ nodes: [displayNode('a')], nodeCount: 1 });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore');

    fireEvent.click(screen.getByTestId('dbl-a'));
    expect(canvas.toggle).toHaveBeenCalledWith('a');
  });

  it('gives the node tooltip expand, collapse, and remove actions', () => {
    const canvas = makeCanvas({
      nodes: [displayNode('a')],
      nodeCount: 1,
      collapseCount: jest.fn(() => 3),
    });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore', { visible: true, nodeId: 'a', x: 0, y: 0 });

    fireEvent.click(screen.getByText('expand'));
    expect(canvas.expand).toHaveBeenCalledWith('a');
    fireEvent.click(screen.getByText('collapse 3'));
    expect(canvas.collapse).toHaveBeenCalledWith('a');
    fireEvent.click(screen.getByText('remove'));
    expect(canvas.remove).toHaveBeenCalledWith(['a']);
  });

  it('clears a small canvas at once and asks first for a large one', async () => {
    const small = makeCanvas({ nodes: [displayNode('a')], nodeCount: 1 });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(small);
    const { unmount } = renderViewer('explore');
    fireEvent.click(screen.getByTestId('canvas-clear'));
    expect(small.clear).toHaveBeenCalled();
    unmount();

    const large = makeCanvas({
      nodes: [displayNode('a')],
      nodeCount: CLEAR_CANVAS_CONFIRM_THRESHOLD + 1,
    });
    useGraphCanvas.mockReturnValue(large);
    renderViewer('explore');
    fireEvent.click(screen.getByTestId('canvas-clear'));
    expect(large.clear).not.toHaveBeenCalled();
    expect(await screen.findByText('Clear the canvas?')).toBeInTheDocument();
  });

  it('offers the canvas layouts (free by default) and the canvas export in the controls', async () => {
    const canvas = makeCanvas({ nodes: [displayNode('a')], nodeCount: 1 });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore');

    fireEvent.click(screen.getByRole('button', { name: /controls/i }));
    await waitFor(() => expect(screen.getByTestId('3d-switch')).toBeInTheDocument());
    expect(screen.getByTestId('layout-switch')).toBeInTheDocument();
    expect(screen.getByTestId('layout-free')).toBeInTheDocument();
    expect(screen.getByTestId('layout-label')).toBeInTheDocument();
    expect(screen.getByTestId('layout-depth')).toBeInTheDocument();
    // Horizontal applies to the structured layouts only; collapse related to by depth only.
    expect(screen.getByTestId('layout-horizontal')).toBeDisabled();
    expect(screen.queryByTestId('layout-collapse-related')).not.toBeInTheDocument();
    expect(screen.getByText('Drag by label')).toBeInTheDocument();
    expect(screen.getByText('Show node name')).toBeInTheDocument();
    expect(screen.getByText('Export subgraph')).toBeInTheDocument();
    // No layout was stored for this graph and mode: the canvas starts free.
    expect(canvas.setArrangement).toHaveBeenLastCalledWith({ layout: 'free', horizontal: false });
  });

  it('applies a chosen layout to the canvas and remembers it per graph and mode', async () => {
    window.sessionStorage.clear();
    const canvas = makeCanvas({ nodes: [displayNode('a')], nodeCount: 1 });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    const { unmount } = renderViewer('explore');

    fireEvent.click(screen.getByRole('button', { name: /controls/i }));
    fireEvent.click(await screen.findByTestId('layout-depth'));
    expect(canvas.setArrangement).toHaveBeenLastCalledWith({ layout: 'depth', horizontal: false });
    expect(
      JSON.parse(window.sessionStorage.getItem('litegraph.canvasLayout.g1.explore') || '{}')
    ).toEqual({
      layout: 'depth',
      horizontal: false,
    });
    expect(window.sessionStorage.getItem('litegraph.canvasLayout.g1.search')).toBeNull();
    unmount();

    // Coming back, the stored layout is applied; under by depth horizontal is on offer and collapse related shows.
    const depth = makeCanvas({
      nodes: [displayNode('a')],
      nodeCount: 1,
      arrangement: { layout: 'depth', horizontal: false },
    });
    useGraphCanvas.mockReturnValue(depth);
    renderViewer('explore');
    expect(depth.setArrangement).toHaveBeenCalledWith({ layout: 'depth', horizontal: false });
    fireEvent.click(screen.getByRole('button', { name: /controls/i }));
    expect(await screen.findByTestId('layout-collapse-related')).toBeInTheDocument();
    const horizontal = screen.getByTestId('layout-horizontal');
    expect(horizontal).not.toBeDisabled();
    fireEvent.click(horizontal);
    expect(depth.setArrangement).toHaveBeenLastCalledWith({ layout: 'depth', horizontal: true });
    window.sessionStorage.clear();
  });

  it('does not expand or collapse the group nodes of collapse related on double-click', () => {
    const canvas = makeCanvas({
      nodes: [
        displayNode('a'),
        { ...displayNode('group:c1'), nodeKind: 'group', groupTargetId: 'c1' },
      ],
      nodeCount: 1,
    });
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore');

    fireEvent.click(screen.getByTestId('dbl-group:c1'));
    expect(canvas.toggle).not.toHaveBeenCalled();
    fireEvent.click(screen.getByTestId('dbl-a'));
    expect(canvas.toggle).toHaveBeenCalledWith('a');
  });

  it('refreshes the canvas from the page Refresh button', () => {
    const canvas = makeCanvas();
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    const { onRefetchReady } = renderViewer('explore');

    const refresh = onRefetchReady.mock.calls[onRefetchReady.mock.calls.length - 1][0];
    refresh();
    expect(canvas.refresh).toHaveBeenCalled();
  });

  it('adds a node created with Add Node to the canvas', () => {
    const canvas = makeCanvas();
    const { useGraphCanvas } = require('@/hooks/useGraphCanvas');
    useGraphCanvas.mockReturnValue(canvas);
    renderViewer('explore', hiddenTooltip, { isAddEditNodeVisible: true });

    fireEvent.click(screen.getByTestId('add-edit-node'));
    expect(canvas.addLocalNode).toHaveBeenCalledWith(expect.objectContaining({ id: 'new-node' }));
  });
});
