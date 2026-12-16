import { Node } from 'litegraphdb/dist/types/types';
import {
  CELL_WIDTH,
  PackUnit,
  buildBlockUnit,
  estimateLabelWidth,
  fitScale,
  packLevels,
  packWithLabels,
} from '@/lib/graph/packLayout';
import { parseNodeGroupedByLabel } from '@/lib/graph/parser';
import {
  DEFAULT_COLLAPSE_THRESHOLD,
  buildCollapsibleDisplayGraph,
  buildSmartDepthLayout,
} from '@/lib/graph/smartLayout';

const LANDSCAPE = { width: 1200, height: 700 };
const PORTRAIT = { width: 500, height: 900 };

const singles = (prefix: string, count: number): PackUnit[] =>
  Array.from({ length: count }, (_, index) => buildBlockUnit([{ id: `${prefix}${index}` }]));

const extent = (points: { x: number; y: number }[]) => {
  const xs = points.map((point) => point.x);
  const ys = points.map((point) => point.y);
  return {
    width: Math.max(...xs) - Math.min(...xs),
    height: Math.max(...ys) - Math.min(...ys),
  };
};

const rawNode = (id: string, label: string): Node =>
  ({ GUID: id, Name: id, Labels: [label], Tags: {} }) as unknown as Node;

describe('packLevels', () => {
  it('wraps a long level into several lines to match a landscape canvas', () => {
    const result = packLevels([singles('n', 120)], { viewport: LANDSCAPE });
    expect(result.linesPerLevel[0]).toBeGreaterThan(1);
    const aspect = result.width / result.height;
    expect(aspect).toBeGreaterThan((LANDSCAPE.width / LANDSCAPE.height) * 0.6);
    expect(aspect).toBeLessThan((LANDSCAPE.width / LANDSCAPE.height) * 1.6);
  });

  it('uses more, shorter lines for a portrait canvas', () => {
    const landscape = packLevels([singles('n', 120)], { viewport: LANDSCAPE });
    const portrait = packLevels([singles('n', 120)], { viewport: PORTRAIT });
    expect(portrait.linesPerLevel[0]).toBeGreaterThan(landscape.linesPerLevel[0]);
    expect(portrait.width / portrait.height).toBeLessThan(1);
  });

  it('keeps a short level on one line', () => {
    const result = packLevels([singles('n', 3)], { viewport: LANDSCAPE });
    expect(result.linesPerLevel).toEqual([1]);
  });

  it('puts levels top to bottom, or left to right when horizontal, and keeps them apart', () => {
    const levels = () => [singles('a', 30), singles('b', 30), singles('c', 30)];
    const vertical = packLevels(levels(), { viewport: LANDSCAPE });
    const lowest = (prefix: string, axis: 'x' | 'y', result = vertical) =>
      Math.min(
        ...Array.from(result.positions.entries())
          .filter(([id]) => id.startsWith(prefix))
          .map(([, point]) => point[axis])
      );
    const highest = (prefix: string, axis: 'x' | 'y', result = vertical) =>
      Math.max(
        ...Array.from(result.positions.entries())
          .filter(([id]) => id.startsWith(prefix))
          .map(([, point]) => point[axis])
      );
    // Sigma's y grows upward: the first level is highest.
    expect(lowest('a', 'y')).toBeGreaterThan(highest('b', 'y'));
    expect(lowest('b', 'y')).toBeGreaterThan(highest('c', 'y'));

    const horizontal = packLevels(levels(), { viewport: LANDSCAPE, horizontal: true });
    expect(highest('a', 'x', horizontal)).toBeLessThan(lowest('b', 'x', horizontal));
    expect(highest('b', 'x', horizontal)).toBeLessThan(lowest('c', 'x', horizontal));
  });

  it('never overlaps units', () => {
    const units = Array.from({ length: 25 }, (_, index) =>
      buildBlockUnit([{ id: `u${index}`, label: 'x'.repeat(5 + (index % 7) * 4) }])
    );
    const result = packLevels([units], { viewport: LANDSCAPE });
    const boxes = units.map((unit, index) => {
      const center = result.positions.get(`u${index}`)!;
      return {
        left: center.x - unit.width / 2,
        right: center.x + unit.width / 2,
        top: center.y + unit.height / 2,
        bottom: center.y - unit.height / 2,
      };
    });
    boxes.forEach((box, i) =>
      boxes.slice(i + 1).forEach((other) => {
        const apart =
          box.right <= other.left + 0.001 ||
          other.right <= box.left + 0.001 ||
          box.bottom >= other.top - 0.001 ||
          other.bottom >= box.top - 0.001;
        expect(apart).toBe(true);
      })
    );
  });
});

