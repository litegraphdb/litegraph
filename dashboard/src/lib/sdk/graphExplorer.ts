import { Edge, Node } from 'litegraphdb/dist/types/types';
import { buildHeaders, buildQuery, extractErrorMessage, getBaseUrl } from './importExport';

/** Most node GUIDs one `edges/among` request accepts. */
export const EDGES_AMONG_MAX_NODES = 1000;

/** Default and largest `MaxResults` for one `edges/among` request. */
export const EDGES_AMONG_DEFAULT_MAX_RESULTS = 10000;

/** An HTTP failure from one of the graph explorer requests; `status` is the response status. */
export class GraphExplorerRequestError extends Error {
  status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'GraphExplorerRequestError';
    this.status = status;
  }
}

/** A node from `nodes/mostconnected`, with the edge counts the server computed. */
export type ConnectedNode = Node & {
  EdgesIn?: number | null;
  EdgesOut?: number | null;
  EdgesTotal?: number | null;
};

/** The node search the Search start form sends (`POST graphs/{g}/nodes/search`). */
export type CanvasNodeSearchRequest = {
  Name?: string;
  Labels?: string[];
  Tags?: Record<string, string>;
  DataQuery?: string;
  MaxResults: number;
};

/** Nodes matching a search, cut to the requested count; `total` is how many matched before the cut. */
export type CanvasNodeSearchResult = {
  nodes: Node[];
  total: number;
  truncated: boolean;
};

/** Nodes and edges read from a JSONL export. */
export type JsonlSubgraph = {
  nodes: Node[];
  edges: Edge[];
};

// Base URLs whose server answered `edges/among` with 404 or 405: an older server without the route. Remembered for
// the session so the canvas stops asking; the canvas then shows only the edges that subgraph results carry.
const _EdgesAmongUnsupported = new Set<string>();

const tenantGraphUrl = (tenantGuid: string, graphGuid: string): string =>
  `${getBaseUrl()}/v1.0/tenants/${encodeURIComponent(tenantGuid)}/graphs/${encodeURIComponent(graphGuid)}`;

const throwForStatus = async (response: Response): Promise<void> => {
  if (!response.ok) {
    throw new GraphExplorerRequestError(await extractErrorMessage(response), response.status);
  }
};

/** True when this session already learned that the server has no `edges/among` route. */
export const isEdgesAmongUnsupported = (): boolean => _EdgesAmongUnsupported.has(getBaseUrl());

/** Forgets what the session learned about `edges/among` support (tests, or after switching servers). */
export const resetEdgesAmongSupport = (): void => {
  _EdgesAmongUnsupported.clear();
};

/**
 * Reads every edge whose two ends are both in `nodeGuids` (`POST graphs/{g}/edges/among`).
 * Returns `null`, without an error, when the server has no such route (404 or 405, a server older than v10.4);
 * the answer is remembered for the session and later calls return `null` without a request.
 * @throws {GraphExplorerRequestError} On any other non-2xx response.
 */
export const readEdgesAmongNodes = async (
  tenantGuid: string,
  graphGuid: string,
  nodeGuids: string[],
  maxResults: number = EDGES_AMONG_DEFAULT_MAX_RESULTS
): Promise<Edge[] | null> => {
  const unique = Array.from(new Set(nodeGuids.filter(Boolean)));
  if (unique.length === 0) return [];
  if (isEdgesAmongUnsupported()) return null;
  const response = await fetch(`${tenantGraphUrl(tenantGuid, graphGuid)}/edges/among`, {
    method: 'POST',
    headers: buildHeaders('application/json', 'application/json'),
    body: JSON.stringify({
      NodeGUIDs: unique.slice(0, EDGES_AMONG_MAX_NODES),
      MaxResults: maxResults,
    }),
  });
  if (response.status === 404 || response.status === 405) {
    _EdgesAmongUnsupported.add(getBaseUrl());
    return null;
  }
  await throwForStatus(response);
  const body = (await response.json()) as Edge[] | null;
  return Array.isArray(body) ? body : [];
};

