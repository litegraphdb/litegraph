import { CanvasNodeSearchRequest } from '@/lib/sdk/graphExplorer';

/** Default number of search results seeded onto the canvas. */
export const DEFAULT_SEARCH_MAX_RESULTS = 100;

export interface SearchFormValues {
  name: string;
  labels: string[];
  /** Tag filters as `key=value` entries. */
  tags: string[];
  dataQuery: string;
  includeNeighbors: boolean;
  maxResults: number;
}

export interface SearchFormBuild {
  request: CanvasNodeSearchRequest | null;
  /** Tag entries without a `=` (or with an empty key). */
  invalidTags: string[];
  /** True when no criterion was given. */
  empty: boolean;
}

export const emptySearchForm = (): SearchFormValues => ({
  name: '',
  labels: [],
  tags: [],
  dataQuery: '',
  includeNeighbors: false,
  maxResults: DEFAULT_SEARCH_MAX_RESULTS,
});

/** Splits `key=value` entries into a tag map; the first `=` separates key and value. */
export const parseTagPairs = (
  entries: string[]
): { tags: Record<string, string>; invalid: string[] } => {
  const tags: Record<string, string> = {};
  const invalid: string[] = [];
  entries.forEach((entry) => {
    const index = entry.indexOf('=');
    const key = index > 0 ? entry.slice(0, index).trim() : '';
    if (!key) {
      invalid.push(entry);
      return;
    }
    tags[key] = entry.slice(index + 1).trim();
  });
  return { tags, invalid };
};

/**
 * Builds the node search request from the form. `request` is null when a tag entry is invalid or no criterion
 * was given; `maxResults` is clamped to 1..`maxNodes`.
 */
export const buildSearchRequest = (values: SearchFormValues, maxNodes: number): SearchFormBuild => {
  const name = values.name.trim();
  const labels = values.labels.map((label) => label.trim()).filter(Boolean);
  const dataQuery = values.dataQuery.trim();
  const { tags, invalid } = parseTagPairs(values.tags);
  const empty = !name && labels.length === 0 && Object.keys(tags).length === 0 && !dataQuery;
  if (invalid.length > 0 || empty) return { request: null, invalidTags: invalid, empty };
  const maxResults = Math.max(
    1,
    Math.min(maxNodes, Math.floor(values.maxResults || DEFAULT_SEARCH_MAX_RESULTS))
  );
  const request: CanvasNodeSearchRequest = { MaxResults: maxResults };
  if (name) request.Name = name;
  if (labels.length) request.Labels = labels;
  if (Object.keys(tags).length) request.Tags = tags;
  if (dataQuery) request.DataQuery = dataQuery;
  return { request, invalidTags: [], empty: false };
};
