// Packing for the structured layouts (by label, by depth, and the groups of collapse related): the graph is a list of
// levels (one per label, or one per depth), each a list of units (a node, a block of related nodes, a group node).
// Each level is wrapped into as many lines as it takes for the whole layout to take roughly the shape of the canvas,
// and units are wide enough for the labels drawn under them. Positions are in sigma graph units (y grows upward).

/** The size of the canvas the layout is drawn in, in pixels. */
export interface LayoutViewport {
  width: number;
  height: number;
}

/** Used until the canvas has been measured (and in tests). */
export const DEFAULT_LAYOUT_VIEWPORT: LayoutViewport = { width: 1200, height: 720 };

/** Room kept around the graph by sigma (its stagePadding setting), on each side. */
export const LAYOUT_STAGE_PADDING = 56;

/** Room for one node: the width and height of a grid cell, without a label. */
export const CELL_WIDTH = 64;
export const CELL_HEIGHT = 64;
/** Extra room between units on a line, between wrapped lines of a level, and between levels. */
export const UNIT_GAP = 28;
export const LINE_GAP = 24;
export const LEVEL_GAP = 72;
/** Room taken by a header label (the anchor of an opened group) above its block. */
export const HEADER_HEIGHT = 44;

// Approximate width of a 12 px semi-bold label: the average glyph is a little over half the font size.
const LABEL_CHAR_WIDTH = 7.2;
const LABEL_PADDING = 16;
// Bounds on how far label room grows when the graph has to be shown smaller than one graph unit per pixel.
const MAX_LABEL_SCALE = 4;
const LABEL_FIT_PASSES = 3;
// How many line lengths are tried per layout.
const WRAP_CANDIDATES = 48;

/** A node in a unit, at an offset from the unit's center (screen directions: y grows downward). */
export interface PackMember {
  id: string;
  dx: number;
  dy: number;
}

/** A rectangle laid out as one piece: a node, a block of related nodes, or a group node. */
export interface PackUnit {
  width: number;
  height: number;
  members: PackMember[];
}

export interface PackOptions {
  viewport?: LayoutViewport;
  /** Levels left to right (each wrapped into columns) instead of top to bottom (each wrapped into rows). */
  horizontal?: boolean;
  unitGap?: number;
  lineGap?: number;
  levelGap?: number;
}

export interface PackResult {
  positions: Map<string, { x: number; y: number }>;
  /** Extent of the layout in graph units. */
  width: number;
  height: number;
  /** How many lines each level was wrapped into. */
  linesPerLevel: number[];
}

/** An item placed in a block: its id and, when it is always labeled, the label (to make room for it). */
export interface BlockItem {
  id: string;
  label?: string;
}

/** The width of a label drawn under a node, in pixels (and graph units at one unit per pixel). */
export const estimateLabelWidth = (label: string | undefined): number =>
  label ? Math.ceil(label.length * LABEL_CHAR_WIDTH + LABEL_PADDING) : 0;

/** Pixels per graph unit when a layout of this extent is fitted into the viewport (sigma's camera reset). */
export const fitScale = (width: number, height: number, viewport: LayoutViewport): number => {
  const availableWidth = Math.max(1, viewport.width - 2 * LAYOUT_STAGE_PADDING);
  const availableHeight = Math.max(1, viewport.height - 2 * LAYOUT_STAGE_PADDING);
  return Math.min(availableWidth / Math.max(1, width), availableHeight / Math.max(1, height));
};

/**
 * A block of items in a grid, wider than tall (or taller than wide when horizontal, so the block follows its level).
 * Cells are as wide as the widest label in the block. An optional header (the label of an opened group) sits on top.
 */
