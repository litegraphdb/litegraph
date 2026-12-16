// Bookkeeping for why each node is on the explorer canvas, so an expansion can be undone. Pure functions over an
// immutable state (ported from Pneuma's graphExpansion.js); the canvas keeps the state and applies the node
// removals a collapse returns.
//
//   seeds     ids the user put on the canvas directly (a picked node, search results, a newly created node)
//   expanded  expander id -> set of the neighbor ids that expansion returned (all of them, not only the ones it
//             newly added, so a node another expansion also brought in stays when one of the two collapses)

export interface ExpansionState {
  seeds: ReadonlySet<string>;
  expanded: ReadonlyMap<string, ReadonlySet<string>>;
}

export interface CollapsePlan {
  state: ExpansionState;
  removeIds: string[];
}

export interface RebuildStep {
  id: string;
  seed: boolean;
  expand: boolean;
}

type MaybeIds = ReadonlyArray<string | null | undefined> | null | undefined;

export const emptyExpansion = (): ExpansionState => ({ seeds: new Set(), expanded: new Map() });

export const isExpanded = (state: ExpansionState | null | undefined, id: string): boolean =>
  !!state && state.expanded.has(id);

export const isSeed = (state: ExpansionState | null | undefined, id: string): boolean =>
  !!state && state.seeds.has(id);

/** Adds seeds; returns the same state object when nothing changed. */
export const addSeeds = (state: ExpansionState, ids: MaybeIds): ExpansionState => {
  const seeds = new Set(state.seeds);
  let changed = false;
  for (const id of ids || []) {
    if (id && !seeds.has(id)) {
      seeds.add(id);
      changed = true;
    }
  }
  return changed ? { ...state, seeds } : state;
};

/**
 * Records that `id` was expanded and returned `neighborIds` (the expander itself is ignored). Expanding again
 * replaces the earlier record.
 */
export const recordExpansion = (
  state: ExpansionState,
  id: string,
  neighborIds: MaybeIds
): ExpansionState => {
  const expanded = new Map(state.expanded);
  const members = new Set<string>();
  for (const n of neighborIds || []) {
    if (n && n !== id) members.add(n);
  }
  expanded.set(id, members);
  return { ...state, expanded };
};

/**
 * True when something other than the expansion of `exceptId` keeps `id` on the canvas: it is a seed, it is itself
 * expanded, it is in `anchored`, or another expansion returned it.
 */
export const isKept = (
  state: ExpansionState,
  id: string,
  anchored: ReadonlySet<string> | null = null,
  exceptId: string | null = null
): boolean => {
  if (state.seeds.has(id) || state.expanded.has(id)) return true;
  if (anchored && anchored.has(id)) return true;
  for (const [expander, members] of Array.from(state.expanded.entries())) {
    if (expander !== exceptId && members.has(id)) return true;
  }
  return false;
};

/**
 * Collapses the expansion of `id`: returns the next state and the ids to take off the canvas (the nodes that
 * expansion returned and nothing else keeps). Collapsing a node that is not expanded changes nothing.
 */
export const planCollapse = (
  state: ExpansionState,
  id: string,
  anchored: ReadonlySet<string> | null = null
): CollapsePlan => {
  const members = state.expanded.get(id);
  if (!members) return { state, removeIds: [] };
  const expanded = new Map(state.expanded);
  expanded.delete(id);
  const next: ExpansionState = { ...state, expanded };
  const removeIds: string[] = [];
  for (const m of Array.from(members)) {
    if (m === id) continue;
    if (!isKept(next, m, anchored)) removeIds.push(m);
  }
  return { state: next, removeIds };
};

/** How many nodes collapsing `id` would take off the canvas. */
export const collapseCount = (
  state: ExpansionState,
  id: string,
  anchored: ReadonlySet<string> | null = null
): number => planCollapse(state, id, anchored).removeIds.length;

/**
 * Forgets nodes that left the canvas (removed, deleted, or taken off by a collapse): they stop being seeds, their
 * own expansion records go, and they leave every other expansion's member set.
 */
export const forgetNodes = (state: ExpansionState, ids: MaybeIds): ExpansionState => {
  const gone = new Set<string>();
  for (const id of ids || []) {
    if (id) gone.add(id);
  }
  if (gone.size === 0) return state;
  const seeds = new Set(Array.from(state.seeds).filter((id) => !gone.has(id)));
  const expanded = new Map<string, ReadonlySet<string>>();
  for (const [expander, members] of Array.from(state.expanded.entries())) {
    if (gone.has(expander)) continue;
    expanded.set(expander, new Set(Array.from(members).filter((id) => !gone.has(id))));
  }
  return { seeds, expanded };
};

/**
 * What to fetch to rebuild the canvas: every seed and every expander once, flagged with which it was, so the seeds
 * are put back and the expanders' neighbors loaded again.
 */
export const rebuildPlan = (state: ExpansionState): RebuildStep[] => {
  const plan: RebuildStep[] = [];
  for (const id of Array.from(state.seeds)) {
    plan.push({ id, seed: true, expand: state.expanded.has(id) });
  }
  for (const id of Array.from(state.expanded.keys())) {
    if (!state.seeds.has(id)) plan.push({ id, seed: false, expand: true });
  }
  return plan;
};
