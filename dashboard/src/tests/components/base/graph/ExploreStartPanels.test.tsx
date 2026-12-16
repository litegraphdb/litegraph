import '@testing-library/jest-dom';
import React from 'react';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import ExploreStartPanel, {
  EXPLORE_SEARCH_DEBOUNCE_MS,
} from '@/components/base/graph/explore/ExploreStartPanel';
import SearchStartPanel from '@/components/base/graph/explore/SearchStartPanel';
import {
  buildSearchRequest,
  emptySearchForm,
  parseTagPairs,
} from '@/components/base/graph/explore/searchForm';
import { GraphExplorerRequestError } from '@/lib/sdk/graphExplorer';

const mockSearchNodes = jest.fn();
jest.mock('@/lib/store/slice/slice', () => ({
  useSearchNodesMutation: () => [mockSearchNodes, { isLoading: false }],
}));

jest.mock('@/lib/sdk/graphExplorer', () => {
  const actual = jest.requireActual('@/lib/sdk/graphExplorer');
  return {
    ...actual,
    readMostConnectedNodes: jest.fn(),
    searchCanvasNodes: jest.fn(),
  };
});

const explorer = jest.requireMock('@/lib/sdk/graphExplorer');

describe('ExploreStartPanel', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('lists the most connected nodes with their degree and seeds the picked one', async () => {
    explorer.readMostConnectedNodes.mockResolvedValue([
      { GUID: 'hub', Name: 'Hub', Labels: ['Server'], EdgesIn: 10, EdgesOut: 2 },
      { GUID: 'leaf', Name: 'Leaf', Labels: [], EdgesTotal: 1 },
    ]);
    const onPick = jest.fn();
    render(<ExploreStartPanel graphGuid="g1" tenantGuid="t1" onPick={onPick} />);

    const suggestions = await screen.findAllByTestId('explore-start-suggestion');
    expect(explorer.readMostConnectedNodes).toHaveBeenCalledWith('t1', 'g1', 8);
    expect(suggestions).toHaveLength(2);
    expect(screen.getByText('12 edges')).toBeInTheDocument();
    expect(screen.getByText('1 edge')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Start from Hub' }));
    expect(onPick).toHaveBeenCalledWith(expect.objectContaining({ GUID: 'hub' }));
  });

  it('runs a debounced name search and seeds a match', async () => {
    jest.useFakeTimers();
    explorer.readMostConnectedNodes.mockResolvedValue([]);
    mockSearchNodes.mockResolvedValue({
      data: { Nodes: [{ GUID: 'n1', Name: 'Acme', Labels: [] }] },
    });
    const onPick = jest.fn();
    render(<ExploreStartPanel graphGuid="g1" tenantGuid="t1" onPick={onPick} />);

    fireEvent.change(screen.getByPlaceholderText('Search nodes by name'), {
      target: { value: 'ac' },
    });
    fireEvent.change(screen.getByPlaceholderText('Search nodes by name'), {
      target: { value: 'acm' },
    });
    expect(mockSearchNodes).not.toHaveBeenCalled();
    await act(async () => {
      jest.advanceTimersByTime(EXPLORE_SEARCH_DEBOUNCE_MS);
    });
    jest.useRealTimers();

    expect(mockSearchNodes).toHaveBeenCalledTimes(1);
    expect(mockSearchNodes).toHaveBeenCalledWith(
      expect.objectContaining({ GraphGUID: 'g1', Name: 'acm' })
    );
    const result = await screen.findByTestId('explore-start-result');
    fireEvent.click(result);
    expect(onPick).toHaveBeenCalledWith(expect.objectContaining({ GUID: 'n1' }));
  });

  it('says so when the suggestions cannot be loaded', async () => {
    explorer.readMostConnectedNodes.mockRejectedValue(new Error('nope'));
    render(<ExploreStartPanel graphGuid="g1" tenantGuid="t1" onPick={jest.fn()} />);
    expect(
      await screen.findByText('The most connected nodes could not be loaded.')
    ).toBeInTheDocument();
  });
});

