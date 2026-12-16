import {
  EDGES_AMONG_MAX_NODES,
  GraphExplorerRequestError,
  buildCanvasNodeSearchBody,
  isEdgesAmongUnsupported,
  nodeDegree,
  parseSubgraphJsonl,
  readEdgesAmongNodes,
  readMostConnectedNodes,
  readNeighborhood,
  readNodeSubgraph,
  readNodesByGuid,
  resetEdgesAmongSupport,
  searchCanvasNodes,
} from '@/lib/sdk/graphExplorer';
import { setEndpoint } from '@/lib/sdk/litegraph.service';

const respond = (status: number, body: unknown, statusText = '') =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText,
    json: jest.fn().mockResolvedValue(body),
    text: jest.fn().mockResolvedValue(typeof body === 'string' ? body : JSON.stringify(body)),
  }) as unknown as Response;

const fetchMock = () => global.fetch as jest.Mock;

describe('graphExplorer sdk', () => {
  beforeEach(() => {
    setEndpoint('http://localhost:8701/');
    resetEdgesAmongSupport();
    global.fetch = jest.fn();
  });

  describe('readEdgesAmongNodes', () => {
    it('posts the distinct node GUIDs and returns the edges', async () => {
      const edges = [{ GUID: 'e1', From: 'a', To: 'b' }];
      fetchMock().mockResolvedValue(respond(200, edges));

      const result = await readEdgesAmongNodes('t1', 'g1', ['a', 'b', 'a', '']);

      expect(result).toEqual(edges);
      const [url, init] = fetchMock().mock.calls[0];
      expect(url).toBe('http://localhost:8701/v1.0/tenants/t1/graphs/g1/edges/among');
      expect(init.method).toBe('POST');
      expect(JSON.parse(init.body)).toEqual({ NodeGUIDs: ['a', 'b'], MaxResults: 10000 });
    });

    it('sends at most the server limit of GUIDs', async () => {
      fetchMock().mockResolvedValue(respond(200, []));
      const ids = Array.from({ length: EDGES_AMONG_MAX_NODES + 5 }, (_, i) => `n${i}`);
      await readEdgesAmongNodes('t1', 'g1', ids);
      const body = JSON.parse(fetchMock().mock.calls[0][1].body);
      expect(body.NodeGUIDs).toHaveLength(EDGES_AMONG_MAX_NODES);
    });

    it('does not call the server for an empty set', async () => {
      expect(await readEdgesAmongNodes('t1', 'g1', [])).toEqual([]);
      expect(fetchMock()).not.toHaveBeenCalled();
    });

    it('returns null on 404 (older server) and remembers it for the session', async () => {
      fetchMock().mockResolvedValue(respond(404, { Description: 'Not found' }));

      expect(await readEdgesAmongNodes('t1', 'g1', ['a', 'b'])).toBeNull();
      expect(isEdgesAmongUnsupported()).toBe(true);
      expect(await readEdgesAmongNodes('t1', 'g1', ['a', 'b'])).toBeNull();
      expect(fetchMock()).toHaveBeenCalledTimes(1);
    });

    it('returns null on 405 as well', async () => {
      fetchMock().mockResolvedValue(respond(405, ''));
      expect(await readEdgesAmongNodes('t1', 'g1', ['a', 'b'])).toBeNull();
    });

    it('throws other errors with the status and server message', async () => {
      fetchMock().mockResolvedValue(respond(500, { Description: 'Boom' }, 'Server Error'));
      await expect(readEdgesAmongNodes('t1', 'g1', ['a', 'b'])).rejects.toMatchObject({
        status: 500,
        message: 'Boom',
      });
      expect(isEdgesAmongUnsupported()).toBe(false);
    });

    it('throws 401 and 403 rather than treating them as unsupported', async () => {
      fetchMock().mockResolvedValue(respond(403, { Description: 'Forbidden' }));
      await expect(readEdgesAmongNodes('t1', 'g1', ['a', 'b'])).rejects.toBeInstanceOf(
        GraphExplorerRequestError
      );
      expect(isEdgesAmongUnsupported()).toBe(false);
    });
  });

  it('reads most connected nodes from the enumeration envelope', async () => {
    fetchMock().mockResolvedValue(
      respond(200, { Objects: [{ GUID: 'a', Name: 'A', EdgesIn: 2, EdgesOut: 3 }] })
    );
    const nodes = await readMostConnectedNodes('t1', 'g1', 8);
    expect(nodes).toHaveLength(1);
    expect(fetchMock().mock.calls[0][0]).toBe(
      'http://localhost:8701/v1.0/tenants/t1/graphs/g1/nodes/mostconnected?max-keys=8'
    );
    expect(nodeDegree(nodes[0])).toBe(5);
    expect(nodeDegree({ GUID: 'x', EdgesTotal: 7 } as never)).toBe(7);
    expect(nodeDegree({ GUID: 'x' } as never)).toBeNull();
  });

  it('reads nodes by GUID in chunks', async () => {
    fetchMock().mockResolvedValue(respond(200, { Objects: [{ GUID: 'a' }] }));
    const ids = Array.from({ length: 150 }, (_, i) => `n${i}`);
    await readNodesByGuid('t1', 'g1', ids);
    expect(fetchMock()).toHaveBeenCalledTimes(2);
    expect(fetchMock().mock.calls[0][0]).toContain('/graphs/g1/nodes?guids=n0%2Cn1');
  });

  describe('readNodeSubgraph', () => {
    it('reads one hop around the node with subordinates', async () => {
      fetchMock().mockResolvedValue(
        respond(200, { Nodes: [{ GUID: 'a' }, { GUID: 'b' }], Edges: [{ GUID: 'ab' }] })
      );

      const result = await readNodeSubgraph('t1', 'g1', 'a', 1, 500, 0);

      expect(fetchMock().mock.calls[0][0]).toBe(
        'http://localhost:8701/v1.0/tenants/t1/graphs/g1/nodes/a/subgraph?maxDepth=1&maxNodes=500&maxEdges=0&inclsub=true'
      );
      expect(result.Nodes?.map((n) => n.GUID)).toEqual(['a', 'b']);
      expect(result.Edges?.map((e) => e.GUID)).toEqual(['ab']);
    });

    it('returns empty lists for a body without nodes or edges', async () => {
      fetchMock().mockResolvedValue(respond(200, {}));

      await expect(readNodeSubgraph('t1', 'g1', 'a')).resolves.toEqual({ Nodes: [], Edges: [] });
    });

    it('throws with the status on failure', async () => {
      fetchMock().mockResolvedValue(respond(404, { Description: 'Node not found' }, 'Not Found'));

      await expect(readNodeSubgraph('t1', 'g1', 'a')).rejects.toMatchObject({
        status: 404,
        message: 'Node not found',
      });
    });
  });

  describe('node search', () => {
    it('builds the body from the filled-in fields only', () => {
      expect(
        buildCanvasNodeSearchBody('g1', {
          Name: '  acme ',
          Labels: ['Person', ' '],
          Tags: { team: 'red', ' ': 'x' },
          DataQuery: ' invoice ',
          MaxResults: 50,
        })
      ).toEqual({
        GraphGUID: 'g1',
        Ordering: 'CreatedDescending',
        MaxResults: 50,
        IncludeSubordinates: true,
        Name: 'acme',
        Labels: ['Person'],
        Tags: { team: 'red' },
        DataQuery: 'invoice',
      });
      expect(buildCanvasNodeSearchBody('g1', { MaxResults: 5 })).toEqual({
        GraphGUID: 'g1',
        Ordering: 'CreatedDescending',
        MaxResults: 5,
        IncludeSubordinates: true,
      });
    });

    it('cuts the result to MaxResults and reports the total', async () => {
      fetchMock().mockResolvedValue(
        respond(200, { Nodes: [{ GUID: 'a' }, { GUID: 'b' }, { GUID: 'c' }] })
      );
      const result = await searchCanvasNodes('t1', 'g1', { Name: 'x', MaxResults: 2 });
      expect(result.nodes.map((n) => n.GUID)).toEqual(['a', 'b']);
      expect(result.total).toBe(3);
      expect(result.truncated).toBe(true);
    });

    it('surfaces the server message for a bad data query', async () => {
      fetchMock().mockResolvedValue(respond(400, { Description: 'Invalid data query.' }));
      await expect(
        searchCanvasNodes('t1', 'g1', { DataQuery: '"', MaxResults: 2 })
      ).rejects.toMatchObject({ status: 400, message: 'Invalid data query.' });
    });
  });

  it('parses JSONL exports line by line', () => {
    const text = [
      '# comment',
      '{"Type":"Graph","Object":{"GUID":"g"}}',
      '{"Type":"Node","Object":{"GUID":"a"}}',
      '',
      'not json',
      '{"Type":"Edge","Object":{"GUID":"e","From":"a","To":"b"}}',
    ].join('\n');
    const parsed = parseSubgraphJsonl(text);
    expect(parsed.nodes.map((n) => n.GUID)).toEqual(['a']);
    expect(parsed.edges.map((e) => e.GUID)).toEqual(['e']);
  });

  it('reads a multi-start neighborhood through the JSONL export', async () => {
    fetchMock().mockResolvedValue(respond(200, '{"Type":"Node","Object":{"GUID":"a"}}\n'));
    const result = await readNeighborhood('t1', 'g1', ['a', 'b'], 1, 500);
    expect(result.nodes).toHaveLength(1);
    const [url, init] = fetchMock().mock.calls[0];
    expect(url).toBe('http://localhost:8701/v1.0/tenants/t1/graphs/g1/export/jsonl');
    expect(JSON.parse(init.body)).toMatchObject({
      StartNodeGUIDs: ['a', 'b'],
      MaxDepth: 1,
      MaxNodes: 500,
      Direction: 'Both',
    });
  });
});
