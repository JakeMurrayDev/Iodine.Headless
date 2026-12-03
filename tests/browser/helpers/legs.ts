import { expect } from '@playwright/test';

// The bounds of a Server window that ADR 01's relaxation table documents in one-way legs of the circuit, for the titles that
// measure it under `delayCircuit` (tests/browser/*.relaxations.spec.ts). Both bounds count the legs a title's path crosses;
// neither reads the runner's speed as a figure (issue 114's rule).

/**
 * The least time `count` delayed one-way legs take as the page sees it: each is held `delay` ms by a Node timer in the
 * route, which may fire a millisecond early. 0 at 0 ms, the bare localhost circuit.
 */
export const legsFloor = (delay: number, count: number): number => (delay === 0 ? 0 : count * delay - 2 * count);

/**
 * The least added delay at which a title asserts its ceiling. One more round trip there costs 300 ms, which the runner's
 * own time on a documented path (tens of milliseconds locally) does not approach; at 50 ms the round trip is 100 ms, the
 * same order as that time, and at 0 ms nothing separates them.
 */
export const CEILING_DELAY = 150;

/**
 * The ceiling of a path documented at `legs` one-way legs: the floor of `legs + 2`. A path with one more round trip (two
 * legs) cannot come in under it, since its own floor is the ceiling, so the title fails however fast the runner is; the
 * documented path leaves the runner `2 * delay - 2 * (legs + 2)` ms of its own time (about 280 ms at 150 ms).
 */
export const legsCeiling = (delay: number, legs: number): number => legsFloor(delay, legs + 2);

/**
 * Asserts that `ms` stays under the ceiling of a path documented at `legs` one-way legs, at `CEILING_DELAY` and above; below
 * it the title asserts its floor only.
 */
export function expectWithinLegs(ms: number, delay: number, legs: number, what?: string): void {
  if (delay < CEILING_DELAY) {
    return;
  }
  const message = `${what ? `${what}: ` : ''}${ms} ms at ${delay} ms one way is under the ceiling of ${legs} documented legs (${legsCeiling(delay, legs)} ms, the floor of ${legs + 2})`;
  expect(ms, message).toBeLessThan(legsCeiling(delay, legs));
}