/**
 * Reads up to `maxResults` of the graph's most connected nodes (`GET graphs/{g}/nodes/mostconnected`).
 * @throws {GraphExplorerRequestError} On a non-2xx response.
 */
export const readMostConnectedNodes = async (
  tenantGuid: string,
  graphGuid: string,
  maxResults: number = 8
): Promise<ConnectedNode[]> => {
  // No `inclsub`: the server reads subordinates for every node before ranking, which is many times slower, and the
  // suggestions only need names and edge counts (an expansion reads the node again with its labels).
  const query = buildQuery({ 'max-keys': maxResults });
  const response = await fetch(
    `${tenantGraphUrl(tenantGuid, graphGuid)}/nodes/mostconnected${query}`,
    {
      method: 'GET',
      headers: buildHeaders('application/json'),
    }
  );
  await throwForStatus(response);
  const body = (await response.json()) as { Objects?: ConnectedNode[] } | ConnectedNode[] | null;
  const objects = Array.isArray(body) ? body : body?.Objects || [];
  return objects.slice(0, maxResults);
};

/** The number of edges touching a node from `nodes/mostconnected`, or `null` when the server did not say. */
export const nodeDegree = (node: ConnectedNode): number | null => {
  if (typeof node.EdgesTotal === 'number') return node.EdgesTotal;
  if (typeof node.EdgesIn === 'number' || typeof node.EdgesOut === 'number') {
    return (node.EdgesIn || 0) + (node.EdgesOut || 0);
  }
  return null;
};

/** Builds the search body from the form values; blank values are left out. */
export const buildCanvasNodeSearchBody = (
  graphGuid: string,
  request: CanvasNodeSearchRequest
): Record<string, unknown> => {
  const body: Record<string, unknown> = {
    GraphGUID: graphGuid,
    Ordering: 'CreatedDescending',
    MaxResults: request.MaxResults,
    IncludeSubordinates: true,
  };
  const name = request.Name?.trim();
  if (name) body.Name = name;
  const labels = (request.Labels || []).map((label) => label.trim()).filter(Boolean);
  if (labels.length) body.Labels = labels;
  const tags = Object.entries(request.Tags || {}).filter(([key]) => key.trim());
  if (tags.length) body.Tags = Object.fromEntries(tags.map(([key, value]) => [key.trim(), value]));
  const dataQuery = request.DataQuery?.trim();
  if (dataQuery) body.DataQuery = dataQuery;
  return body;
};

/**
 * Searches nodes for the canvas (`POST graphs/{g}/nodes/search`) and keeps the first `MaxResults` matches.
 * @throws {GraphExplorerRequestError} On a non-2xx response; a bad `DataQuery` answers 400 with the reason.
 */
export const searchCanvasNodes = async (
  tenantGuid: string,
  graphGuid: string,
  request: CanvasNodeSearchRequest
): Promise<CanvasNodeSearchResult> => {
  const response = await fetch(`${tenantGraphUrl(tenantGuid, graphGuid)}/nodes/search`, {
    method: 'POST',
    headers: buildHeaders('application/json', 'application/json'),
    body: JSON.stringify(buildCanvasNodeSearchBody(graphGuid, request)),
  });
  await throwForStatus(response);
  const body = (await response.json()) as { Nodes?: Node[] | null } | null;
  const all = body?.Nodes || [];
  return {
    nodes: all.slice(0, request.MaxResults),
    total: all.length,
    truncated: all.length > request.MaxResults,
  };
};

/** Nodes and edges around one node, as `GET graphs/{g}/nodes/{n}/subgraph` returns them. */
export interface NodeSubgraph {
  Nodes?: Node[] | null;
  Edges?: Edge[] | null;
}

/**
 * Reads a node's neighborhood (`GET graphs/{g}/nodes/{n}/subgraph`) with labels and tags but without data. A raw read
 * rather than the RTK mutation, so a failure reaches the caller only and is not also shown as a global error toast.
 * @param maxDepth Hops from the node; default 1 (direct neighbors).
 * @param maxNodes Most nodes returned, the start node included; 0 means the server's default.
 * @param maxEdges Most edges returned; 0 means the server's default.
 * @throws {GraphExplorerRequestError} On a non-2xx response.
 */
