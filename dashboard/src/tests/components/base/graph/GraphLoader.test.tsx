import '@testing-library/jest-dom';
import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import GraphLoader from '@/components/base/graph/graph-2d/SigmaGraphLoader';
import { GraphNodeTooltip, GraphEdgeTooltip } from '@/components/base/graph/types';
import { NodeData, EdgeData } from '@/lib/graph/types';
import { createMockInitialState } from '../../../store/mockStore';
import { renderWithRedux } from '../../../store/utils';

// Mock the Sigma hooks
const mockLoadGraph = jest.fn();
const mockRegisterEvents = jest.fn();
const mockAddNode = jest.fn();
const mockAddEdgeWithKey = jest.fn();
const mockSetNodeAttribute = jest.fn();
const mockRemoveNodeAttribute = jest.fn();
const mockUpdateEdgeAttributes = jest.fn();
const mockForEachNode = jest.fn();
const mockForEachEdge = jest.fn();
const mockUpdateNodeAttributes = jest.fn();
const mockClear = jest.fn();
const mockCameraOn = jest.fn();
const mockCameraRemoveListener = jest.fn();
const mockAnimatedReset = jest.fn();
const mockViewportToGraph = jest.fn(() => ({ x: 100, y: 200 }));
const mockRefresh = jest.fn();
const mockRemoveAllListeners = jest.fn();
const mockGetCustomBBox = jest.fn();
const mockSetCustomBBox = jest.fn();
const mockGetBBox = jest.fn();
const mockSetSetting = jest.fn();
const mockResize = jest.fn();
const mockContainer = document.createElement('div');

jest.mock('@react-sigma/core', () => ({
  useLoadGraph: () => mockLoadGraph,
  useRegisterEvents: () => mockRegisterEvents,
  useSigma: () => ({
    getCamera: () => ({
      on: mockCameraOn,
      removeListener: mockCameraRemoveListener,
      animatedReset: mockAnimatedReset,
    }),
    getGraph: () => ({
      addNode: mockAddNode,
      addEdgeWithKey: mockAddEdgeWithKey,
      setNodeAttribute: mockSetNodeAttribute,
      removeNodeAttribute: mockRemoveNodeAttribute,
      updateEdgeAttributes: mockUpdateEdgeAttributes,
      forEachNode: mockForEachNode,
      forEachEdge: mockForEachEdge,
      updateNodeAttributes: mockUpdateNodeAttributes,
      clear: mockClear,
      hasNode: () => true,
      neighbors: () => [],
      source: () => 'node1',
      target: () => 'node2',
    }),
    viewportToGraph: mockViewportToGraph,
    refresh: mockRefresh,
    removeAllListeners: mockRemoveAllListeners,
    getCustomBBox: mockGetCustomBBox,
    setCustomBBox: mockSetCustomBBox,
    getBBox: mockGetBBox,
    setSetting: mockSetSetting,
    resize: mockResize,
    getContainer: () => mockContainer,
    getDimensions: () => ({ width: 0, height: 0 }),
  }),
}));

// Layout transitions: the animation finishes at once.
const mockAnimateNodes = jest.fn(
  (_graph: unknown, _targets: unknown, _options: unknown, done?: () => void) => {
    done?.();
    return () => undefined;
  }
);
jest.mock('sigma/utils', () => ({
  animateNodes: (...args: [unknown, unknown, unknown, (() => void)?]) => mockAnimateNodes(...args),
}));

// Mock the app context
jest.mock('@/hooks/appHooks', () => ({
  useAppContext: () => ({
    theme: 'light',
  }),
}));

// Mock the utility function
jest.mock('@/utils/appUtils', () => ({
  calculateTooltipPosition: jest.fn(() => ({ x: 150, y: 250 })),
}));

