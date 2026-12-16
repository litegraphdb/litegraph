import { api } from '../setupTest'; // Adjust paths as needed
import { handlers } from './handlers';
import { getServer } from '../server';
import { mockGraphGuid, mockNodeGuid, fromNodeGuid, toNodeGuid, edgeData, nodeData, routesData, edgeMockApiResponse, nodeMockApiResponse, routesMockApiResponse } from './mockData';
import Edge from '../../src/models/Edge';
import Node from '../../src/models/Node';
import RouteResult from '../../src/models/RouteResult';

const server = getServer(handlers);

beforeAll(() => server.listen());
afterEach(() => server.resetHandlers());
afterAll(() => server.close());

describe('Node Routes and Traversal', () => {

    it('should get edges from a node (success)', async () => {
        const response = await api.getEdgesFromNode(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((edge) => {
            expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
        });
    });

    it('should get edges to a node (success)', async () => {
        const response = await api.getEdgesToNode(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((edge) => {
            expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
        });
    });

    it('should get edges between nodes (success)', async () => {
        const response = await api.getEdgesBetween(mockGraphGuid, fromNodeGuid, toNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((edge) => {
            expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
        });
    });

    it('should read edges among nodes (success)', async () => {
        let sentBody = null;
        server.events.on('request:start', async ({ request }) => {
            if (request.url.endsWith('/edges/among')) sentBody = await request.clone().json();
        });
        const response = await api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid, '02020202-0202-0202-0202-020202020202'], 500);
        server.events.removeAllListeners();
        expect(sentBody).toEqual({ NodeGUIDs: [fromNodeGuid, '02020202-0202-0202-0202-020202020202'], MaxResults: 500 });
        expect(Array.isArray(response)).toBe(true);
        expect(response.length).toBe(edgeMockApiResponse.length);
        response.map((edge) => {
            expect(edge).toBeInstanceOf(Edge);
            expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
        });
    });

    it('should omit MaxResults when reading edges among nodes without it', async () => {
        let sentBody = null;
        server.events.on('request:start', async ({ request }) => {
            if (request.url.endsWith('/edges/among')) sentBody = await request.clone().json();
        });
        const response = await api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid]);
        server.events.removeAllListeners();
        expect(sentBody).toEqual({ NodeGUIDs: [fromNodeGuid] });
        expect(Array.isArray(response)).toBe(true);
    });

    it('should validate arguments when reading edges among nodes', async () => {
        await expect(api.readEdgesAmongNodes(null, [fromNodeGuid])).rejects.toThrow('ArgumentNullException: GraphGuid is null or empty');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, null)).rejects.toThrow('ArgumentNullException: NodeGuids is null or empty');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, [])).rejects.toThrow('ArgumentNullException: NodeGuids is null or empty');
        const tooMany = Array.from({ length: 1001 }, (_, i) => `00000000-0000-0000-0000-${String(i).padStart(12, '0')}`);
        await expect(api.readEdgesAmongNodes(mockGraphGuid, tooMany)).rejects.toThrow('NodeGuids must contain between 1 and 1000 entries.');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid, fromNodeGuid.toUpperCase()])).rejects.toThrow('NodeGuids must not contain duplicates.');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid], 0)).rejects.toThrow('MaxResults must be an integer between 1 and 100000.');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid], 100001)).rejects.toThrow('MaxResults must be an integer between 1 and 100000.');
        await expect(api.readEdgesAmongNodes(mockGraphGuid, [fromNodeGuid], 1.5)).rejects.toThrow('MaxResults must be an integer between 1 and 100000.');
    });

    it('should get all edges for a node (success)', async () => {
        const response = await api.getAllNodeEdges(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((edge) => {
            expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
        });
    });

    it('should get child nodes from a node (success)', async () => {
        const response = await api.getChildrenFromNode(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((node) => {
            expect(JSON.stringify(node)).toBe(JSON.stringify(new Node(nodeData[node.GUID])));
        });

    });

    it('should get parent nodes from a node (success)', async () => {
        const response = await api.getParentsFromNode(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((node) => {
            expect(JSON.stringify(node)).toBe(JSON.stringify(new Node(nodeData[node.GUID])));
        });
    });

    it('should get neighboring nodes (success)', async () => {
        const response = await api.getNodeNeighbors(mockGraphGuid, mockNodeGuid);
        expect(Array.isArray(response.Objects)).toBe(true);
        response.Objects.map((node) => {
            expect(JSON.stringify(node)).toBe(JSON.stringify(new Node(nodeData[node.GUID])));
        });
    });

    it('should get routes between nodes (success)', async () => {
        const response = await api.getRoutes(mockGraphGuid, fromNodeGuid, toNodeGuid);
        expect(JSON.stringify(response)).toEqual(JSON.stringify(new RouteResult(routesData[mockNodeGuid])));
    });
});
