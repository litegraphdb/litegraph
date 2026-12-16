import { ThemeEnum } from '@/types/types';
import { LightGraphTheme } from '@/theme/theme';

/** Colors the 2D graph is drawn with, per theme. Node colors hash into `nodes` so a type keeps its color. */
export interface GraphPalette {
  /** Canvas background; also the ring drawn around every node so overlapping nodes stay apart. */
  background: string;
  nodes: string[];
  unknownNode: string;
  edge: string;
  edgeHighlight: string;
  label: string;
  labelMuted: string;
  /** Ring around an expanded node (and the hover/drag highlight). */
  ring: string;
  /** Ring around a seed (a start node) that is not expanded. */
  seedRing: string;
}

// Softer curated palette (as in the Pneuma admin dashboard), darker on light backgrounds and lighter on dark ones.
const LIGHT_NODE_COLORS = [
  '#4f6bed',
  '#e8590c',
  '#2b8a3e',
  '#c2255c',
  '#7048e8',
  '#0c8599',
  '#b08800',
  '#d6336c',
  '#5c940d',
  '#1971c2',
];

const DARK_NODE_COLORS = [
  '#748ffc',
  '#ff922b',
  '#51cf66',
  '#f06595',
  '#9775fa',
  '#3bc9db',
  '#fcc419',
  '#faa2c1',
  '#a9e34b',
  '#4dabf7',
];

const LIGHT_PALETTE: GraphPalette = {
  background: LightGraphTheme.white,
  nodes: LIGHT_NODE_COLORS,
  unknownNode: '#9ca3af',
  // Opaque colors (the WebGL canvas does not blend partly transparent colors well over the page).
  edge: '#b3b8c4',
  edgeHighlight: '#475569',
  label: '#1e293b',
  labelMuted: LightGraphTheme.subHeadingColor,
  ring: LightGraphTheme.primary,
  seedRing: LightGraphTheme.subHeadingColor,
};

const DARK_PALETTE: GraphPalette = {
  background: LightGraphTheme.darkBgBase,
  nodes: DARK_NODE_COLORS,
  unknownNode: '#6b7280',
  edge: '#545966',
  edgeHighlight: '#cbd5e1',
  label: '#e2e8f0',
  labelMuted: '#94a3b8',
  ring: LightGraphTheme.primaryLight,
  seedRing: '#94a3b8',
};

export const graphPalette = (theme: ThemeEnum | string | undefined): GraphPalette =>
  theme === ThemeEnum.DARK ? DARK_PALETTE : LIGHT_PALETTE;

const hashString = (value: string): number => {
  let hash = 2166136261;
  for (let i = 0; i < value.length; i += 1) {
    hash ^= value.charCodeAt(i);
    hash = Math.imul(hash, 16777619);
  }
  return hash >>> 0;
};

/**
 * A stable color for a node type (label): the type's name picks a palette slot, so it keeps its color across graphs
 * and sessions. Colors in `taken` (already given to other types shown together) are skipped while any is free.
 */
export const typeColor = (
  type: string | undefined,
  theme: ThemeEnum | string | undefined,
  taken?: ReadonlySet<string>
): string => {
  const palette = graphPalette(theme);
  if (!type || type === 'Unknown') return palette.unknownNode;
  const start = hashString(type) % palette.nodes.length;
  for (let step = 0; step < palette.nodes.length; step += 1) {
    const color = palette.nodes[(start + step) % palette.nodes.length];
    if (!taken || !taken.has(color)) return color;
  }
  return palette.nodes[start];
};

/** Smallest and largest node radius, in pixels at the default zoom. */
export const MIN_NODE_RADIUS = 4.5;
export const MAX_NODE_RADIUS = 11.5;

/** Node radius by degree: a well-connected node is larger, within MIN_NODE_RADIUS..MAX_NODE_RADIUS. */
export const nodeRadius = (degree: number): number =>
  MIN_NODE_RADIUS +
  Math.min(MAX_NODE_RADIUS - MIN_NODE_RADIUS, Math.sqrt(Math.max(0, degree)) * 1.4);

/** Edge thickness in pixels, normal and highlighted. */
export const EDGE_SIZE = 0.8;
export const EDGE_HIGHLIGHT_SIZE = 1.6;

/** How much of its color a node outside the hovered neighborhood keeps (faded toward the background). */
export const DIMMED_ALPHA = 0.22;

const parseRgb = (color: string): [number, number, number] | null => {
  const hex = /^#([0-9a-f]{6})$/i.exec(color);
  if (hex) {
    const value = parseInt(hex[1], 16);
    return [(value >> 16) & 255, (value >> 8) & 255, value & 255];
  }
  const rgb = /^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)/i.exec(color);
  return rgb ? [Number(rgb[1]), Number(rgb[2]), Number(rgb[3])] : null;
};

/**
 * `color` faded toward `background` (`amount` 0 = background, 1 = color), as an opaque `#rrggbb`: dimmed nodes and
 * edges are drawn opaque because the WebGL canvas does not composite translucent colors correctly over the page.
 */
export const fadeToward = (color: string, background: string, amount: number): string => {
  const fg = parseRgb(color);
  const bg = parseRgb(background);
  if (!fg || !bg) return color;
  const mix = fg.map((channel, i) => Math.round(bg[i] + (channel - bg[i]) * amount));
  return `#${mix.map((channel) => channel.toString(16).padStart(2, '0')).join('')}`;
};

interface LabelData {
  x: number;
  y: number;
  size: number;
  label?: string | null;
}

/**
 * Draws a node label centered under the node, with a halo in the background color so it stays readable over edges.
 */
export const drawHaloLabel = (
  context: CanvasRenderingContext2D,
  data: LabelData,
  options: { font: string; color: string; halo: string }
): void => {
  if (!data.label) return;
  context.font = options.font;
  context.textAlign = 'center';
  context.textBaseline = 'top';
  context.lineJoin = 'round';
  context.lineWidth = 3;
  context.strokeStyle = options.halo;
  const y = data.y + data.size + 4;
  context.strokeText(data.label, data.x, y);
  context.fillStyle = options.color;
  context.fillText(data.label, data.x, y);
};
