'use client';
import { Segmented } from 'antd';
import { useTranslations } from 'next-intl';
import LitegraphTooltip from '../tooltip/Tooltip';
import { GraphViewMode } from '@/hooks/useGraphMode';

interface GraphModeSwitchProps {
  /** The current mode; null while the graph's node count loads. */
  mode: GraphViewMode | null;
  onChange: (mode: GraphViewMode) => void;
  /** The graph's node count, or null when unknown. */
  nodeCount: number | null;
  /** Most nodes the Full graph mode draws. */
  maxNodes: number;
  /** True while the node count loads: the switch is shown but disabled. */
  loading?: boolean;
}

/**
 * The home page mode switch: Overview / Full graph / Explore / Search. Full graph is disabled, with the reason and the way
 * forward in a tooltip, when the graph has more nodes than the canvas draws.
 */
const GraphModeSwitch = ({
  mode,
  onChange,
  nodeCount,
  maxNodes,
  loading = false,
}: GraphModeSwitchProps) => {
  const t = useTranslations('graphViewer.explore.modes');
  const fullDisabled = nodeCount !== null && nodeCount > maxNodes;
  const fullTooltip = fullDisabled
    ? t('fullDisabledTooltip', { count: nodeCount ?? 0, max: maxNodes })
    : t('fullTooltip');

  return (
    <Segmented<GraphViewMode>
      data-testid="graph-mode-switch"
      aria-label={t('ariaLabel')}
      size="middle"
      disabled={loading}
      value={mode ?? undefined}
      onChange={(value) => onChange(value)}
      options={[
        {
          value: 'overview',
          label: (
            <LitegraphTooltip title={t('overviewTooltip')}>
              <span data-testid="graph-mode-overview">{t('overview')}</span>
            </LitegraphTooltip>
          ),
        },
        {
          value: 'full',
          disabled: fullDisabled,
          label: (
            <LitegraphTooltip title={fullTooltip}>
              <span data-testid="graph-mode-full">{t('full')}</span>
            </LitegraphTooltip>
          ),
        },
        {
          value: 'explore',
          label: (
            <LitegraphTooltip title={t('exploreTooltip')}>
              <span data-testid="graph-mode-explore">{t('explore')}</span>
            </LitegraphTooltip>
          ),
        },
        {
          value: 'search',
          label: (
            <LitegraphTooltip title={t('searchTooltip')}>
              <span data-testid="graph-mode-search">{t('search')}</span>
            </LitegraphTooltip>
          ),
        },
      ]}
    />
  );
};

export default GraphModeSwitch;
