import {
  addSeeds,
  collapseCount,
  emptyExpansion,
  forgetNodes,
  isExpanded,
  isKept,
  isSeed,
  planCollapse,
  rebuildPlan,
  recordExpansion,
} from '@/lib/graph/expansion';

describe('graph expansion model', () => {
  const seeded = () => addSeeds(emptyExpansion(), ['a']);

  it('records seeds and expansions without mutating the earlier state', () => {
    const s0 = emptyExpansion();
    const s1 = addSeeds(s0, ['a', 'a', null]);
    expect(s0.seeds.size).toBe(0);
    expect(Array.from(s1.seeds)).toEqual(['a']);
    expect(addSeeds(s1, ['a'])).toBe(s1);
    expect(isSeed(s1, 'a')).toBe(true);
    const s2 = recordExpansion(s1, 'a', ['a', 'b', 'c']);
    expect(isExpanded(s1, 'a')).toBe(false);
    expect(isExpanded(s2, 'a')).toBe(true);
    expect(Array.from(s2.expanded.get('a') || [])).toEqual(['b', 'c']);
  });

  it('treats a missing state as nothing expanded and nothing seeded', () => {
    expect(isExpanded(null, 'a')).toBe(false);
    expect(isSeed(undefined, 'a')).toBe(false);
  });

  it('collapses the nodes only that expansion brought in', () => {
    const s = recordExpansion(seeded(), 'a', ['b', 'c']);
    const plan = planCollapse(s, 'a');
    expect(plan.removeIds.sort()).toEqual(['b', 'c']);
    expect(isExpanded(plan.state, 'a')).toBe(false);
    expect(plan.state.seeds.has('a')).toBe(true);
    expect(collapseCount(s, 'a')).toBe(2);
  });

  it('keeps seeds, expanded nodes, anchored nodes, and nodes another expansion returned', () => {
    let s = addSeeds(emptyExpansion(), ['a', 'x']);
    s = recordExpansion(s, 'a', ['b', 'c', 'd', 'x', 'p']);
    s = recordExpansion(s, 'b', ['a', 'c', 'e']);
    s = recordExpansion(s, 'd', ['f']);
    const plan = planCollapse(s, 'a', new Set(['p']));
    // b and d are expanded, c came from b too, x is a seed, p is anchored.
    expect(plan.removeIds).toEqual([]);
    expect(isKept(plan.state, 'c')).toBe(true);
    // Collapsing b now removes c and e (a is a seed), but not d's neighbor f.
    const plan2 = planCollapse(plan.state, 'b');
    expect(plan2.removeIds.sort()).toEqual(['c', 'e']);
  });

  it('ignores the excepted expansion when deciding whether a node is kept', () => {
    let s = addSeeds(emptyExpansion(), ['a']);
    s = recordExpansion(s, 'a', ['b']);
    expect(isKept(s, 'b')).toBe(true);
    expect(isKept(s, 'b', null, 'a')).toBe(false);
  });

  it('keeps a node while any of several expansions that returned it is still expanded', () => {
    let s = addSeeds(emptyExpansion(), ['a', 'b']);
    s = recordExpansion(s, 'a', ['shared', 'onlyA']);
    s = recordExpansion(s, 'b', ['shared']);
    const first = planCollapse(s, 'a');
    expect(first.removeIds).toEqual(['onlyA']);
    const second = planCollapse(first.state, 'b');
    expect(second.removeIds).toEqual(['shared']);
  });

  it('changes nothing when collapsing a node that is not expanded', () => {
    const s = seeded();
    const plan = planCollapse(s, 'a');
    expect(plan.state).toBe(s);
    expect(plan.removeIds).toEqual([]);
  });

  it('forgets nodes that leave the canvas everywhere they are recorded', () => {
    let s = addSeeds(emptyExpansion(), ['a', 'b']);
    s = recordExpansion(s, 'a', ['b', 'c']);
    s = recordExpansion(s, 'c', ['d']);
    const next = forgetNodes(s, ['b', 'c']);
    expect(Array.from(next.seeds)).toEqual(['a']);
    expect(next.expanded.has('c')).toBe(false);
    expect(Array.from(next.expanded.get('a') || [])).toEqual([]);
    expect(forgetNodes(s, [])).toBe(s);
  });

  it('plans a rebuild of every seed and expander once', () => {
    let s = addSeeds(emptyExpansion(), ['a', 'b']);
    s = recordExpansion(s, 'a', ['c']);
    s = recordExpansion(s, 'c', ['d']);
    expect(rebuildPlan(s)).toEqual([
      { id: 'a', seed: true, expand: true },
      { id: 'b', seed: true, expand: false },
      { id: 'c', seed: false, expand: true },
    ]);
  });
});
