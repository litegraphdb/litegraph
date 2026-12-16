'use client';
import { useEffect, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { Alert, Checkbox, Form, InputNumber, InputRef } from 'antd';
import LitegraphFormItem from '../../form/FormItem';
import LitegraphInput from '../../input/Input';
import LitegraphSelect from '../../select/Select';
import FallBack, { FallBackEnums } from '../../fallback/FallBack';
import { SearchOutlined } from '@ant-design/icons';
import LitegraphButton from '../../button/Button';
import LitegraphFlex from '../../flex/Flex';
import LitegraphText from '../../typograpghy/Text';
import {
  CanvasNodeSearchResult,
  GraphExplorerRequestError,
  searchCanvasNodes,
} from '@/lib/sdk/graphExplorer';
import { SearchFormValues, buildSearchRequest, emptySearchForm } from './searchForm';
import styles from './explore.module.scss';

interface SearchStartPanelProps {
  graphGuid: string;
  tenantGuid: string;
  /** Most results the form allows (the canvas cap). */
  maxNodes: number;
  /** Called with the search result; the canvas seeds the nodes. */
  onResults: (result: CanvasNodeSearchResult, includeNeighbors: boolean) => Promise<void> | void;
  /** False inside a modal: no card frame around the panel. Default true. */
  framed?: boolean;
  /** Disables Run while the canvas is busy. */
  disabled?: boolean;
}

/**
 * The Search start state: name contains, labels, tag key=value pairs, a full-text data query, whether to include
 * direct neighbors, and how many results to seed. Server validation messages (an invalid data query) are shown
 * inline.
 */
const SearchStartPanel = ({
  graphGuid,
  tenantGuid,
  maxNodes,
  onResults,
  disabled = false,
  framed = true,
}: SearchStartPanelProps) => {
  const t = useTranslations('graphViewer.explore.search');
  const focusRef = useRef<InputRef>(null);

  // Focus the first field without scrolling the page to it (autoFocus would scroll when the panel is below the fold).
  useEffect(() => {
    focusRef.current?.focus({ preventScroll: true });
  }, []);
  const [values, setValues] = useState<SearchFormValues>(() => ({
    ...emptySearchForm(),
    maxResults: Math.min(emptySearchForm().maxResults, maxNodes),
  }));
  const [running, setRunning] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const update = (patch: Partial<SearchFormValues>) => {
    setValues((current) => ({ ...current, ...patch }));
    setError(null);
    setMessage(null);
  };

  const built = buildSearchRequest(values, maxNodes);

  const run = async () => {
    if (!built.request) {
      setError(
        built.invalidTags.length > 0
          ? t('invalidTags', { tags: built.invalidTags.join(', ') })
          : t('needCriterion')
      );
      return;
    }
    setRunning(true);
    setError(null);
    setMessage(null);
    try {
      const result = await searchCanvasNodes(tenantGuid, graphGuid, built.request);
      if (result.nodes.length === 0) {
        setMessage(t('noResults'));
        return;
      }
      await onResults(result, values.includeNeighbors);
    } catch (err) {
      const status = err instanceof GraphExplorerRequestError ? err.status : 0;
      const text = err instanceof Error && err.message ? err.message : '';
      setError(status === 400 && text ? t('badRequest', { message: text }) : text || t('failed'));
    } finally {
      setRunning(false);
    }
  };

  return (
    <div
      className={`${styles.startPanel} ${styles.wide}${framed ? '' : ` ${styles.unframed}`}`}
      data-testid="search-start"
    >
      <Form layout="vertical" requiredMark={false} onFinish={run}>
        {/* In a modal the modal's title names the panel; the help line stays. */}
        <div className={styles.panelHeading}>
          <LitegraphFlex vertical gap={4}>
            {framed && (
              <LitegraphText weight={600} fontSize={16}>
                {t('title')}
              </LitegraphText>
            )}
            <LitegraphText type="secondary">{t('help')}</LitegraphText>
          </LitegraphFlex>
        </div>
        <div className={styles.fieldGrid}>
          <LitegraphFormItem label={t('name')} htmlFor="search-start-name">
            <LitegraphInput
              id="search-start-name"
              ref={focusRef}
              value={values.name}
              onChange={(event) => update({ name: event.target.value })}
              placeholder={t('namePlaceholder')}
              data-testid="search-start-name"
            />
          </LitegraphFormItem>
          <LitegraphFormItem label={t('labels')}>
            <LitegraphSelect
              mode="tags"
              value={values.labels}
              onChange={(labels) => update({ labels: labels as string[] })}
              placeholder={t('labelsPlaceholder')}
              tokenSeparators={[',']}
              open={false}
              suffixIcon={null}
              aria-label={t('labels')}
              data-testid="search-start-labels"
            />
          </LitegraphFormItem>
          <LitegraphFormItem label={t('tags')}>
            <LitegraphSelect
              mode="tags"
              value={values.tags}
              onChange={(tags) => update({ tags: tags as string[] })}
              placeholder={t('tagsPlaceholder')}
              tokenSeparators={[',']}
              open={false}
              suffixIcon={null}
              aria-label={t('tags')}
              data-testid="search-start-tags"
            />
          </LitegraphFormItem>
          <LitegraphFormItem label={t('dataQuery')} htmlFor="search-start-data-query">
            <LitegraphInput
              id="search-start-data-query"
              value={values.dataQuery}
              onChange={(event) => update({ dataQuery: event.target.value })}
              placeholder={t('dataQueryPlaceholder')}
              data-testid="search-start-data-query"
            />
          </LitegraphFormItem>
        </div>
        {error && (
          <Alert
            type="error"
            showIcon
            message={error}
            className={styles.panelMessage}
            data-testid="search-start-error"
          />
        )}
        {message && (
          <div className={styles.panelEmpty} data-testid="search-start-message">
            <FallBack type={FallBackEnums.EMPTY} textProps={{ type: 'secondary' }}>
              {message}
            </FallBack>
          </div>
        )}
        <LitegraphFlex align="center" gap={16} wrap="wrap">
          <Checkbox
            checked={values.includeNeighbors}
            onChange={(event) => update({ includeNeighbors: event.target.checked })}
            data-testid="search-start-neighbors"
          >
            {t('includeNeighbors')}
          </Checkbox>
          <LitegraphFlex align="center" gap={8}>
            <LitegraphText>{t('maxResults')}</LitegraphText>
            <InputNumber
              min={1}
              max={maxNodes}
              value={values.maxResults}
              onChange={(value) =>
                update({ maxResults: typeof value === 'number' ? value : maxNodes })
              }
              aria-label={t('maxResults')}
              data-testid="search-start-max-results"
            />
          </LitegraphFlex>
          <LitegraphButton
            type="primary"
            htmlType="submit"
            icon={<SearchOutlined />}
            loading={running}
            disabled={disabled}
            className={styles.runButton}
            data-testid="search-start-run"
          >
            {t('run')}
          </LitegraphButton>
        </LitegraphFlex>
      </Form>
    </div>
  );
};

export default SearchStartPanel;