describe('GraphLoader Component', () => {
  const mockSetTooltip = jest.fn();
  const mockSetEdgeTooltip = jest.fn();
  const mockNodeTooltip: GraphNodeTooltip = {
    visible: false,
    nodeId: '',
    x: 0,
    y: 0,
  };
  const mockEdgeTooltip: GraphEdgeTooltip = {
    visible: false,
    edgeId: '',
    x: 0,
    y: 0,
  };

  const mockNodes: NodeData[] = [
    {
      id: 'node1',
      label: 'Node 1',
      x: 100,
      y: 100,
      type: 'circle',
      vx: 0,
      vy: 0,
      z: 0,
    },
    {
      id: 'node2',
      label: 'Node 2',
      x: 200,
      y: 200,
      type: 'circle',
      vx: 0,
      vy: 0,
      z: 0,
    },
  ];

  const mockEdges: EdgeData[] = [
    {
      id: 'edge1',
      source: 'node1',
      target: 'node2',
      label: 'Edge 1',
      cost: 5,
      data: 'test-data',
      sourceX: 100,
      sourceY: 100,
      targetX: 200,
      targetY: 200,
    },
  ];

  beforeEach(() => {
    jest.clearAllMocks();
    // Reset all mock functions
    mockLoadGraph.mockClear();
    mockRegisterEvents.mockClear();
    mockAddNode.mockClear();
    mockAddEdgeWithKey.mockClear();
    mockSetNodeAttribute.mockClear();
    mockRemoveNodeAttribute.mockClear();
    mockUpdateEdgeAttributes.mockClear();
    mockForEachNode.mockClear();
    mockForEachEdge.mockClear();
    mockUpdateNodeAttributes.mockClear();
    mockClear.mockClear();
    mockCameraOn.mockClear();
    mockCameraRemoveListener.mockClear();
    mockViewportToGraph.mockClear();
    mockRefresh.mockClear();
    mockRemoveAllListeners.mockClear();
    mockGetCustomBBox.mockClear();
    mockSetCustomBBox.mockClear();
    mockGetBBox.mockClear();
  });

  it('renders without crashing', () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    // Component renders null, so we just check it doesn't throw
    expect(true).toBe(true);
  });

  it('initializes graph with nodes and edges', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    // Wait for useEffect to run and check that graph operations are called
    await waitFor(() => {
      expect(mockLoadGraph).toHaveBeenCalled();
    });

    // The component creates a new Graph instance and calls loadGraph with it
    expect(mockLoadGraph).toHaveBeenCalledWith(expect.any(Object));
  });

  it('registers camera update event listener', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockCameraOn).toHaveBeenCalledWith('updated', expect.any(Function));
    });
  });

  it('registers graph events', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalledWith(
        expect.objectContaining({
          downNode: expect.any(Function),
          mousemovebody: expect.any(Function),
          mouseup: expect.any(Function),
          mousedown: expect.any(Function),
          clickNode: expect.any(Function),
          enterEdge: expect.any(Function),
          clickEdge: expect.any(Function),
          leaveEdge: expect.any(Function),
        })
      );
    });
  });

  it('handles node click event', async () => {
    const { calculateTooltipPosition } = require('@/utils/appUtils');

    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const clickNodeEvent = {
      node: 'node1',
      event: { original: { clientX: 100, clientY: 200 } },
    };

    registeredEvents.clickNode(clickNodeEvent);

    expect(calculateTooltipPosition).toHaveBeenCalledWith(100, 200);
    expect(mockSetTooltip).toHaveBeenCalledWith({
      visible: true,
      nodeId: 'node1',
      x: 150,
      y: 250,
    });
    expect(mockSetEdgeTooltip).toHaveBeenCalledWith({
      visible: false,
      edgeId: '',
      x: 0,
      y: 0,
    });
  });

  it('handles edge click event', async () => {
    const { calculateTooltipPosition } = require('@/utils/appUtils');

    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const clickEdgeEvent = {
      edge: 'edge1',
      event: { original: { clientX: 150, clientY: 250 } },
    };

    registeredEvents.clickEdge(clickEdgeEvent);

    expect(calculateTooltipPosition).toHaveBeenCalledWith(150, 250);
    expect(mockSetEdgeTooltip).toHaveBeenCalledWith({
      visible: true,
      edgeId: 'edge1',
      x: 150,
      y: 250,
    });
    expect(mockSetTooltip).toHaveBeenCalledWith({
      visible: false,
      nodeId: '',
      x: 0,
      y: 0,
    });
  });

  it('handles edge hover events', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const enterEdgeEvent = { edge: 'edge1' };
    const leaveEdgeEvent = { edge: 'edge1' };

    // Hovering an edge highlights it through the edge reducer, then redraws.
    registeredEvents.enterEdge(enterEdgeEvent);
    expect(mockRefresh).toHaveBeenCalled();
    const edgeReducer = mockSetSetting.mock.calls
      .filter(([name]: [string]) => name === 'edgeReducer')
      .pop()[1];
    expect(edgeReducer('edge1', { size: 1, color: '#000' }).size).toBeGreaterThan(1);

    mockRefresh.mockClear();
    registeredEvents.leaveEdge(leaveEdgeEvent);
    expect(mockRefresh).toHaveBeenCalled();
    expect(edgeReducer('edge1', { size: 1, color: '#000' }).size).toBe(1);
  });

  it('handles node dragging', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={{ ...mockNodeTooltip, visible: true }}
        edgeTooltip={{ ...mockEdgeTooltip, visible: true }}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    mockViewportToGraph.mockReturnValueOnce({ x: 0, y: 0 }).mockReturnValueOnce({ x: 100, y: 200 });
    const downNodeEvent = { node: 'node1', event: { x: 0, y: 0 } };
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };
    const mouseupEvent = {};

    // Start dragging
    registeredEvents.downNode(downNodeEvent);
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'highlighted', true);

    // Clear previous calls
    mockSetTooltip.mockClear();
    mockSetEdgeTooltip.mockClear();

    // Move while dragging - this will clear visible tooltips
    registeredEvents.mousemovebody(mousemoveEvent);

    // The mousemove should clear tooltips when they are visible
    expect(mockSetTooltip).toHaveBeenCalledWith({
      visible: false,
      nodeId: '',
      x: 0,
      y: 0,
    });
    expect(mockSetEdgeTooltip).toHaveBeenCalledWith({
      visible: false,
      edgeId: '',
      x: 0,
      y: 0,
    });

    // Wait for state update and get the updated event handlers
    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalledTimes(2);
    });

    // Get the updated event handlers after draggedNode state change
    const updatedRegisteredEvents = mockRegisterEvents.mock.calls[1][0];

    // Stop dragging
    updatedRegisteredEvents.mouseup(mouseupEvent);
    expect(mockRemoveNodeAttribute).toHaveBeenCalledWith('node1', 'highlighted');
  });

  it('handles node dragging with viewport conversion', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    mockViewportToGraph.mockReturnValueOnce({ x: 0, y: 0 }).mockReturnValueOnce({ x: 100, y: 200 });
    const downNodeEvent = { node: 'node1', event: { x: 0, y: 0 } };
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };

    // Start dragging - this sets draggedNode state
    registeredEvents.downNode(downNodeEvent);

    // Wait for state update and get the updated event handlers
    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalledTimes(2);
    });

    // Get the updated event handlers after draggedNode state change
    const updatedRegisteredEvents = mockRegisterEvents.mock.calls[1][0];

    // Move while dragging - this should trigger viewport conversion and event prevention
    // because draggedNode is now set
    updatedRegisteredEvents.mousemovebody(mousemoveEvent);

    // Verify viewport conversion and event prevention
    expect(mockViewportToGraph).toHaveBeenCalledWith({ x: 30, y: 40 });
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'x', 200);
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'y', 300);
    expect(mousemoveEvent.preventSigmaDefault).toHaveBeenCalled();
    expect(mousemoveEvent.original.preventDefault).toHaveBeenCalled();
    expect(mousemoveEvent.original.stopPropagation).toHaveBeenCalled();
  });

  it('keeps clicked tooltips visible on passive mouse move', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={{ ...mockNodeTooltip, visible: true }}
        edgeTooltip={{ ...mockEdgeTooltip, visible: true }}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };

    mockSetTooltip.mockClear();
    mockSetEdgeTooltip.mockClear();

    registeredEvents.mousemovebody(mousemoveEvent);

    expect(mockSetTooltip).not.toHaveBeenCalled();
    expect(mockSetEdgeTooltip).not.toHaveBeenCalled();
  });

  it('does not clear tooltips when they are not visible', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={{ ...mockNodeTooltip, visible: false }}
        edgeTooltip={{ ...mockEdgeTooltip, visible: false }}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };

    // Clear previous calls
    mockSetTooltip.mockClear();
    mockSetEdgeTooltip.mockClear();

    registeredEvents.mousemovebody(mousemoveEvent);

    // Should not call setTooltip or setEdgeTooltip when tooltips are not visible
    expect(mockSetTooltip).not.toHaveBeenCalled();
    expect(mockSetEdgeTooltip).not.toHaveBeenCalled();
  });

  it('handles camera update to clear tooltips', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockCameraOn).toHaveBeenCalled();
    });

    const cameraUpdateHandler = mockCameraOn.mock.calls[0][1];
    cameraUpdateHandler();

    expect(mockSetTooltip).toHaveBeenCalledWith({
      visible: false,
      nodeId: '',
      x: 0,
      y: 0,
    });
    expect(mockSetEdgeTooltip).toHaveBeenCalledWith({
      visible: false,
      edgeId: '',
      x: 0,
      y: 0,
    });
  });

  it('prevents dragging when tooltip is visible', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={{ ...mockNodeTooltip, visible: true }}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    const clickNodeEvent = {
      node: 'node1',
      event: { original: { clientX: 100, clientY: 200 } },
    };

    // Clear previous calls
    mockSetTooltip.mockClear();

    // Simulate clicking node
    registeredEvents.clickNode(clickNodeEvent);

    // The tooltip should be set since isDraggingRef.current is false by default
    expect(mockSetTooltip).toHaveBeenCalledWith(
      expect.objectContaining({
        visible: true,
        nodeId: 'node1',
      })
    );
  });

  it('prevents tooltip when dragging is in progress', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    mockViewportToGraph.mockReturnValueOnce({ x: 0, y: 0 }).mockReturnValueOnce({ x: 100, y: 200 });
    const downNodeEvent = { node: 'node1', event: { x: 0, y: 0 } };
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };
    const clickNodeEvent = {
      node: 'node1',
      event: { original: { clientX: 100, clientY: 200 } },
    };

    // Start dragging
    registeredEvents.downNode(downNodeEvent);

    // Move to set isDraggingRef.current = true
    registeredEvents.mousemovebody(mousemoveEvent);

    // Clear previous calls
    mockSetTooltip.mockClear();

    // Now click - should not set tooltip because isDraggingRef.current is true
    registeredEvents.clickNode(clickNodeEvent);

    expect(mockSetTooltip).not.toHaveBeenCalled();
  });

  it('properly manages dragging state', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalled();
    });

    const registeredEvents = mockRegisterEvents.mock.calls[0][0];
    mockViewportToGraph.mockReturnValueOnce({ x: 0, y: 0 }).mockReturnValueOnce({ x: 100, y: 200 });
    const downNodeEvent = { node: 'node1', event: { x: 0, y: 0 } };
    const mousemoveEvent = {
      x: 30,
      y: 40,
      preventSigmaDefault: jest.fn(),
      original: {
        preventDefault: jest.fn(),
        stopPropagation: jest.fn(),
      },
    };

    // Start dragging - this sets draggedNode state
    registeredEvents.downNode(downNodeEvent);
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'highlighted', true);

    // Wait for state update and get the updated event handlers
    await waitFor(() => {
      expect(mockRegisterEvents).toHaveBeenCalledTimes(2);
    });

    // Get the updated event handlers after draggedNode state change
    const updatedRegisteredEvents = mockRegisterEvents.mock.calls[1][0];

    // Move while dragging - this sets isDraggingRef.current = true and performs dragging operations
    updatedRegisteredEvents.mousemovebody(mousemoveEvent);

    // Verify that dragging operations are performed
    expect(mockViewportToGraph).toHaveBeenCalledWith({ x: 30, y: 40 });
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'x', 200);
    expect(mockSetNodeAttribute).toHaveBeenCalledWith('node1', 'y', 300);

    // Stop dragging
    updatedRegisteredEvents.mouseup({});
    expect(mockRemoveNodeAttribute).toHaveBeenCalledWith('node1', 'highlighted');
  });

  it('handles empty nodes and edges arrays', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={[]}
        edges={[]}
      />,
      createMockInitialState()
    );

    // Should still call loadGraph even with empty arrays
    await waitFor(() => {
      expect(mockLoadGraph).toHaveBeenCalled();
    });

    // The component creates a new Graph instance regardless of empty arrays
    expect(mockLoadGraph).toHaveBeenCalledWith(expect.any(Object));
  });

  it('moves nodes from their previous positions when given a layout transition', async () => {
    const transition = {
      from: new Map([
        ['node1', { x: 0, y: 0 }],
        ['node2', { x: 200, y: 200 }],
      ]),
      fit: true,
      done: false,
    };
    renderWithRedux(
      <GraphLoader
        gexfContent=""
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
        transition={transition}
      />,
      createMockInitialState()
    );

    await waitFor(() => expect(mockAnimateNodes).toHaveBeenCalledTimes(1));
    // Only node1 moved: it starts where it was and is animated to its new place over 300 ms.
    const loaded = mockLoadGraph.mock.calls[0][0];
    expect(loaded.getNodeAttribute('node1', 'x')).toBe(0);
    expect(loaded.getNodeAttribute('node2', 'x')).toBe(200);
    expect(mockAnimateNodes.mock.calls[0][1]).toEqual({ node1: { x: 100, y: 100 } });
    expect(mockAnimateNodes.mock.calls[0][2]).toEqual(expect.objectContaining({ duration: 300 }));
    expect(transition.done).toBe(true);
    // The camera frames the new layout: sigma normalizes against the graph again and the camera is reset.
    expect(mockSetCustomBBox).toHaveBeenCalledWith(null);
    expect(mockAnimatedReset).toHaveBeenCalledWith({ duration: 300 });
  });

  it('draws nodes in place when the transition was already played', async () => {
    renderWithRedux(
      <GraphLoader
        gexfContent=""
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
        transition={{ from: new Map([['node1', { x: 0, y: 0 }]]), fit: true, done: true }}
      />,
      createMockInitialState()
    );

    await waitFor(() => expect(mockLoadGraph).toHaveBeenCalled());
    expect(mockLoadGraph.mock.calls[0][0].getNodeAttribute('node1', 'x')).toBe(100);
    expect(mockAnimateNodes).not.toHaveBeenCalled();
    expect(mockAnimatedReset).not.toHaveBeenCalled();
  });

  it('cleans up event listeners on unmount', async () => {
    const { unmount } = renderWithRedux(
      <GraphLoader
        gexfContent="test-content"
        setTooltip={mockSetTooltip}
        setEdgeTooltip={mockSetEdgeTooltip}
        nodeTooltip={mockNodeTooltip}
        edgeTooltip={mockEdgeTooltip}
        nodes={mockNodes}
        edges={mockEdges}
      />,
      createMockInitialState()
    );

    // Wait for component to mount and set up listeners
    await waitFor(() => {
      expect(mockCameraOn).toHaveBeenCalled();
    });

    unmount();

    expect(mockCameraRemoveListener).toHaveBeenCalled();
    expect(mockRemoveAllListeners).toHaveBeenCalled();
  });
});