export const buildBlockUnit = (
  items: BlockItem[],
  options: { horizontal?: boolean; header?: BlockItem; labelScale?: number } = {}
): PackUnit => {
  const labelScale = options.labelScale || 1;
  const count = items.length;
  const labelWidth =
    Math.max(0, ...items.map((item) => estimateLabelWidth(item.label))) * labelScale;
  const cellWidth = Math.max(CELL_WIDTH, labelWidth);
  // Along the level: up to twice as many cells as across it.
  const along = count <= 3 ? Math.max(1, count) : Math.ceil(Math.sqrt(count * 2));
  const across = Math.max(1, Math.ceil(count / along));
  const columns = options.horizontal ? across : along;
  const rows = options.horizontal ? along : across;
  const gridWidth = columns * cellWidth;
  const gridHeight = rows * CELL_HEIGHT;
  const headerWidth = options.header ? estimateLabelWidth(options.header.label) * labelScale : 0;
  const headerHeight = options.header ? HEADER_HEIGHT : 0;
  const width = Math.max(gridWidth, headerWidth);
  const height = gridHeight + headerHeight;
  const top = -height / 2;
  const members: PackMember[] = [];
  if (options.header)
    members.push({ id: options.header.id, dx: 0, dy: top + headerHeight / 2 - 8 });
  items.forEach((item, index) => {
    // Fill along the level first, so a block reads in the same direction as its level.
    const column = options.horizontal ? Math.floor(index / rows) : index % columns;
    const row = options.horizontal ? index % rows : Math.floor(index / columns);
    members.push({
      id: item.id,
      dx: -gridWidth / 2 + (column + 0.5) * cellWidth,
      dy: top + headerHeight + (row + 0.5) * CELL_HEIGHT,
    });
  });
  return { width, height, members };
};

// Splits a level into lines no longer than `limit` along the main axis (a unit longer than the limit gets a line).
const wrapLevel = (sizes: number[], limit: number, gap: number): number[][] => {
  const lines: number[][] = [];
  let current: number[] = [];
  let length = 0;
  sizes.forEach((size, index) => {
    const next = current.length === 0 ? size : length + gap + size;
    if (current.length > 0 && next > limit) {
      lines.push(current);
      current = [index];
      length = size;
      return;
    }
    current.push(index);
    length = next;
  });
  if (current.length > 0) lines.push(current);
  return lines;
};

const lineLength = (sizes: number[], line: number[], gap: number): number =>
  line.reduce((total, index) => total + sizes[index], 0) + Math.max(0, line.length - 1) * gap;

// The same number of lines as `limit` gives, but as even as possible: the shortest limit that needs no more lines.
const balancedWrap = (sizes: number[], limit: number, gap: number): number[][] => {
  const lines = wrapLevel(sizes, limit, gap);
  if (lines.length < 2) return lines;
  let low = Math.max(...sizes);
  let high = limit;
  for (let step = 0; step < 24 && high - low > 1; step++) {
    const middle = (low + high) / 2;
    if (wrapLevel(sizes, middle, gap).length <= lines.length) high = middle;
    else low = middle;
  }
  return wrapLevel(sizes, high, gap);
};

/**
 * Places the units of each level. Levels follow each other top to bottom (left to right when horizontal); a level's
 * units run left to right (top to bottom) and wrap into further lines. The line length is chosen so the whole layout
 * comes closest to the viewport's aspect ratio. Lines are centered on the main axis.
 */
