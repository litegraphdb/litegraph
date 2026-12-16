'use client';
import React, { useEffect, useMemo, useState } from 'react';
import Link from 'next/link';
import { Card, Statistic } from 'antd';
import {
  ApartmentOutlined,
  ApiOutlined,
  BranchesOutlined,
  CloudServerOutlined,
  CommentOutlined,
  DeploymentUnitOutlined,
  FunctionOutlined,
  HistoryOutlined,
  KeyOutlined,
  NodeIndexOutlined,
  RightOutlined,
  ShareAltOutlined,
  TagOutlined,
  TagsOutlined,
  TeamOutlined,
} from '@ant-design/icons';
import { useTranslations } from 'next-intl';
import LitegraphText from '@/components/base/typograpghy/Text';
import LitegraphTooltip from '@/components/base/tooltip/Tooltip';
import { useAppSelector } from '@/lib/store/hooks';
import { RootState } from '@/lib/store/store';
import { useAppDynamicNavigation } from '@/hooks/hooks';
import { usePrincipal } from '@/hooks/permissionHooks';
import { CapabilityResource, can } from '@/lib/authz/capabilities';
import { paths } from '@/constants/constant';
import { getRequestHistorySummary } from '@/lib/sdk/requestHistory';
import {
  useEnumerateAndSearchEdgeQuery,
  useEnumerateAndSearchLabelQuery,
  useEnumerateAndSearchNodeQuery,
  useEnumerateAndSearchTagQuery,
  useEnumerateAndSearchVectorQuery,
  useEnumerateCredentialQuery,
  useEnumerateUserQuery,
  useGetAllGraphsQuery,
  useListChatThreadsQuery,
} from '@/lib/store/slice/slice';
import styles from './homeOverview.module.scss';

const COUNT_REQUEST = { MaxResults: 1 } as any;

/** How many KPI and shortcut cards the overview shows: two rows of four each. */
const CARD_COUNT = 8;

const DAY_MS = 24 * 60 * 60 * 1000;

interface KpiDefinition {
  key: string;
  resource: CapabilityResource;
  icon: React.ReactNode;
  label: string;
  scope: string;
  tooltip: string;
  value?: number;
  loading?: boolean;
}

interface CtaDefinition {
  key: string;
  resource: CapabilityResource;
  href: string;
  icon: React.ReactNode;
  title: string;
  description: string;
}

/** One KPI: an icon tile, the metric's name and scope, and the count. */
const KpiCard = ({ kpi }: { kpi: KpiDefinition }) => (
  <LitegraphTooltip title={kpi.tooltip}>
    <Card className={styles.card} data-testid="home-kpi" data-kpi={kpi.key}>
      <div className={styles.cardRow}>
        <span className={styles.iconTile} aria-hidden="true">
          {kpi.icon}
        </span>
        <div className={styles.cardText}>
          <LitegraphText type="secondary" className={styles.kpiLabel}>
            {kpi.label}
          </LitegraphText>
          <LitegraphText type="secondary" className={styles.kpiScope}>
            {kpi.scope}
          </LitegraphText>
          <Statistic value={kpi.value ?? '–'} loading={kpi.loading} className={styles.kpiValue} />
        </div>
      </div>
    </Card>
  </LitegraphTooltip>
);

/** One shortcut card: an icon tile, a title and description, and a chevron. */
const CtaCard = ({ cta }: { cta: CtaDefinition }) => (
  <Link href={cta.href} className={styles.ctaLink} data-cta={cta.key}>
    <Card hoverable className={styles.card} data-testid="home-cta">
      <div className={styles.cardRow}>
        <span className={styles.iconTile} aria-hidden="true">
          {cta.icon}
        </span>
        <div className={styles.cardText}>
          <LitegraphText weight={600} className={styles.ctaTitle}>
            {cta.title}
          </LitegraphText>
          <LitegraphText type="secondary" className={styles.ctaDescription}>
            {cta.description}
          </LitegraphText>
        </div>
        <RightOutlined className={styles.chevron} aria-hidden="true" />
      </div>
    </Card>
  </Link>
);

/** Requests to the server in the last 24 hours for the tenant, from the request history summary. */
const useRecentRequestCount = (tenantGuid: string | undefined, enabled: boolean) => {
  const [state, setState] = useState<{ value?: number; loading: boolean }>({ loading: enabled });
  useEffect(() => {
    if (!enabled) {
      setState({ loading: false });
      return undefined;
    }
    let cancelled = false;
    const end = new Date();
    setState({ loading: true });
    getRequestHistorySummary({
      interval: 'hour',
      startUtc: new Date(end.getTime() - DAY_MS).toISOString(),
      endUtc: end.toISOString(),
      tenantGuid,
    })
      .then((summary) => {
        if (!cancelled) setState({ value: summary?.TotalRequests, loading: false });
      })
      .catch(() => {
        // Request history can be disabled on the server; the card then shows a dash.
        if (!cancelled) setState({ loading: false });
      });
    return () => {
      cancelled = true;
    };
  }, [tenantGuid, enabled]);
  return state;
};

