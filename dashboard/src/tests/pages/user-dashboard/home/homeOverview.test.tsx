import '@testing-library/jest-dom';
import React from 'react';
import { screen, waitFor } from '@testing-library/react';
import HomeOverview from '@/page/user-dashboard/home/HomeOverview';
import { createMockInitialState } from '@/tests/store/mockStore';
import { renderWithRedux } from '@/tests/store/utils';

const mockPrincipal = {
  isSystemAdmin: true,
  isTenantAdmin: true,
  isBreakGlass: false,
  userGuid: 'user-1',
  tenantGuid: 'tenant-1',
};
jest.mock('@/hooks/permissionHooks', () => ({ usePrincipal: () => mockPrincipal }));

const count = (total: number) => ({ data: { TotalRecords: total }, isFetching: false });
jest.mock('@/lib/store/slice/slice', () => ({
  useGetAllGraphsQuery: () => count(3),
  useEnumerateAndSearchNodeQuery: () => count(80),
  useEnumerateAndSearchEdgeQuery: () => count(160),
  useEnumerateAndSearchLabelQuery: () => count(12),
  useEnumerateAndSearchTagQuery: () => count(34),
  useEnumerateAndSearchVectorQuery: () => count(5),
  useEnumerateUserQuery: () => count(7),
  useEnumerateCredentialQuery: () => count(2),
  useListChatThreadsQuery: () => count(4),
}));

const mockSummary = jest.fn();
jest.mock('@/lib/sdk/requestHistory', () => ({
  getRequestHistorySummary: (...args: unknown[]) => mockSummary(...args),
}));

const kpiKeys = () =>
  screen.getAllByTestId('home-kpi').map((card: HTMLElement) => card.getAttribute('data-kpi'));
const ctaKeys = () =>
  screen
    .getAllByTestId('home-cta')
    .map((card: HTMLElement) => card.closest('a')?.getAttribute('data-cta'));

describe('HomeOverview', () => {
  beforeEach(() => {
    mockSummary.mockReset();
    mockSummary.mockResolvedValue({ TotalRequests: 575 });
    mockPrincipal.isSystemAdmin = true;
    mockPrincipal.isTenantAdmin = true;
  });

  it('shows two rows of four counters and two rows of four shortcuts, with their scope', async () => {
    renderWithRedux(<HomeOverview />, createMockInitialState());

    expect(kpiKeys()).toEqual([
      'graphs',
      'nodes',
      'edges',
      'vectors',
      'labels',
      'tags',
      'users',
      'requests',
    ]);
    expect(ctaKeys()).toEqual([
      'graphs',
      'nodes',
      'edges',
      'labels',
      'vectors',
      'chat',
      'requests',
      'apiExplorer',
    ]);
    expect(screen.getAllByText('in selected graph')).toHaveLength(2);
    expect(screen.getByText('last 24 hours')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText('575')).toBeInTheDocument());
    expect(mockSummary).toHaveBeenCalledWith(expect.objectContaining({ interval: 'hour' }));
  });

  it('replaces cards the principal may not open with the next ones', () => {
    mockPrincipal.isSystemAdmin = false;
    mockPrincipal.isTenantAdmin = false;
    renderWithRedux(<HomeOverview />, createMockInitialState());

    // A regular user cannot list the tenant's users or credentials: chat conversations take the eighth counter.
    expect(kpiKeys()).toHaveLength(8);
    expect(kpiKeys()).not.toContain('users');
    expect(kpiKeys()).toContain('chatThreads');
    expect(ctaKeys()).toHaveLength(8);
    expect(ctaKeys()).not.toContain('backups');
  });

  it('shows a dash when request history is unavailable', async () => {
    mockSummary.mockRejectedValue(new Error('HTTP 404'));
    renderWithRedux(<HomeOverview />, createMockInitialState());
    await waitFor(() =>
      expect(
        screen
          .getAllByTestId('home-kpi')
          .find((card: HTMLElement) => card.getAttribute('data-kpi') === 'requests')
      ).toHaveTextContent('–')
    );
  });
});
