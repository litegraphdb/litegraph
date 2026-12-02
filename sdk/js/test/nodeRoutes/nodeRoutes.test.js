import {
  mockNodeGuid,
  mockGraphGuid,
  nodeData,
  searchNodeData,
  mockNodeGuids,
  mockEmptyNodeGuids,
  nodeMockApiResponse,
  nodeMockSearchApiResponse,
} from './mockData';
import { http, HttpResponse } from 'msw';
import { api, mockEndpoint, mockTenantId } from '../setupTest'; // Adjust paths as needed
import { handlers } from './handlers';
import { getServer } from '../server';
import Node from '../../src/models/Node';
import { EnumerationOrderEnum } from '../../src/enums/EnumerationOrderEnum';
import SearchResult from '../../src/models/SearchResult';
import SearchRequest from '../../src/models/SearchRequest';
import EnumerationResult from '../../src/models/EnumerationResult';
import ApiErrorResponse from '../../src/models/ApiErrorResponse';
import { toEnumerationEnvelope } from '../enumerationEnvelope';

const server = getServer(handlers);

describe('NodeRoute Tests', () => {
  beforeAll(() => {
    server.listen();
  });

  afterEach(() => {
    server.resetHandlers();
  });

  afterAll(() => {
    server.close();
  });

  describe('NodeRoute', () => {
    test('should check if node exists by GUID', async () => {
      const response = await api.nodeExists(mockGraphGuid, mockNodeGuid);
      expect(response).toBe(true); // Assuming the mock returns true
    });
    test('should check if node exists by GUID with abort', async () => {
      const cancellationToken = {};
      await api.nodeExists(mockGraphGuid, mockNodeGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should create a node', async () => {
      const newNode = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Sample Node',
        Data: {
          key1: 'value1',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      };
      const response = await api.createNode(newNode);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Node(nodeData[mockNodeGuid])));
    });
    test('should create a node with abort', async () => {
      const newNode = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Sample Node',
        Data: {
          key1: 'value1',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      };
      const cancellationToken = {};
      await api.createNode(newNode, cancellationToken);
      cancellationToken.abort();
    });

    it('throws error when creating a Node', async () => {
      try {
        await api.createNode();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Node is null or empty');
      }
    });

    test('should read all nodes of a graph', async () => {
      const response = await api.readNodes(mockGraphGuid);
      expect(Array.isArray(response.Objects)).toBe(true);
      expect(response.TotalRecords).toBe(response.Objects.length);
      response.Objects.map((node) => {
        expect(JSON.stringify(node)).toBe(JSON.stringify(new Node(nodeData[node.GUID])));
      });
    });
    test('should read all nodes of a graph with abort', async () => {
      const cancellationToken = {};
      await api.readNodes(mockGraphGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should search nodes', async () => {
      const searchRequest = {
        GraphGUID: mockNodeGuid,
        Ordering: 'CreatedDescending',
        Expr: {
          Left: 'Hello',
          Operator: 'Equals',
          Right: 'World',
        },
      };
      const response = await api.searchNodes(mockGraphGuid, searchRequest);
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchNodeData[mockNodeGuid])));
    });

    test('should send DataQuery in the node search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchNodeData[mockNodeGuid]);
        })
      );
      const searchRequest = new SearchRequest({
        Ordering: 'CreatedDescending',
        DataQuery: '"new york" eng* alpha OR beta',
      });
      const response = await api.searchNodes(mockGraphGuid, searchRequest);
      expect(capturedBody.DataQuery).toBe('"new york" eng* alpha OR beta');
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchNodeData[mockNodeGuid])));
    });

    test('should send a null DataQuery by default in the node search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchNodeData[mockNodeGuid]);
        })
      );
      await api.searchNodes(mockGraphGuid, new SearchRequest({ Ordering: 'CreatedDescending' }));
      expect(capturedBody).toHaveProperty('DataQuery', null);
    });

    test('should send Relevance ordering with DataQuery and parse TextScore for node search', async () => {
      let capturedBody = null;
      const scored = {
        ...searchNodeData[mockNodeGuid],
        Nodes: searchNodeData[mockNodeGuid].Nodes.map((obj, i) => ({ ...obj, TextScore: 1.5 - i * 0.25 })),
      };
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(scored);
        })
      );
      const response = await api.searchNodes(mockGraphGuid, {
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: 'alpha beta',
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('alpha beta');
      const first = new Node(response.nodes[0]);
      expect(first.TextScore).toBe(1.5);
      expect(new Node({}).TextScore).toBeNull();
    });

    test('should search nodes with abort', async () => {
      const cancellationToken = {};
      const searchRequest = {
        GraphGUID: mockNodeGuid,
        Ordering: 'CreatedDescending',
        Expr: {
          Left: 'Hello',
          Operator: 'Equals',
          Right: 'World',
        },
      };
      await api.searchNodes(mockGraphGuid, searchRequest, cancellationToken);
      cancellationToken.abort();
    });

    test('should read the first node matching a DataQuery with Relevance ordering', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/first`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json({ ...nodeData[mockNodeGuid], TextScore: 2.25 });
        })
      );
      const response = await api.readFirstNode(mockGraphGuid, {
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: '"new york" eng*',
        Labels: ['label1'],
        IncludeData: true,
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('"new york" eng*');
      expect(capturedBody.Labels).toEqual(['label1']);
      expect(capturedBody.IncludeData).toBe(true);
      expect(response).toBeInstanceOf(Node);
      expect(response.GUID).toBe(nodeData[mockNodeGuid].GUID);
      expect(response.TextScore).toBe(2.25);
    });

    test('should resolve null when no node matches the read-first request', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/first`, () =>
          HttpResponse.json(
            { Error: 'NotFound', Description: 'No matching records found.' },
            { status: 404 }
          )
        )
      );
      const response = await api.readFirstNode(mockGraphGuid, { DataQuery: 'nothing matches' });
      expect(response).toBeNull();
    });

    test('should reject read-first node errors other than NotFound', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes/first`, () =>
          HttpResponse.json({ Error: 'BadRequest', Description: 'Invalid DataQuery.' }, { status: 400 })
        )
      );
      await expect(api.readFirstNode(mockGraphGuid, { DataQuery: 'a*' })).rejects.toBeInstanceOf(ApiErrorResponse);
    });

    test('should throw when the read-first node request is null', async () => {
      await expect(api.readFirstNode(mockGraphGuid, null)).rejects.toThrow('ArgumentNullException: Search Request is null or empty');
    });

    test('should enumerate nodes with a v2.0 enumeration request', async () => {
      let capturedBody = null;
      const objects = [{ ...nodeData[mockNodeGuid], TextScore: 1.75 }];
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(
            toEnumerationEnvelope(objects, {
              MaxResults: 1,
              TotalRecords: 3,
              RecordsRemaining: 2,
              EndOfResults: false,
              ContinuationToken: '22222222-2222-2222-2222-222222222222',
            })
          );
        })
      );
      const response = await api.enumerateNodes(mockGraphGuid, {
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: 'alpha OR beta',
        MaxResults: 1,
        Skip: 0,
        ContinuationToken: '11111111-1111-1111-1111-111111111111',
        IncludeData: true,
        IncludeSubordinates: true,
        Labels: ['label1'],
        Tags: { key: 'value' },
        Expr: { Left: 'Hello', Operator: 'Equals', Right: 'World' },
      });
      expect(capturedBody).toEqual({
        Ordering: 'Relevance',
        DataQuery: 'alpha OR beta',
        MaxResults: 1,
        Skip: 0,
        ContinuationToken: '11111111-1111-1111-1111-111111111111',
        IncludeData: true,
        IncludeSubordinates: true,
        Labels: ['label1'],
        Tags: { key: 'value' },
        Expr: { Left: 'Hello', Operator: 'Equals', Right: 'World' },
      });
      expect(response).toBeInstanceOf(EnumerationResult);
      expect(response.TotalRecords).toBe(3);
      expect(response.RecordsRemaining).toBe(2);
      expect(response.EndOfResults).toBe(false);
      expect(response.ContinuationToken).toBe('22222222-2222-2222-2222-222222222222');
      expect(response.Objects).toHaveLength(1);
      expect(response.Objects[0]).toBeInstanceOf(Node);
      expect(response.Objects[0].TextScore).toBe(1.75);
    });

    test('should enumerate nodes with an empty request body by default', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/nodes`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(toEnumerationEnvelope([nodeData[mockNodeGuid]]));
        })
      );
      const response = await api.enumerateNodes(mockGraphGuid);
      expect(capturedBody).toEqual({});
      expect(response.Objects[0].GUID).toBe(nodeData[mockNodeGuid].GUID);
    });

    test('should read a specific node by GUID', async () => {
      const response = await api.readNode(mockGraphGuid, mockNodeGuid);
      expect(response.GUID).toEqual(mockNodeGuid);
    });

    test('should read a specific node by GUID with abort', async () => {
      const cancellationToken = {};
      await api.readNode(mockGraphGuid, mockNodeGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should update a node', async () => {
      const updatedNodeData = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Updated Node',
        Data: {
          key1: 'updatedValue',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      };
      const response = await api.updateNode(updatedNodeData);
      expect(response instanceof Node).toBe(true);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Node(nodeData[mockNodeGuid])));
    });

    test('should update a node with abort', async () => {
      const cancellationToken = {};
      const updatedNodeData = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Updated Node',
        Data: {
          key1: 'updatedValue',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      };
      await api.updateNode(updatedNodeData, cancellationToken);
      cancellationToken.abort();
    });

    it('throws error when if missed node data while updating a Node', async () => {
      try {
        await api.updateNode();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Node is null or empty');
      }
    });

    test('should delete a node', async () => {
      const response = await api.deleteNode(mockNodeGuid, mockNodeGuid);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should delete a node with abort', async () => {
      const cancellationToken = {};
      await api.deleteNode(mockNodeGuid, mockNodeGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should delete all nodes within a graph', async () => {
      const response = await api.deleteNodes(mockGraphGuid);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should delete all nodes within a graph with abort', async () => {
      const cancellationToken = {};
      await api.deleteNodes(mockGraphGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should delete multiple nodes within a graph', async () => {
      const response = await api.deleteMultipleNodes(mockGraphGuid, mockNodeGuids);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should throw an error when nodeGuids is null', async () => {
      try {
        await api.deleteMultipleNodes(mockGraphGuid, null);
      } catch (err) {
        expect(err.toString()).toBe('Error: ArgumentNullException: nodeGuids is null or empty');
      }
    });

    test('should return an empty array if nodeGuids is an empty array', async () => {
      const response = await api.deleteMultipleNodes(mockGraphGuid, mockEmptyNodeGuids);
      expect(response).toEqual([]);
    });

    test('should delete multiple nodes within a graph with abort', async () => {
      const cancellationToken = {};
      await api.deleteMultipleNodes(mockGraphGuid, mockNodeGuids, cancellationToken);
      cancellationToken.abort();
    });

    test('should create multiple nodes', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const nodes = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: '01010101-0101-0101-0101-010101010101',
          Name: 'Sample Node',
          Data: {
            key1: 'value1',
          },
          CreatedUtc: '2024-10-19T14:35:20.351Z',
        },
        {
          GUID: '02020202-0202-0202-0202-020202020202',
          GraphGUID: '02020202-0202-0202-0202-020202020202',
          Name: 'Custom GUID',
          Data: {
            Hello: "World 1"
          },
          CreatedUtc: '2024-10-19T14:35:20.351Z'
        },
      ];

      const response = await api.createNodes(graphGuid, nodes);
      // expect(response).toEqual(expect.arrayContaining(nodes));
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Node(nodeData[mockNodeGuid])));
    });

    test('should create multiple nodes with minimal return mode', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const nodes = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: graphGuid,
          Name: 'Sample Node',
          Data: { key1: 'value1' },
        },
      ];

      const response = await api.createNodes(graphGuid, nodes, { returnMode: 'minimal' });
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Node(nodeData[mockNodeGuid])));
    });

    test('throws error when node bulk return mode is invalid', async () => {
      await expect(api.createNodes(mockGraphGuid, [{ GraphGUID: mockGraphGuid }], { returnMode: 'invalid' }))
        .rejects
        .toThrow("returnMode must be 'full' or 'minimal'");
    });

    test('should create multiple nodes with abort', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const nodes = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: graphGuid,
          Name: 'Sample Node 1',
          Data: { key1: 'value1' },
          CreatedUtc: '2024-10-19T14:35:20.351Z',
        },
        {
          GUID: '02020202-0202-0202-0202-020202020202',
          GraphGUID: graphGuid,
          Name: 'Sample Node 2',
          Data: { key2: 'value2' },
          CreatedUtc: '2024-10-19T14:35:20.351Z',
        },
      ];

      const cancellationToken = new AbortController();
      await api.createNodes(graphGuid, nodes, cancellationToken);
      cancellationToken.abort();
    });

    test('should return an empty array when creating an empty list of nodes', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const nodes = [];

      const response = await api.createNodes(graphGuid, nodes);
      expect(response).toEqual([]);
    });

    test('throws error when nodes parameter is missing', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      try {
        await api.createNodes(graphGuid);
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Nodes is null or empty');
      }
    });

  });
});