describe('search form', () => {
  it('builds the request from the filled-in fields and clamps max results', () => {
    const built = buildSearchRequest(
      {
        name: ' acme ',
        labels: ['Person'],
        tags: ['team=red', 'region = us=east'],
        dataQuery: 'invoice',
        includeNeighbors: true,
        maxResults: 9999,
      },
      500
    );
    expect(built.request).toEqual({
      Name: 'acme',
      Labels: ['Person'],
      Tags: { team: 'red', region: 'us=east' },
      DataQuery: 'invoice',
      MaxResults: 500,
    });
  });

  it('rejects an empty form and tags without a key', () => {
    expect(buildSearchRequest(emptySearchForm(), 500)).toMatchObject({
      request: null,
      empty: true,
    });
    expect(parseTagPairs(['=x', 'novalue', 'k='])).toEqual({
      tags: { k: '' },
      invalid: ['=x', 'novalue'],
    });
  });
});

describe('SearchStartPanel', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('sends the search and hands the results to the canvas', async () => {
    const result = { nodes: [{ GUID: 'a' }], total: 1, truncated: false };
    explorer.searchCanvasNodes.mockResolvedValue(result);
    const onResults = jest.fn();
    render(
      <SearchStartPanel graphGuid="g1" tenantGuid="t1" maxNodes={500} onResults={onResults} />
    );

    fireEvent.change(screen.getByTestId('search-start-name'), { target: { value: 'acme' } });
    fireEvent.change(screen.getByTestId('search-start-data-query'), {
      target: { value: 'overdue' },
    });
    fireEvent.click(screen.getByTestId('search-start-neighbors'));
    fireEvent.click(screen.getByTestId('search-start-run'));

    await waitFor(() => expect(onResults).toHaveBeenCalledWith(result, true));
    expect(explorer.searchCanvasNodes).toHaveBeenCalledWith('t1', 'g1', {
      Name: 'acme',
      DataQuery: 'overdue',
      MaxResults: 100,
    });
  });

  it('asks for a criterion instead of searching with an empty form', async () => {
    render(
      <SearchStartPanel graphGuid="g1" tenantGuid="t1" maxNodes={500} onResults={jest.fn()} />
    );
    fireEvent.click(screen.getByTestId('search-start-run'));
    expect(await screen.findByText('Fill in at least one field to search.')).toBeInTheDocument();
    expect(explorer.searchCanvasNodes).not.toHaveBeenCalled();
  });

  it('shows the server message inline for an invalid data query', async () => {
    explorer.searchCanvasNodes.mockRejectedValue(
      new GraphExplorerRequestError('Unbalanced quote in data query.', 400)
    );
    const onResults = jest.fn();
    render(
      <SearchStartPanel graphGuid="g1" tenantGuid="t1" maxNodes={500} onResults={onResults} />
    );

    fireEvent.change(screen.getByTestId('search-start-data-query'), { target: { value: '"x' } });
    fireEvent.click(screen.getByTestId('search-start-run'));

    expect(
      await screen.findByText('The server rejected the search: Unbalanced quote in data query.')
    ).toBeInTheDocument();
    expect(onResults).not.toHaveBeenCalled();
  });

  it('explains an empty result', async () => {
    explorer.searchCanvasNodes.mockResolvedValue({ nodes: [], total: 0, truncated: false });
    const onResults = jest.fn();
    render(
      <SearchStartPanel graphGuid="g1" tenantGuid="t1" maxNodes={500} onResults={onResults} />
    );

    fireEvent.change(screen.getByTestId('search-start-name'), { target: { value: 'zzz' } });
    fireEvent.click(screen.getByTestId('search-start-run'));

    expect(await screen.findByText('No nodes match this search.')).toBeInTheDocument();
    expect(onResults).not.toHaveBeenCalled();
  });
});