/**
 * The Home page overview: two rows of four counters (graph contents, tenant metadata, people and traffic) and two
 * rows of four shortcuts to the common workflows. Cards the principal may not open are left out and the next
 * candidates take their place. Counts use the enumerate endpoints with a page size of one, so only totals load.
 */
const HomeOverview = () => {
  const t = useTranslations('home.overview');
  const { serializePath } = useAppDynamicNavigation();
  const principal = usePrincipal();
  const selectedGraph = useAppSelector((state: RootState) => state.liteGraph.selectedGraph);
  const tenant = useAppSelector((state: RootState) => state.liteGraph.tenant);
  const tenantGuid = (tenant as { GUID?: string } | null | undefined)?.GUID;
  const graphScopeReady = Boolean(selectedGraph);
  const allowed = (resource: CapabilityResource) => can(principal, 'view', resource);
  // Tenant-wide user and credential counts: a regular user may only see their own record, so only admins count them.
  const isAdmin = principal.isSystemAdmin || principal.isBreakGlass || principal.isTenantAdmin;

  const { data: graphsList, isFetching: graphsFetching } = useGetAllGraphsQuery();
  const { data: nodes, isFetching: nodesFetching } = useEnumerateAndSearchNodeQuery(
    { graphId: selectedGraph, request: COUNT_REQUEST },
    { skip: !graphScopeReady }
  );
  const { data: edges, isFetching: edgesFetching } = useEnumerateAndSearchEdgeQuery(
    { graphId: selectedGraph, request: COUNT_REQUEST },
    { skip: !graphScopeReady }
  );
  const { data: labels, isFetching: labelsFetching } =
    useEnumerateAndSearchLabelQuery(COUNT_REQUEST);
  const { data: tags, isFetching: tagsFetching } = useEnumerateAndSearchTagQuery(COUNT_REQUEST);
  const { data: vectors, isFetching: vectorsFetching } =
    useEnumerateAndSearchVectorQuery(COUNT_REQUEST);
  const canViewUsers = isAdmin && allowed('users');
  const { data: users, isFetching: usersFetching } = useEnumerateUserQuery(COUNT_REQUEST, {
    skip: !canViewUsers,
  });
  const canViewCredentials = isAdmin && allowed('credentials');
  const { data: credentials, isFetching: credentialsFetching } = useEnumerateCredentialQuery(
    COUNT_REQUEST,
    { skip: !canViewCredentials || canViewUsers }
  );
  const requests = useRecentRequestCount(tenantGuid, allowed('requests'));
  // Only needed when users or request history are hidden from the principal.
  const needChatCount = !canViewUsers || !allowed('requests');
  const { data: chatThreads, isFetching: chatFetching } = useListChatThreadsQuery(
    { tenantGuid: tenantGuid || '' },
    { skip: !tenantGuid || !needChatCount }
  );

  const inGraph = t('kpis.inSelectedGraph');
  const inTenant = t('kpis.inTenant');
  const graphTooltip = t('kpis.graphScopeTooltip');
  const tenantTooltip = t('kpis.tenantScopeTooltip');

  const candidateKpis: KpiDefinition[] = [
    {
      key: 'graphs',
      resource: 'graphs',
      icon: <DeploymentUnitOutlined />,
      label: t('kpis.graphs'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: graphsList?.TotalRecords,
      loading: graphsFetching,
    },
    {
      key: 'nodes',
      resource: 'nodes',
      icon: <NodeIndexOutlined />,
      label: t('kpis.nodes'),
      scope: inGraph,
      tooltip: graphTooltip,
      value: nodes?.TotalRecords,
      loading: nodesFetching,
    },
    {
      key: 'edges',
      resource: 'edges',
      icon: <ShareAltOutlined />,
      label: t('kpis.edges'),
      scope: inGraph,
      tooltip: graphTooltip,
      value: edges?.TotalRecords,
      loading: edgesFetching,
    },
    {
      key: 'vectors',
      resource: 'vectors',
      icon: <BranchesOutlined />,
      label: t('kpis.vectors'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: vectors?.TotalRecords,
      loading: vectorsFetching,
    },
    {
      key: 'labels',
      resource: 'labels',
      icon: <TagOutlined />,
      label: t('kpis.labels'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: labels?.TotalRecords,
      loading: labelsFetching,
    },
    {
      key: 'tags',
      resource: 'tags',
      icon: <TagsOutlined />,
      label: t('kpis.tags'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: tags?.TotalRecords,
      loading: tagsFetching,
    },
    {
      key: 'users',
      resource: 'users',
      icon: <TeamOutlined />,
      label: t('kpis.users'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: users?.TotalRecords,
      loading: usersFetching,
    },
    {
      key: 'requests',
      resource: 'requests',
      icon: <HistoryOutlined />,
      label: t('kpis.requests'),
      scope: t('kpis.last24h'),
      tooltip: t('kpis.requestsTooltip'),
      value: requests.value,
      loading: requests.loading,
    },
    {
      key: 'credentials',
      resource: 'credentials',
      icon: <KeyOutlined />,
      label: t('kpis.credentials'),
      scope: inTenant,
      tooltip: tenantTooltip,
      value: credentials?.TotalRecords,
      loading: credentialsFetching,
    },
    {
      key: 'chatThreads',
      resource: 'aiChat',
      icon: <CommentOutlined />,
      label: t('kpis.chatThreads'),
      scope: t('kpis.yours'),
      tooltip: t('kpis.chatThreadsTooltip'),
      value: chatThreads?.TotalRecords ?? chatThreads?.Objects?.length,
      loading: chatFetching,
    },
  ];
  const kpiVisible: Record<string, boolean> = {
    users: canViewUsers,
    credentials: canViewCredentials,
  };
  const kpis = candidateKpis
    .filter((kpi) => kpiVisible[kpi.key] ?? allowed(kpi.resource))
    .slice(0, CARD_COUNT);

  const ctas = useMemo(() => {
    const candidates: CtaDefinition[] = [
      {
        key: 'graphs',
        resource: 'graphs',
        href: serializePath(paths.graphs),
        icon: <DeploymentUnitOutlined />,
        title: t('cta.browseGraphs'),
        description: t('cta.browseGraphsDesc'),
      },
      {
        key: 'nodes',
        resource: 'nodes',
        href: serializePath(paths.nodes),
        icon: <NodeIndexOutlined />,
        title: t('cta.browseNodes'),
        description: t('cta.browseNodesDesc'),
      },
      {
        key: 'edges',
        resource: 'edges',
        href: serializePath(paths.edges),
        icon: <ShareAltOutlined />,
        title: t('cta.browseEdges'),
        description: t('cta.browseEdgesDesc'),
      },
      {
        key: 'labels',
        resource: 'labels',
        href: serializePath(paths.labels),
        icon: <TagsOutlined />,
        title: t('cta.labelsTags'),
        description: t('cta.labelsTagsDesc'),
      },
      {
        key: 'vectors',
        resource: 'vectors',
        href: serializePath(paths.vectors),
        icon: <BranchesOutlined />,
        title: t('cta.vectorSearch'),
        description: t('cta.vectorSearchDesc'),
      },
      {
        key: 'chat',
        resource: 'aiChat',
        href: serializePath(paths.aiChat),
        icon: <CommentOutlined />,
        title: t('cta.chat'),
        description: t('cta.chatDesc'),
      },
      {
        key: 'requests',
        resource: 'requests',
        href: serializePath(paths.requestHistory),
        icon: <HistoryOutlined />,
        title: t('cta.requestHistory'),
        description: t('cta.requestHistoryDesc'),
      },
      {
        key: 'apiExplorer',
        resource: 'apiExplorer',
        href: serializePath(paths.apiExplorer),
        icon: <ApiOutlined />,
        title: t('cta.apiExplorer'),
        description: t('cta.apiExplorerDesc'),
      },
      {
        key: 'algorithms',
        resource: 'graphs',
        href: serializePath(paths.algorithms),
        icon: <FunctionOutlined />,
        title: t('cta.algorithms'),
        description: t('cta.algorithmsDesc'),
      },
      {
        key: 'users',
        resource: 'users',
        href: serializePath(paths.users),
        icon: <ApartmentOutlined />,
        title: t('cta.users'),
        description: t('cta.usersDesc'),
      },
      {
        key: 'backups',
        resource: 'backups',
        href: serializePath(paths.backups),
        icon: <CloudServerOutlined />,
        title: t('cta.backups'),
        description: t('cta.backupsDesc'),
      },
    ];
    return candidates.filter((cta) => can(principal, 'view', cta.resource)).slice(0, CARD_COUNT);
  }, [serializePath, t, principal]);

  return (
    <div className={styles.overview} data-testid="home-overview">
      <section className={styles.section}>
        <LitegraphText weight={600} fontSize={16} className={styles.heading}>
          {t('kpis.heading')}
        </LitegraphText>
        <div className={styles.grid}>
          {kpis.map((kpi) => (
            <KpiCard key={kpi.key} kpi={kpi} />
          ))}
        </div>
      </section>
      <section className={styles.section}>
        <LitegraphText weight={600} fontSize={16} className={styles.heading}>
          {t('cta.heading')}
        </LitegraphText>
        <div className={styles.grid}>
          {ctas.map((cta) => (
            <CtaCard key={cta.key} cta={cta} />
          ))}
        </div>
      </section>
    </div>
  );
};

export default HomeOverview;
