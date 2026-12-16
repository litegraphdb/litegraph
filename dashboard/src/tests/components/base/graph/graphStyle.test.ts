import {
  fadeToward,
  graphPalette,
  nodeRadius,
  typeColor,
} from '@/components/base/graph/graph-2d/graphStyle';
import { getLegendsForNodes } from '@/components/base/graph/utils';
import { ThemeEnum } from '@/types/types';

describe('graphStyle', () => {
  it('gives a type the same palette color every time, and Unknown its own color', () => {
    const palette = graphPalette(ThemeEnum.LIGHT);
    expect(typeColor('Person', ThemeEnum.LIGHT)).toBe(typeColor('Person', ThemeEnum.LIGHT));
    expect(palette.nodes).toContain(typeColor('Person', ThemeEnum.LIGHT));
    expect(typeColor(undefined, ThemeEnum.LIGHT)).toBe(palette.unknownNode);
    expect(typeColor('Unknown', ThemeEnum.DARK)).toBe(graphPalette(ThemeEnum.DARK).unknownNode);
  });

  it('skips colors already taken by other types while any is free', () => {
    const first = typeColor('Person', ThemeEnum.LIGHT);
    expect(typeColor('Person', ThemeEnum.LIGHT, new Set([first]))).not.toBe(first);
  });

  it('gives the legend distinct colors for up to a palette of types', () => {
    const types = ['Company', 'Server', 'Invoice', 'Project', 'Person'];
    const legends = getLegendsForNodes(
      types.map((type, i) => ({ id: `n${i}`, label: type, type, x: 0, y: 0, z: 0, vx: 0, vy: 0 })),
      ThemeEnum.LIGHT
    );
    const colors = Object.values(legends).map((legend) => legend.color);
    expect(colors).toHaveLength(types.length);
    expect(new Set(colors).size).toBe(colors.length);
  });

  it('grows nodes with their degree, within bounds', () => {
    expect(nodeRadius(0)).toBeLessThan(nodeRadius(4));
    expect(nodeRadius(4)).toBeLessThan(nodeRadius(100));
    expect(nodeRadius(10000)).toBe(nodeRadius(1000000));
  });

  it('fades a color toward the background as an opaque color', () => {
    expect(fadeToward('#000000', '#ffffff', 0)).toBe('#ffffff');
    expect(fadeToward('#000000', '#ffffff', 1)).toBe('#000000');
    expect(fadeToward('#000000', '#ffffff', 0.5)).toBe('#808080');
    expect(fadeToward('rgb(0, 0, 0)', '#ffffff', 0.5)).toBe('#808080');
    expect(fadeToward('not-a-color', '#ffffff', 0.5)).toBe('not-a-color');
  });
});
