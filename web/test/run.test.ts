import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { after, eventsOf, NO_RUN } from '../src/app/live/run.ts';

const examples = JSON.parse(readFileSync(new URL('../../contract/run/examples.json', import.meta.url), 'utf8'));
const example = (name: string): string =>
  JSON.stringify(examples.valid.find((e: { name: string }) => e.name === name).message);
const run = eventsOf(example('a whole run'));

test('a whole run adds up', () => {
  const state = after(NO_RUN, run);
  assert.equal(state.through, 9);
  assert.equal(state.simulated, true);
  assert.equal(state.deaths, 1);
  assert.equal(state.map, 'm10_01');
  assert.equal(state.fighting, undefined);
  assert.deepEqual(state.attempts, { 'bell-gargoyles': 2 });
  assert.deepEqual(state.defeated, ['bell-gargoyles']);
  assert.equal(state.outcome, 'failed');
});

test('a fight goes on until it is lost, won or the run ends', () => {
  assert.equal(after(NO_RUN, run.slice(0, 4)).fighting, 'bell-gargoyles');
  assert.equal(after(NO_RUN, run.slice(0, 5)).fighting, undefined);
});

test('a fight fled as the game means it is no attempt', () => {
  const fled = after({ ...NO_RUN, through: 1 }, eventsOf(example('a fight fled as the game means it')));
  assert.equal(fled.fighting, undefined);
  assert.deepEqual(fled.attempts, { 'asylum-demon': 0 });
});

test('events told again count once, and none is taken after a gap', () => {
  const half = after(NO_RUN, run.slice(0, 5));
  assert.deepEqual(after(half, run), after(NO_RUN, run));
  assert.equal(after(half, run.slice(7)), half);
});

test('what is not events is nothing', () => {
  assert.deepEqual(eventsOf(example('received')), []);
});
