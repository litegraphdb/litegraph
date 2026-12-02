import {
  mockGraphGuid,
  graphData,
  searchGraphData,
  graphMockApiResponse,
  graphMockSearchApiResponse,
  subgraphExtractionRequest,
} from './mockData';
import { http, HttpResponse } from 'msw';
import { api, mockEndpoint, mockTenantId } from '../setupTest'; // Adjust paths as needed
import { handlers } from './handlers';
import { getServer } from '../server';
import Graph from '../../src/models/Graph';
import { EnumerationOrderEnum } from '../../src/enums/EnumerationOrderEnum';
import SearchResult from '../../src/models/SearchResult';
import SearchRequest from '../../src/models/SearchRequest';
import EnumerationResult from '../../src/models/EnumerationResult';
import ApiErrorResponse from '../../src/models/ApiErrorResponse';
import { toEnumerationEnvelope } from '../enumerationEnvelope';

const server = getServer(handlers);

describe('GraphRoute Tests', () => {
  beforeAll(() => {
    server.listen();
  });
  afterEach(() => {
    server.resetHandlers();
  });
  afterAll(() => server.close());

  describe('GraphRoute', () => {
    test('should check if graph exists by GUID', async () => {
      const response = await api.graphExists(mockGraphGuid);
      expect(response).toBe(true); // Assuming the mock returns true
    });

    test('should create a graph', async () => {
      const response = await api.createGraph({
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Sample Node',
        Data: {
          key1: 'value1',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      });
      expect(response.GUID).toEqual(mockGraphGuid);
      expect(true).toBe(response instanceof Graph);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Graph(graphData[mockGraphGuid])));
    });

    it('throws error when creating a Graph', async () => {
      try {
        await api.createGraph();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Graph is null or empty');
      }
    });

    test('should read all graphs', async () => {
      const response = await api.readGraphs();
      expect(response.TotalRecords).toBe(2);
      expect(Array.isArray(response.Objects)).toBe(true);
      response.Objects.map((graph) => {
        expect(JSON.stringify(graph)).toBe(JSON.stringify(new Graph(graphData[graph.GUID])));
      });
    });

    test('should search graphs', async () => {
      const searchRequest = {
        Ordering: 'CreatedDescending',
        Expr: {
          Left: 'Hello',
          Operator: 'Equals',
          Right: 'World',
        },
      };
      const response = await api.searchGraphs(searchRequest);
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchGraphData[mockGraphGuid])));
    });

    test('should send DataQuery in the graph search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchGraphData[mockGraphGuid]);
        })
      );
      const searchRequest = new SearchRequest({
        Ordering: 'CreatedDescending',
        DataQuery: '"new york" eng* alpha OR beta',
      });
      const response = await api.searchGraphs(searchRequest);
      expect(capturedBody.DataQuery).toBe('"new york" eng* alpha OR beta');
      expect(JSON.stringify(response)).toEqual(JSON.stringify(new SearchResult(searchGraphData[mockGraphGuid])));
    });

    test('should send a null DataQuery by default in the graph search request body', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(searchGraphData[mockGraphGuid]);
        })
      );
      await api.searchGraphs(new SearchRequest({ Ordering: 'CreatedDescending' }));
      expect(capturedBody).toHaveProperty('DataQuery', null);
    });

    test('should send Relevance ordering with DataQuery and parse TextScore for graph search', async () => {
      let capturedBody = null;
      const scored = {
        ...searchGraphData[mockGraphGuid],
        Graphs: searchGraphData[mockGraphGuid].Graphs.map((obj, i) => ({ ...obj, TextScore: 1.5 - i * 0.25 })),
      };
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/search`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(scored);
        })
      );
      const response = await api.searchGraphs({
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: 'alpha beta',
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('alpha beta');
      const first = new Graph(response.graphs[0]);
      expect(first.TextScore).toBe(1.5);
      expect(new Graph({}).TextScore).toBeNull();
    });

    test('should read the first graph matching a DataQuery with Relevance ordering', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/first`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json({ ...graphData[mockGraphGuid], TextScore: 2.25 });
        })
      );
      const response = await api.readFirstGraph({
        Ordering: EnumerationOrderEnum.Relevance,
        DataQuery: '"new york" eng*',
        Labels: ['label1'],
        IncludeData: true,
      });
      expect(capturedBody.Ordering).toBe('Relevance');
      expect(capturedBody.DataQuery).toBe('"new york" eng*');
      expect(capturedBody.Labels).toEqual(['label1']);
      expect(capturedBody.IncludeData).toBe(true);
      expect(response).toBeInstanceOf(Graph);
      expect(response.GUID).toBe(graphData[mockGraphGuid].GUID);
      expect(response.TextScore).toBe(2.25);
    });

    test('should resolve null when no graph matches the read-first request', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/first`, () =>
          HttpResponse.json(
            { Error: 'NotFound', Description: 'No matching records found.' },
            { status: 404 }
          )
        )
      );
      const response = await api.readFirstGraph({ DataQuery: 'nothing matches' });
      expect(response).toBeNull();
    });

    test('should reject read-first graph errors other than NotFound', async () => {
      server.use(
        http.post(`${mockEndpoint}v1.0/tenants/${mockTenantId}/graphs/first`, () =>
          HttpResponse.json({ Error: 'BadRequest', Description: 'Invalid DataQuery.' }, { status: 400 })
        )
      );
      await expect(api.readFirstGraph({ DataQuery: 'a*' })).rejects.toBeInstanceOf(ApiErrorResponse);
    });

    test('should throw when the read-first graph request is null', async () => {
      await expect(api.readFirstGraph(null)).rejects.toThrow('ArgumentNullException: Search Request is null or empty');
    });

    test('should enumerate graphs with a v2.0 enumeration request', async () => {
      let capturedBody = null;
      const objects = [{ ...graphData[mockGraphGuid], TextScore: 1.75 }];
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs`, async ({ request }) => {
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
      const response = await api.enumerateGraphs({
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
      expect(response.Objects[0]).toBeInstanceOf(Graph);
      expect(response.Objects[0].TextScore).toBe(1.75);
    });

    test('should enumerate graphs with an empty request body by default', async () => {
      let capturedBody = null;
      server.use(
        http.post(`${mockEndpoint}v2.0/tenants/${mockTenantId}/graphs`, async ({ request }) => {
          capturedBody = await request.json();
          return HttpResponse.json(toEnumerationEnvelope([graphData[mockGraphGuid]]));
        })
      );
      const response = await api.enumerateGraphs();
      expect(capturedBody).toEqual({});
      expect(response.Objects[0].GUID).toBe(graphData[mockGraphGuid].GUID);
    });

    test('should read a specific graph by GUID', async () => {
      const response = await api.readGraph(mockGraphGuid);
      expect(response.GUID).toEqual(mockGraphGuid);
    });

    test('should update a graph', async () => {
      const updatedGraphData = {
        GUID: '01010101-0101-0101-0101-010101010101',
        GraphGUID: '01010101-0101-0101-0101-010101010101',
        Name: 'Sample Node',
        Data: {
          key1: 'value1',
        },
        CreatedUtc: '2024-10-19T14:35:20.351Z',
      };
      const response = await api.updateGraph(updatedGraphData);
      expect(true).toBe(response instanceof Graph);
      expect(JSON.stringify(response)).toBe(JSON.stringify(new Graph(graphData[mockGraphGuid])));
    });

    it('throws error when if missed graph data while updating a Graph', async () => {
      try {
        await api.updateGraph();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: Graph is null or empty');
      }
    });

    test('should delete a graph', async () => {
      const response = await api.deleteGraph(mockGraphGuid);
      expect(response).toBeUndefined(); // Assuming delete operation returns nothing
    });

    test('should export a graph to GEXF format', async () => {
      const response = await api.exportGraphToGexf(mockGraphGuid);
      expect(response).toContain('<?xml'); // Checking for GEXF format
    });

    test('should export a graph to GEXF format with abort', async () => {
      const cancellationToken = {};
      await api.exportGraphToGexf(mockGraphGuid, cancellationToken);
      cancellationToken.abort();
    });

    test('should export a graph to JSONL format', async () => {
      const response = await api.exportGraphToJsonl(mockGraphGuid, {
        includeData: true,
        includeSubordinates: true,
      });
      expect(response).toContain('# litegraph-jsonl');
      expect(response).toContain('"Type":"Node"');
    });

    it('throws error when exporting to JSONL without a graph GUID', async () => {
      try {
        await api.exportGraphToJsonl();
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: GraphGuid is null or empty');
      }
    });

    test('should export a subgraph to JSONL format', async () => {
      const response = await api.exportSubgraphToJsonl(mockGraphGuid, subgraphExtractionRequest);
      expect(response).toContain('# litegraph-jsonl');
      expect(response).toContain('"Type":"Edge"');
    });

    it('throws error when exporting a subgraph without a request', async () => {
      try {
        await api.exportSubgraphToJsonl(mockGraphGuid);
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: SubgraphExtractionRequest is null or empty');
      }
    });

    test('should import JSONL into an existing graph', async () => {
      const jsonl = await api.exportGraphToJsonl(mockGraphGuid);
      const response = await api.importGraphFromJsonl(mockGraphGuid, jsonl, {
        guidStrategy: 'preserve',
        onError: 'skip',
        batchSize: 100,
      });
      expect(response.Success).toBe(true);
      expect(response.GraphGUID).toBe(mockGraphGuid);
      expect(response.NodesCreated).toBe(2);
      expect(response.EdgesCreated).toBe(1);
    });

    test('should import JSONL as a new graph', async () => {
      const jsonl = await api.exportGraphToJsonl(mockGraphGuid);
      const response = await api.importGraphAsNewFromJsonl(jsonl, {
        guidStrategy: 'regenerate',
      });
      expect(response.Success).toBe(true);
      expect(response.GraphsCreated).toBe(1);
    });

    it('throws error when importing JSONL without data', async () => {
      try {
        await api.importGraphFromJsonl(mockGraphGuid);
      } catch (err) {
        expect(err instanceof Error).toBe(true);
        expect(err.toString()).toBe('Error: ArgumentNullException: JsonlString is null or empty');
      }
    });
  });
});
