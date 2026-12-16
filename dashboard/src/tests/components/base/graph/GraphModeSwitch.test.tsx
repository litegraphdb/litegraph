import '@testing-library/jest-dom';
import React from 'react';
import { act, fireEvent, render, renderHook, screen, waitFor } from '@testing-library/react';
import GraphModeSwitch from '@/components/base/graph/GraphModeSwitch';
import {
  defaultGraphMode,
  graphModeStorageKey,
  isCanvasMode,
  isFullGraphDisabled,
  useGraphMode,
} from '@/hooks/useGraphMode';

jest.mock('@/lib/sdk/litegraph.service', () => ({
  sdk: { Graph: { readStatistic: jest.fn() } },
}));

const fullOption = () =>
  screen.getByTestId('graph-mode-full').closest('.ant-segmented-item') as HTMLElement;

describe('GraphModeSwitch', () => {
  it('disables Full graph above the cap and explains why in a tooltip', async () => {
    const onChange = jest.fn();
    render(<GraphModeSwitch mode="explore" onChange={onChange} nodeCount={1234} maxNodes={500} />);

    expect(fullOption()).toHaveClass('ant-segmented-item-disabled');
    fireEvent.click(screen.getByTestId('graph-mode-full'));
    expect(onChange).not.toHaveBeenCalled();

    fireEvent.mouseEnter(screen.getByTestId('graph-mode-full'));
    await waitFor(() =>
      expect(
        screen.getByText(
          'This graph has 1234 nodes; full view supports up to 500. Use Explore or Search.'
        )
      ).toBeInTheDocument()
    );
  });

  it('enables Full graph within the cap and reports a mode change', () => {
    const onChange = jest.fn();
    render(<GraphModeSwitch mode="full" onChange={onChange} nodeCount={500} maxNodes={500} />);

    expect(fullOption()).not.toHaveClass('ant-segmented-item-disabled');
    fireEvent.click(screen.getByTestId('graph-mode-search'));
    expect(onChange).toHaveBeenCalledWith('search');
  });

  it('offers Overview first, with its tooltip, and reports choosing it', async () => {
    const onChange = jest.fn();
    render(<GraphModeSwitch mode="full" onChange={onChange} nodeCount={10} maxNodes={500} />);

    const labels = Array.from(
      screen.getByTestId('graph-mode-switch').querySelectorAll('[data-testid^="graph-mode-"]')
    ).map((element) => (element as HTMLElement).getAttribute('data-testid'));
    expect(labels).toEqual([
      'graph-mode-overview',
      'graph-mode-full',
      'graph-mode-explore',
      'graph-mode-search',
    ]);

    fireEvent.click(screen.getByTestId('graph-mode-overview'));
    expect(onChange).toHaveBeenCalledWith('overview');

    fireEvent.mouseEnter(screen.getByTestId('graph-mode-overview'));
    await waitFor(() =>
      expect(screen.getByText('Graph statistics and common tasks')).toBeInTheDocument()
    );
  });

  it('is shown but disabled while the node count loads', () => {
    render(
      <GraphModeSwitch mode={null} onChange={jest.fn()} nodeCount={null} maxNodes={500} loading />
    );
    expect(screen.getByTestId('graph-mode-switch')).toHaveClass('ant-segmented-disabled');
  });
});

describe('graph mode selection', () => {
  beforeEach(() => {
    window.sessionStorage.clear();
  });

  it('defaults to Full graph within the cap and Explore above it', () => {
    expect(defaultGraphMode(10, 500)).toBe('full');
    expect(defaultGraphMode(500, 500)).toBe('full');
    expect(defaultGraphMode(501, 500)).toBe('explore');
    expect(defaultGraphMode(null, 500)).toBe('full');
    expect(isFullGraphDisabled(501, 500)).toBe(true);
    expect(isFullGraphDisabled(null, 500)).toBe(false);
  });

  it('picks the default from the node count and never lands on a disabled mode', async () => {
    window.sessionStorage.setItem(graphModeStorageKey('big'), 'full');
    const counts: Record<string, number> = { small: 20, big: 5000 };
    const { result, rerender } = renderHook(
      ({ graph }: { graph: string }) => useGraphMode(graph, async (g) => counts[g], 500),
      { initialProps: { graph: 'small' } }
    );

    expect(result.current.mode).toBeNull();
    await waitFor(() => expect(result.current.mode).toBe('full'));
    expect(result.current.fullGraphDisabled).toBe(false);

    rerender({ graph: 'big' });
    await waitFor(() => expect(result.current.mode).toBe('explore'));
    expect(result.current.fullGraphDisabled).toBe(true);
    expect(result.current.nodeCount).toBe(5000);

    act(() => result.current.setMode('full'));
    expect(result.current.mode).toBe('explore');
  });

  it('remembers the chosen mode per graph for the session', async () => {
    const { result, rerender } = renderHook(
      ({ graph }: { graph: string }) => useGraphMode(graph, async () => 10, 500),
      { initialProps: { graph: 'one' } }
    );
    await waitFor(() => expect(result.current.mode).toBe('full'));

    act(() => result.current.setMode('search'));
    expect(window.sessionStorage.getItem(graphModeStorageKey('one'))).toBe('search');

    rerender({ graph: 'two' });
    await waitFor(() => expect(result.current.mode).toBe('full'));

    rerender({ graph: 'one' });
    await waitFor(() => expect(result.current.mode).toBe('search'));

    // Overview is remembered like the canvas modes.
    act(() => result.current.setMode('overview'));
    expect(window.sessionStorage.getItem(graphModeStorageKey('one'))).toBe('overview');
    rerender({ graph: 'two' });
    await waitFor(() => expect(result.current.mode).toBe('full'));
    rerender({ graph: 'one' });
    await waitFor(() => expect(result.current.mode).toBe('overview'));
  });

  it('counts only the canvas modes as canvas modes', () => {
    expect(isCanvasMode('overview')).toBe(false);
    expect(isCanvasMode(null)).toBe(false);
    expect(isCanvasMode('full')).toBe(true);
    expect(isCanvasMode('explore')).toBe(true);
    expect(isCanvasMode('search')).toBe(true);
  });

  it('treats an unreadable node count as unknown and keeps Full graph available', async () => {
    const { result } = renderHook(() =>
      useGraphMode('g', async () => Promise.reject(new Error('offline')), 500)
    );
    await waitFor(() => expect(result.current.mode).toBe('full'));
    expect(result.current.nodeCount).toBeNull();
  });
});
