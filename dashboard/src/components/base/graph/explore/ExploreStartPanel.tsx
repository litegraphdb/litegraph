'use client';
import { useEffect, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { Input, InputRef, Spin, Tag } from 'antd';
import { Node } from 'litegraphdb/dist/types/types';
import LitegraphButton from '../../button/Button';
import LitegraphFlex from '../../flex/Flex';
import LitegraphText from '../../typograpghy/Text';
import { useSearchNodesMutation } from '@/lib/store/slice/slice';
import { ConnectedNode, nodeDegree, readMostConnectedNodes } from '@/lib/sdk/graphExplorer';
import FallBack, { FallBackEnums } from '../../fallback/FallBack';
import styles from './explore.module.scss';

/** How long typing pauses before the name search runs (ms). */
export const EXPLORE_SEARCH_DEBOUNCE_MS = 300;
/** How many most-connected suggestions the panel lists. */
export const EXPLORE_SUGGESTION_COUNT = 8;
/** How many name matches the panel lists. */
export const EXPLORE_RESULT_COUNT = 10;

interface ExploreStartPanelProps {
  graphGuid: string;
  tenantGuid: string;
  /** Called with the picked node; the canvas seeds it and expands it once. */
  onPick: (node: Node) => void;
  /** False inside a modal: no card frame around the panel. Default true. */
  framed?: boolean;
  /** Disables picking while the canvas is busy. */
  disabled?: boolean;
}

/**
 * The Explore start state: a debounced node name search and a list of the graph's most connected nodes, so the
 * first useful click needs no typing.
 */
const ExploreStartPanel = ({
  graphGuid,
  tenantGuid,
  onPick,
  disabled = false,
  framed = true,
}: ExploreStartPanelProps) => {
  const t = useTranslations('graphViewer.explore');
  const [searchNodes, { isLoading: isSearching }] = useSearchNodesMutation();
  const [query, setQuery] = useState('');
  // Answers are stored with what they answer, so a stale one (another graph, an older query) is never shown.
  const [found, setFound] = useState<{ term: string; nodes: Node[] } | null>(null);
  const [loaded, setLoaded] = useState<{
    key: string;
    nodes: ConnectedNode[];
    failed: boolean;
  } | null>(null);
  const searchSeq = useRef(0);
  const focusRef = useRef<InputRef>(null);

  // Focus the first field without scrolling the page to it (autoFocus would scroll when the panel is below the fold).
  useEffect(() => {
    focusRef.current?.focus({ preventScroll: true });
  }, []);
  const suggestionsKey = `${tenantGuid}/${graphGuid}`;

  useEffect(() => {
    if (!graphGuid || !tenantGuid) return undefined;
    let cancelled = false;
    readMostConnectedNodes(tenantGuid, graphGuid, EXPLORE_SUGGESTION_COUNT).then(
      (nodes) => {
        if (!cancelled) setLoaded({ key: suggestionsKey, nodes, failed: false });
      },
      () => {
        if (!cancelled) setLoaded({ key: suggestionsKey, nodes: [], failed: true });
      }
    );
    return () => {
      cancelled = true;
    };
  }, [graphGuid, tenantGuid]);

  const term = query.trim();
  useEffect(() => {
    if (!term) return undefined;
    const seq = ++searchSeq.current;
    const timer = setTimeout(async () => {
      const response = await searchNodes({
        GraphGUID: graphGuid,
        Name: term,
        Ordering: 'CreatedDescending',
      });
      if (seq !== searchSeq.current) return;
      const nodes = 'data' in response ? response.data?.Nodes || [] : [];
      setFound({ term, nodes: nodes.slice(0, EXPLORE_RESULT_COUNT) });
    }, EXPLORE_SEARCH_DEBOUNCE_MS);
    return () => clearTimeout(timer);
  }, [term, graphGuid]);

  // While a new search runs, the previous matches stay listed instead of flickering away.
  const results = term && found ? found.nodes : null;
  const current = loaded?.key === suggestionsKey ? loaded : null;
  const suggestions = current ? current.nodes : null;
  const suggestionsError = !!current?.failed;

  const renderNodeButton = (node: Node, degree: number | null, testId: string) => (
    <LitegraphButton
      key={node.GUID}
      type="text"
      block
      className={styles.pickButton}
      disabled={disabled}
      onClick={() => onPick(node)}
      data-testid={testId}
      aria-label={t('start.pickAria', { name: node.Name || node.GUID })}
    >
      <span className={styles.pickName}>{node.Name || node.GUID}</span>
      <span className={styles.pickMeta}>
        {(node.Labels || []).slice(0, 2).map((label) => (
          <Tag key={label} bordered={false}>
            {label}
          </Tag>
        ))}
        {degree !== null && (
          <LitegraphText type="secondary" fontSize={12}>
            {t('start.degree', { count: degree })}
          </LitegraphText>
        )}
      </span>
    </LitegraphButton>
  );

  return (
    <div
      className={framed ? styles.startPanel : `${styles.startPanel} ${styles.unframed}`}
      data-testid="explore-start"
    >
      <LitegraphFlex vertical gap={16}>
        {/* In a modal the modal's title names the panel; the help line stays. */}
        <LitegraphFlex vertical gap={4}>
          {framed && (
            <LitegraphText weight={600} fontSize={16}>
              {t('start.title')}
            </LitegraphText>
          )}
          <LitegraphText type="secondary">{t('start.help')}</LitegraphText>
        </LitegraphFlex>
        <Input.Search
          allowClear
          ref={focusRef}
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          onSearch={(value) => setQuery(value)}
          placeholder={t('start.searchPlaceholder')}
          aria-label={t('start.searchPlaceholder')}
          loading={isSearching}
          data-testid="explore-start-search"
        />
        {results !== null && (
          <LitegraphFlex vertical gap={2} data-testid="explore-start-results">
            {results.length === 0 && !isSearching ? (
              <div className={styles.panelEmpty}>
                <FallBack type={FallBackEnums.EMPTY} textProps={{ type: 'secondary' }}>
                  {t('start.noMatches')}
                </FallBack>
              </div>
            ) : (
              results.map((node) => renderNodeButton(node, null, 'explore-start-result'))
            )}
          </LitegraphFlex>
        )}
        <LitegraphFlex vertical gap={2}>
          <LitegraphText weight={600}>{t('start.suggestionsTitle')}</LitegraphText>
          {suggestions === null ? (
            <Spin size="small" />
          ) : suggestionsError ? (
            <LitegraphText type="secondary">{t('start.suggestionsFailed')}</LitegraphText>
          ) : suggestions.length === 0 ? (
            <LitegraphText type="secondary">{t('start.noSuggestions')}</LitegraphText>
          ) : (
            suggestions.map((node) =>
              renderNodeButton(node, nodeDegree(node), 'explore-start-suggestion')
            )
          )}
        </LitegraphFlex>
      </LitegraphFlex>
    </div>
  );
};

export default ExploreStartPanel;