export const readNodeSubgraph = async (
  tenantGuid: string,
  graphGuid: string,
  nodeGuid: string,
  maxDepth: number = 1,
  maxNodes: number = 0,
  maxEdges: number = 0
): Promise<NodeSubgraph> => {
  const query = buildQuery({ maxDepth, maxNodes, maxEdges, inclsub: true });
  const response = await fetch(
    `${tenantGraphUrl(tenantGuid, graphGuid)}/nodes/${encodeURIComponent(nodeGuid)}/subgraph${query}`,
    { method: 'GET', headers: buildHeaders('application/json') }
  );
  await throwForStatus(response);
  const body = (await response.json()) as NodeSubgraph | null;
  return { Nodes: body?.Nodes || [], Edges: body?.Edges || [] };
};

/** How many GUIDs one `nodes?guids=` read carries, to keep the URL short. */
const READ_NODES_CHUNK = 100;

/**
 * Reads nodes by GUID (`GET graphs/{g}/nodes?guids=...`, in chunks); GUIDs that no longer exist are left out.
 * @throws {GraphExplorerRequestError} On a non-2xx response.
 */
export const readNodesByGuid = async (
  tenantGuid: string,
  graphGuid: string,
  nodeGuids: string[]
): Promise<Node[]> => {
  const unique = Array.from(new Set(nodeGuids.filter(Boolean)));
  const nodes: Node[] = [];
  for (let i = 0; i < unique.length; i += READ_NODES_CHUNK) {
    const chunk = unique.slice(i, i + READ_NODES_CHUNK);
    const query = buildQuery({ guids: chunk.join(','), inclsub: true, 'max-keys': chunk.length });
    const response = await fetch(`${tenantGraphUrl(tenantGuid, graphGuid)}/nodes${query}`, {
      method: 'GET',
      headers: buildHeaders('application/json'),
    });
    await throwForStatus(response);
    const body = (await response.json()) as { Objects?: Node[] } | Node[] | null;
    nodes.push(...(Array.isArray(body) ? body : body?.Objects || []));
  }
  return nodes;
};

/** Parses JSONL export text (`{"Type":"Node"|"Edge"|"Graph","Object":{...}}` per line; `#` lines are comments). */
export const parseSubgraphJsonl = (text: string): JsonlSubgraph => {
  const nodes: Node[] = [];
  const edges: Edge[] = [];
  for (const raw of text.split('\n')) {
    const line = raw.trim();
    if (!line || line.startsWith('#')) continue;
    let record: { Type?: string; Object?: unknown } | null = null;
    try {
      record = JSON.parse(line);
    } catch {
      continue;
    }
    if (!record || !record.Object) continue;
    if (record.Type === 'Node') nodes.push(record.Object as Node);
    else if (record.Type === 'Edge') edges.push(record.Object as Edge);
  }
  return { nodes, edges };
};

/**
 * Reads the start nodes and their direct neighbors in one request (`POST graphs/{g}/export/jsonl` with
 * `StartNodeGUIDs` and `MaxDepth`), parsed line by line.
 * @throws {GraphExplorerRequestError} On a non-2xx response.
 */
export const readNeighborhood = async (
  tenantGuid: string,
  graphGuid: string,
  startNodeGuids: string[],
  maxDepth: number = 1,
  maxNodes: number = 0
): Promise<JsonlSubgraph> => {
  const response = await fetch(`${tenantGraphUrl(tenantGuid, graphGuid)}/export/jsonl`, {
    method: 'POST',
    headers: buildHeaders('application/x-ndjson', 'application/json'),
    body: JSON.stringify({
      TenantGUID: tenantGuid,
      GraphGUID: graphGuid,
      StartNodeGUIDs: startNodeGuids,
      MaxDepth: maxDepth,
      Direction: 'Both',
      MaxNodes: maxNodes,
      MaxEdges: 0,
      IncludeData: false,
      IncludeSubordinates: true,
    }),
  });
  await throwForStatus(response);
  return parseSubgraphJsonl(await response.text());
};