export const packLevels = (levels: PackUnit[][], options: PackOptions = {}): PackResult => {
  const viewport = options.viewport || DEFAULT_LAYOUT_VIEWPORT;
  const horizontal = !!options.horizontal;
  const unitGap = options.unitGap ?? UNIT_GAP;
  const lineGap = options.lineGap ?? LINE_GAP;
  const levelGap = options.levelGap ?? LEVEL_GAP;
  const filled = levels.filter((level) => level.length > 0);
  const positions = new Map<string, { x: number; y: number }>();
  if (filled.length === 0) return { positions, width: 0, height: 0, linesPerLevel: [] };

  // Main axis: along a line. Cross axis: across lines and levels.
  const mainSizes = filled.map((level) =>
    level.map((unit) => (horizontal ? unit.height : unit.width))
  );
  const crossSizes = filled.map((level) =>
    level.map((unit) => (horizontal ? unit.width : unit.height))
  );
  const targetAspect = Math.max(0.1, viewport.width / Math.max(1, viewport.height));

  const arrange = (limit: number) => {
    const wrapped = mainSizes.map((sizes) => balancedWrap(sizes, limit, unitGap));
    let main = 0;
    let cross = 0;
    wrapped.forEach((lines, levelIndex) => {
      lines.forEach((line, lineIndex) => {
        main = Math.max(main, lineLength(mainSizes[levelIndex], line, unitGap));
        cross += Math.max(...line.map((index) => crossSizes[levelIndex][index]));
        if (lineIndex > 0) cross += lineGap;
      });
      if (levelIndex > 0) cross += levelGap;
    });
    const width = horizontal ? cross : main;
    const height = horizontal ? main : cross;
    return { wrapped, width, height };
  };

  const shortest = Math.max(...mainSizes.map((sizes) => Math.max(...sizes)));
  const longest = Math.max(
    ...mainSizes.map((sizes) =>
      lineLength(
        sizes,
        sizes.map((_, i) => i),
        unitGap
      )
    )
  );
  let best = arrange(longest);
  let bestScore = Math.abs(
    Math.log(Math.max(1, best.width) / Math.max(1, best.height) / targetAspect)
  );
  // A layout that fits the canvas without shrinking stays unwrapped: wrapping is for levels too long to show.
  const fitsUnwrapped = fitScale(best.width, best.height, viewport) >= 1;
  if (longest > shortest && !fitsUnwrapped) {
    for (let step = 0; step <= WRAP_CANDIDATES; step++) {
      const limit = shortest * Math.pow(longest / shortest, step / WRAP_CANDIDATES);
      const candidate = arrange(limit);
      const score = Math.abs(
        Math.log(Math.max(1, candidate.width) / Math.max(1, candidate.height) / targetAspect)
      );
      if (score < bestScore - 1e-9) {
        best = candidate;
        bestScore = score;
      }
    }
  }

  // Place: the cross axis runs from 0 downward (rightward when horizontal); lines are centered on the main axis.
  let crossStart = 0;
  best.wrapped.forEach((lines, levelIndex) => {
    if (levelIndex > 0) crossStart += levelGap;
    lines.forEach((line, lineIndex) => {
      if (lineIndex > 0) crossStart += lineGap;
      const lineCross = Math.max(...line.map((index) => crossSizes[levelIndex][index]));
      let mainStart = -lineLength(mainSizes[levelIndex], line, unitGap) / 2;
      line.forEach((index) => {
        const unit = filled[levelIndex][index];
        const mainCenter = mainStart + mainSizes[levelIndex][index] / 2;
        const crossCenter = crossStart + lineCross / 2;
        const centerX = horizontal ? crossCenter : mainCenter;
        const centerY = horizontal ? mainCenter : crossCenter;
        unit.members.forEach((member) => {
          // Screen y grows downward; sigma's graph y grows upward.
          positions.set(member.id, { x: centerX + member.dx, y: -(centerY + member.dy) });
        });
        mainStart += mainSizes[levelIndex][index] + unitGap;
      });
      crossStart += lineCross;
    });
  });

  return {
    positions,
    width: best.width,
    height: best.height,
    linesPerLevel: best.wrapped.map((lines) => lines.length),
  };
};

/**
 * Packs levels whose units carry labels so the labels do not overlap once the graph is fitted to the viewport: when
 * the fitted graph would be drawn smaller than one unit per pixel, label room is widened by as much and the levels
 * packed again. `build` makes the levels for a given label scale.
 */
export const packWithLabels = (
  build: (labelScale: number) => PackUnit[][],
  options: PackOptions = {}
): PackResult => {
  const viewport = options.viewport || DEFAULT_LAYOUT_VIEWPORT;
  let labelScale = 1;
  let result = packLevels(build(labelScale), options);
  for (let pass = 1; pass < LABEL_FIT_PASSES; pass++) {
    const scale = fitScale(result.width, result.height, viewport);
    if (scale >= 0.95 || labelScale >= MAX_LABEL_SCALE) break;
    labelScale = Math.min(MAX_LABEL_SCALE, labelScale / scale);
    result = packLevels(build(labelScale), options);
  }
  return result;
};
