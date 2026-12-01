import '@testing-library/jest-dom';
import React from 'react';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import GraphPage from '@/app/dashboard/[tenantId]/graphs/graphs/page';
import NodePage from '@/app/dashboard/[tenantId]/graphs/nodes/page';
import EdgePage from '@/app/dashboard/[tenantId]/graphs/edges/page';
import { renderWithRedux } from '../store/utils';
import { createMockInitialState } from '../store/mockStore';
import { sdk, setTenant } from '@/lib/sdk/litegraph.service';
import {
  getMockEnumerateQueryData,
  mockEdgeData,
  mockGraphData,
  mockNodeData,
  mockTenantGUID,
} from './mockData';

// Render column titles and only the Relevance cells, so the test sees exactly which
// columns the page passes to the table and how the TextScore value is formatted.
jest.mock('@/components/base/table/Table', () => ({
  __esModule: true,
  default: ({ columns, dataSource }: any) => (
    <table>
      <thead>
        <tr>
          {(columns || []).map((column: any) => (
            <th key={column.key}>{column.title}</th>
          ))}
        </tr>
      </thead>
      <tbody>
        {(dataSource || []).map((record: any, index: number) => (
          <tr key={index}>
            {(columns || [])
              .filter((column: any) => column.dataIndex === 'TextScore')
              .map((column: any) => (
                <td key={column.key}>{column.render(record.TextScore, record)}</td>
              ))}
          </tr>
        ))}
      </tbody>
    </table>
  ),
}));

jest.mock('react-hot-toast', () => ({
  success: jest.fn(),
  error: jest.fn(),
}));

const withScoredResults = async (
  enumerateMock: jest.Mock,
  objects: any[],
  run: () => Promise<void>
) => {
  const defaultImpl = enumerateMock.getMockImplementation() as (...args: any[]) => any;
  const scored = objects.map((object, index) => ({
    ...object,
    TextScore: index === 0 ? 0.84213 : 0.5,
  }));
  enumerateMock.mockImplementation((...args: any[]) => {
    const request = args[args.length - 1];
    return request?.DataQuery
      ? Promise.resolve(getMockEnumerateQueryData(scored))
      : defaultImpl(...args);
  });
  try {
    await run();
  } finally {
    enumerateMock.mockImplementation(defaultImpl);
  }
};

const searchByText = async (text: string) => {
  fireEvent.click(await screen.findByRole('img', { name: 'search' }));
  const input = await screen.findByTestId('search-data-query-input');
  fireEvent.change(input, { target: { value: text } });
  const searchButtons = screen.getAllByRole('button', { name: /^search$/i });
  fireEvent.click(searchButtons[searchButtons.length - 1]);
};

describe('Relevance ordering and TextScore column', () => {
  beforeEach(() => setTenant(mockTenantGUID));
  afterEach(() => jest.clearAllMocks());

  const cases = [
    {
      name: 'graphs',
      Page: GraphPage,
      enumerateMock: () => sdk.Graph.enumerateAndSearch as unknown as jest.Mock,
      objects: mockGraphData,
    },
    {
      name: 'nodes',
      Page: NodePage,
      enumerateMock: () => sdk.Node.enumerateAndSearch as unknown as jest.Mock,
      objects: mockNodeData,
    },
    {
      name: 'edges',
      Page: EdgePage,
      enumerateMock: () => sdk.Edge.enumerateAndSearch as unknown as jest.Mock,
      objects: mockEdgeData,
    },
  ];

  it.each(cases)(
    '$name: a text search sends Relevance ordering and shows the score column',
    async ({ Page, enumerateMock, objects }) => {
      const mock = enumerateMock();
      await withScoredResults(mock, objects, async () => {
        renderWithRedux(<Page />, createMockInitialState(), true);
        await waitFor(() => expect(mock).toHaveBeenCalled());
        expect(screen.queryByText('Relevance')).not.toBeInTheDocument();
        expect(screen.queryByText('0.842')).not.toBeInTheDocument();

        await searchByText('alpha');

        await waitFor(() => {
          const lastRequest = mock.mock.calls[mock.mock.calls.length - 1];
          expect(lastRequest[lastRequest.length - 1]).toEqual(
            expect.objectContaining({ DataQuery: 'alpha', Ordering: 'Relevance' })
          );
        });
        expect(await screen.findByText('Relevance')).toBeInTheDocument();
        expect(screen.getByText('0.842')).toBeInTheDocument();
        expect(screen.getByText('(by relevance)')).toBeInTheDocument();
      });
    },
    8000
  );
});
