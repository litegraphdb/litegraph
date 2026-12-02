import { mockEdgeGuid, mockGraphGuid, edgeData, searchEdgeData, mockEdgeGuids, mockEmptyEdgeGuids, edgeMockApiResponse, edgeMockSearchApiResponse } from './mockData';
import { http, HttpResponse } from 'msw';
import { api, mockEndpoint, mockTenantId } from '../setupTest'; // Adjust paths as needed
import { handlers } from './handlers';
import { getServer } from '../server';
import Edge from '../../src/models/Edge';
import { EnumerationOrderEnum } from '../../src/enums/EnumerationOrderEnum';
import SearchResult from '../../src/models/SearchResult';
import SearchRequest from '../../src/models/SearchRequest';
import EnumerationResult from '../../src/models/EnumerationResult';
import ApiErrorResponse from '../../src/models/ApiErrorResponse';
import { toEnumerationEnvelope } from '../enumerationEnvelope';

const server = getServer(handlers);

describe('EdgeRoute Tests', () => {
  beforeAll(() => {
    server.listen();
  });

  afterEach(() => {
    server.resetHandlers();
  });

  afterAll(() => {
    server.close();
  });

  describe('EdgeRoute', () => {
    test('should check if edge exists by GUID', async () => {
      const response = await api.edgeExists(mockGraphGuid, mockEdgeGuid);
      expect(response).toBe(true); // Assuming the mock returns true
    });

    test('should create a edge', async () => {
      const newEdge = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'My test edge',
        From: '2b1520be-d285-4f22-8c74-f296047162b9',
        To: '784cfa37-fb06-4f81-b10d-f1167dfe2b22',
        Cost: 10,
        Data: {
          Hello: 'World',
        },
        CreatedUtc: '2024-07-01 15:43:06.991834',
      };
      const response = await api.createEdge(newEdge);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Edge(edgeData[mockEdgeGuid])));
    });

    it('throws error when creating a Edge', async () => {
      try {
        await api.createEdge();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: edge is null or empty');
      }
    });

    test('should read all edges of a graph', async () => {
      const response = await api.readEdges(mockGraphGuid);
      expect(Array.isArray(response.Objects)).toBe(true);
      expect(response.TotalRecords).toBe(response.Objects.length);
      response.Objects.map((edge) => {
        expect(JSON.stringify(edge)).toBe(JSON.stringify(new Edge(edgeData[edge.GUID])));
      });
    });

    test('should search edges', async () => {
      const searchRequest = {
        Ordering: 'CreatedDescending',
        Expr: {
          Left: 'Hello',
          Operator: 'Equals',
          Right: 'World',
        },
      };
      const response = await api.searchEdges(mockGraphGuid, searchRequest);
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchEdgeData[mockGraphGuid])));
    });

    test('should send DataQuery in the edge search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchEdgeData[mockGraphGuid]);
        })
      );
      const searchRequest = new SearchRequest({
        Ordering: 'CreatedDescending',
        DataQuery: '"new york" eng* alpha OR beta',
      });
      const response = await api.searchEdges(mockGraphGuid, searchRequest);
      expect(capturedBody.DataQuery).toBe('"new york" eng* alpha OR beta');
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchEdgeData[mockGraphGuid])));
    });

    test('should send a null DataQuery by default in the edge search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchEdgeData[mockGraphGuid]);
        })
      );
      await api.searchEdges(mockGraphGuid, new SearchRequest({ Ordering: 'CreatedDescending' }));
      expect(capturedBody).toHaveProperty('DataQuery', null);
    });

    test('should send Relevance ordering with DataQuery and parse TextScore for edge search', async () => {
      let capturedBody = null;
      const scored = {
        ...searchEdgeData[mockGraphGuid],
        Edges: searchEdgeData[mockGraphGuid].Edges.map((obj, i) => ({ ...obj, TextScore: 1.5 - i * 0.25 })),
      };
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(scored);
        })
      );
      const response = await api.searchEdges(mockGraphGuid, {
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: 'alpha beta',
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('alpha beta');
      const first = new Edge(response.edges[0]);
      expect(first.TextScore).toBe(1.5);
      expect(new Edge({}).TextScore).toBeNull();
    });

    test('should read the first edge matching a DataQuery with Relevance ordering', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/first`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json({ ...edgeData[mockEdgeGuid], TextScore: 2.25 });
        })
      );
      const response = await api.readFirstEdge(mockGraphGuid, {
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: '"new york" eng*',
        Labels: ['label1'],
        IncludeData: true,
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('"new york" eng*');
      expect(capturedBody.Labels).toEqual(['label1']);
      expect(capturedBody.IncludeData).toBe(true);
      expect(response).toBeInstanceOf(Edge);
      expect(response.GUID).toBe(edgeData[mockEdgeGuid].GUID);
      expect(response.TextScore).toBe(2.25);
    });

    test('should resolve null when no edge matches the read-first request', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/first`, () =>
          HttpResponse.json(
            { Error: 'NotFound', Description: 'No matching records found.' },
            { status: 404 }
          )
        )
      );
      const response = await api.readFirstEdge(mockGraphGuid, { DataQuery: 'nothing matches' });
      expect(response).toBeNull();
    });

    test('should reject read-first edge errors other than NotFound', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges/first`, () =>
          HttpResponse.json({ Error: 'BadRequest', Description: 'Invalid DataQuery.' }, { status: 400 })
        )
      );
      await expect(api.readFirstEdge(mockGraphGuid, { DataQuery: 'a*' })).rejects.toBeInstanceOf(ApiErrorResponse);
    });

    test('should throw when the read-first edge request is null', async () => {
      await expect(api.readFirstEdge(mockGraphGuid, null)).rejects.toThrow('ArgumentNullException: Search Request is null or empty');
    });

    test('should enumerate edges with a v2.0 enumeration request', async () => {
      let capturedBody = null;
      const objects = [{ ...edgeData[mockEdgeGuid], TextScore: 1.75 }];
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges`, async ({ request }) => {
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
      const response = await api.enumerateEdges(mockGraphGuid, {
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
      expect(response.Objects[0]).toBeInstanceOf(Edge);
      expect(response.Objects[0].TextScore).toBe(1.75);
    });

    test('should enumerate edges with an empty request body by default', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs/${mockGraphGuid}/edges`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(toEnumerationEnvelope([edgeData[mockEdgeGuid]]));
        })
      );
      const response = await api.enumerateEdges(mockGraphGuid);
      expect(capturedBody).toEqual({});
      expect(response.Objects[0].GUID).toBe(edgeData[mockEdgeGuid].GUID);
    });

    test('should read a specific edge by GUID', async () => {
      const response = await api.readEdge(mockGraphGuid, mockEdgeGuid);
      expect(response.GUID).toEqual(mockEdgeGuid);
    });

    test('should update a edge', async () => {
      const updatedEdgeData = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'My test edge',
        From: '2b1520be-d285-4f22-8c74-f296047162b9',
        To: '784cfa37-fb06-4f81-b10d-f1167dfe2b22',
        Cost: 10,
        Data: {
          Hello: 'World',
        },
        CreatedUtc: '2024-07-01 15:43:06.991834',
      };
      const response = await api.updateEdge(updatedEdgeData);
      expect(response instanceof Edge).toBe(true);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Edge(edgeData[mockEdgeGuid])));
    });

    it('throws error when if missed edge data while updating a Edge', async () => {
      try {
        await api.updateEdge();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Edge is null or empty');
      }
    });

    test('should delete a edge', async () => {
      const response = await api.deleteEdge(mockEdgeGuid, mockEdgeGuid);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should delete all edges within a graph', async () => {
      const response = await api.deleteEdges(mockGraphGuid);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should delete all edges within a graph with abort', async () => {
      const cancellationToken = {};
      await api.deleteEdges(mockGraphGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should delete multiple edges within a graph', async () => {
      const response = await api.deleteMultipleEdges(mockGraphGuid, mockEdgeGuids);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should throw an error when edgeGuids is null', async () => {
      try {
        await api.deleteMultipleEdges(mockGraphGuid, null);
      } catch (err) {
        expect(err.toString()).toBe('Error: ArgumentNullException: edgeGuids is null or empty');
      }
    });

    test('should return an empty array if edgeGuids is an empty array', async () => {
      const response = await api.deleteMultipleEdges(mockGraphGuid, mockEmptyEdgeGuids);
      expect(response).toEqual([]);
    });

    test('should delete multiple edges within a graph with abort', async () => {
      const cancellationToken = {};
      await api.deleteMultipleEdges(mockGraphGuid, mockEdgeGuids, cancellationToken);
      cancellationToken.abort();
    });

    test('should create multiple edges', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const edges = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: '01010101-0101-0101-0101-010101010101',
          Name: 'My test edge',
          From: '2b1520be-d285-4f22-8c74-f296047162b9',
          To: '784cfa37-fb06-4f81-b10d-f1167dfe2b22',
          Cost: 10,
          Data: {
            Hello: 'World',
          },
          CreatedUtc: '2024-07-01 15:43:06.991834',
        },
        {
          GUID: '02020202-0202-0202-0202-020202020202',
          GraphGUID: '02020202-0202-0202-0202-020202020202',
          Name: "My test edge",
          From: "2b1520be-d285-4f22-8c74-f296047162b9",
          To: "784cfa37-fb06-4f81-b10d-f1167dfe2b22",
          Cost: 10,
          Data: {
            Hello: "World 1"
          },
          CreatedUtc: "2024-07-01 15:43:06.991834"
        },
      ];

      const response = await api.createEdges(graphGuid, edges);
      // expect(response).toEqual(expect.arrayContaining(edges));
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Edge(edgeData[mockEdgeGuid])));
    });

    test('should create multiple edges with minimal return mode', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const edges = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: graphGuid,
          Name: 'Sample Edge',
          From: '2b1520be-d285-4f22-8c74-f296047162b9',
          To: '784cfa37-fb06-4f81-b10d-f1167dfe2b22',
        },
      ];

      const response = await api.createEdges(graphGuid, edges, { returnMode: 'minimal' });
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Edge(edgeData[mockEdgeGuid])));
    });

    test('throws error when edge bulk return mode is invalid', async () => {
      await expect(api.createEdges(mockGraphGuid, [{ GraphGUID: mockGraphGuid }], { returnMode: 'invalid' }))
        .rejects
        .toThrow("returnMode must be 'full' or 'minimal'");
    });

    test('should create multiple edges with abort', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const edges = [
        {
          GUID: '01010101-0101-0101-0101-010101010101',
          GraphGUID: graphGuid,
          Name: 'Sample Edge 1',
          Data: { key1: 'value1' },
          CreatedUtc: '2024-10-19T14:35:20.351Z',
        },
        {
          GUID: '02020202-0202-0202-0202-020202020202',
          GraphGUID: graphGuid,
          Name: 'Sample Edge 2',
          Data: { key2: 'value2' },
          CreatedUtc: '2024-10-19T14:35:20.351Z',
        },
      ];

      const cancellationToken = new AbortController();
      await api.createEdges(graphGuid, edges, cancellationToken);
      cancellationToken.abort();
    });

    test('should return an empty array when creating an empty list of edges', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      const edges = [];

      const response = await api.createEdges(graphGuid, edges);
      expect(response).toEqual([]);
    });

    test('throws error when edges parameter is missing', async () => {
      const graphGuid = '01010101-0101-0101-0101-010101010101';
      try {
        await api.createEdges(graphGuid);
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Edges is null or empty');
      }
    });



  });
});
