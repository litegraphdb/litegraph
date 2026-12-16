import { NodeData } from '@/lib/graph/types';
import { nodeLightColorByType } from './constant';
import { graphPalette, typeColor } from './graph-2d/graphStyle';

const maxLegends = 16;

/**
 * Legend entries (type and color) for the node types present, at most 16. Types without a fixed color hash into the
 * theme's palette, so a type keeps its color across graphs and sessions.
 */
export const getLegendsForNodes = (nodes: NodeData[], theme?: string) => {
  const priorityLegends = new Map<string, { legend: string; color: string }>();
  const customLegends = new Map<string, { legend: string; color: string }>();
  let hasUnknownNodeType = false;
  const takenColors = new Set<string>();
  // Separate legends into priority (nodeLightColorByType) and custom
  nodes.forEach((node) => {
    if (!node.type) {
      hasUnknownNodeType = true;
    }
    if (Object.keys(nodeLightColorByType).includes(node.type)) {
      priorityLegends.set(node.type, { legend: node.type, color: nodeLightColorByType[node.type] });
    } else {
      // Only add if not already present to avoid changing colors for same legend
      if (node.type && !customLegends.has(node.type)) {
        const color = typeColor(node.type, theme, takenColors);
        takenColors.add(color);
        customLegends.set(node.type, { legend: node.type, color });
      }
    }
  });

  const priorityLegendsSize = priorityLegends.size;
  // If there are nodes with unknown types, add "Unknown" to priority legends
  const includeUnknownNodeType =
    customLegends.size + priorityLegendsSize > maxLegends || hasUnknownNodeType;

  // Convert to arrays for easier manipulation
  const priorityArray = Array.from(priorityLegends.values());
  const customArray = Array.from(customLegends.values()).slice(
    0,
    maxLegends - (priorityArray.length + (includeUnknownNodeType ? 1 : 0))
  );

  // Combine priority legends first, then custom legends
  const legends = [
    ...priorityArray,
    ...customArray,
    ...(includeUnknownNodeType
      ? [{ legend: 'Unknown', color: graphPalette(theme).unknownNode }]
      : []),
  ];
  const mapLegends: Record<string, { legend: string; color: string }> = {};
  legends.forEach((legend) => {
    mapLegends[legend.legend] = legend;
  });
  return mapLegends;
};