describe('label room', () => {
  it('makes a block cell as wide as the widest label in it', () => {
    const label = 'A rather long node name';
    const unit = buildBlockUnit([{ id: 'a', label }, { id: 'b' }]);
    expect(unit.width).toBeGreaterThanOrEqual(2 * estimateLabelWidth(label));
    expect(buildBlockUnit([{ id: 'a' }]).width).toBe(CELL_WIDTH);
  });

  it('widens label room when the fitted graph would be drawn smaller than one unit per pixel', () => {
    const build = (labelScale: number) => [
      Array.from({ length: 200 }, (_, index) =>
        buildBlockUnit([{ id: `n${index}`, label: `[+] Group ${index} x12` }], { labelScale })
      ),
    ];
    const once = packLevels(build(1), { viewport: LANDSCAPE });
    expect(fitScale(once.width, once.height, LANDSCAPE)).toBeLessThan(1);
    const fitted = packWithLabels(build, { viewport: LANDSCAPE });
    // Neighbors on a line are at least a label apart on screen once fitted.
    const scale = fitScale(fitted.width, fitted.height, LANDSCAPE);
    const first = fitted.positions.get('n0')!;
    const second = fitted.positions.get('n1')!;
    expect(Math.abs(second.x - first.x) * scale).toBeGreaterThanOrEqual(
      estimateLabelWidth('[+] Group 0 x12') * 0.9
    );
  });
});

describe('structured layouts take the shape of the canvas', () => {
  it('by label wraps a large label group into a grid instead of one long row', () => {
    const nodes = [
      ...Array.from({ length: 80 }, (_, index) => rawNode(`p${index}`, 'Person')),
      ...Array.from({ length: 40 }, (_, index) => rawNode(`c${index}`, 'Company')),
    ];
    const laidOut = parseNodeGroupedByLabel(nodes, false, { viewport: LANDSCAPE });
    const people = laidOut.filter((node) => node.id.startsWith('p'));
    expect(new Set(people.map((node) => node.y)).size).toBeGreaterThan(1);
    const size = extent(laidOut);
    const aspect = size.width / size.height;
    expect(aspect).toBeGreaterThan((LANDSCAPE.width / LANDSCAPE.height) * 0.6);
    expect(aspect).toBeLessThan((LANDSCAPE.width / LANDSCAPE.height) * 1.6);
    // Labels stay in their own rows: every person is above every company or the other way round.
    const companies = laidOut.filter((node) => node.id.startsWith('c'));
    const peopleAbove =
      Math.min(...people.map((n) => n.y)) > Math.max(...companies.map((n) => n.y));
    const companiesAbove =
      Math.min(...companies.map((n) => n.y)) > Math.max(...people.map((n) => n.y));
    expect(peopleAbove || companiesAbove).toBe(true);
  });

  it('by label horizontal swaps the axis', () => {
    const nodes = [
      ...Array.from({ length: 30 }, (_, index) => rawNode(`p${index}`, 'Person')),
      ...Array.from({ length: 30 }, (_, index) => rawNode(`c${index}`, 'Company')),
    ];
    const laidOut = parseNodeGroupedByLabel(nodes, true, { viewport: LANDSCAPE });
    const people = laidOut.filter((node) => node.id.startsWith('p'));
    const companies = laidOut.filter((node) => node.id.startsWith('c'));
    const peopleLeft = Math.max(...people.map((n) => n.x)) < Math.min(...companies.map((n) => n.x));
    const companiesLeft =
      Math.max(...companies.map((n) => n.x)) < Math.min(...people.map((n) => n.x));
    expect(peopleLeft || companiesLeft).toBe(true);
  });

  it('by depth spreads a wide level over several lines', () => {
    const nodes = [
      rawNode('root', 'Company'),
      ...Array.from({ length: 60 }, (_, index) => rawNode(`child${index}`, `Kind${index % 12}`)),
    ];
    const edges = nodes.slice(1).map((node) => ({
      GUID: `e-${node.GUID}`,
      From: 'root',
      To: node.GUID,
      Labels: [],
      Tags: {},
    })) as never[];
    const laidOut = buildSmartDepthLayout(nodes, edges, false, { viewport: LANDSCAPE });
    const size = extent(laidOut.nodes);
    expect(size.width / size.height).toBeLessThan(LANDSCAPE.width / LANDSCAPE.height + 1);
    const root = laidOut.nodes.find((node) => node.id === 'root')!;
    expect(laidOut.nodes.filter((node) => node.id !== 'root').every((n) => n.y < root.y)).toBe(
      true
    );
  });

  it('spreads closed groups of collapse related so their labels do not overlap', () => {
    const nodes = Array.from({ length: 10 }, (_, group) =>
      Array.from({ length: DEFAULT_COLLAPSE_THRESHOLD + 1 }, (_, index) => ({
        id: `g${group}-${index}`,
        label: `g${group}-${index}`,
        type: `Kind${group}`,
        x: index,
        y: 0,
        z: 0,
        vx: 0,
        vy: 0,
        depth: 1,
        clusterId: `cluster-${group}`,
        clusterLabel: `A longer cluster label ${group}`,
      }))
    ).flat();
    const display = buildCollapsibleDisplayGraph(nodes, [], {
      collapseRelatedNodes: true,
      viewport: LANDSCAPE,
    });
    const groups = display.nodes.filter((node) => node.nodeKind === 'group');
    expect(groups).toHaveLength(10);
    const size = extent(groups);
    const scale = fitScale(size.width, size.height, LANDSCAPE);
    const sameLine = groups.filter((node) => node.y === groups[0].y).sort((a, b) => a.x - b.x);
    for (let index = 1; index < sameLine.length; index++) {
      const gap = (sameLine[index].x - sameLine[index - 1].x) * Math.min(1, scale);
      expect(gap).toBeGreaterThanOrEqual(estimateLabelWidth(sameLine[index].label) * 0.9);
    }
    // The input nodes are not changed.
    expect(nodes[0].x).toBe(0);
  });
});
