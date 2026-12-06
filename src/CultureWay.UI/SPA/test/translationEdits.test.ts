import { test } from 'node:test';
import assert from 'node:assert/strict';
import { inheritedHint, isMissingValue, pairChange } from '../src/utils/translationEdits.ts';

test('a blank store value over a default is deleted, so the default comes back', () => {
  assert.equal(pairChange('', '', 'Hello'), 'delete');
  assert.equal(pairChange('  ', '  ', 'Hello'), 'delete');
});

test('a cleared store value is deleted, with or without a default', () => {
  assert.equal(pairChange('Hi', '', 'Hello'), 'delete');
  assert.equal(pairChange('Hi', ' ', undefined), 'delete');
  assert.equal(pairChange('  ', '', undefined), 'delete');
});

test('a cleared cell showing the default it had is no change', () => {
  assert.equal(pairChange('Hello', '', 'Hello'), 'none');
  assert.equal(pairChange('', '', undefined), 'none');
  assert.equal(pairChange(null, ' ', undefined), 'none');
});

test('a typed value is saved', () => {
  assert.equal(pairChange(null, 'Hi', undefined), 'save');
  assert.equal(pairChange('Hello', 'Hi', 'Hello'), 'save');
  assert.equal(pairChange('Hi', 'Hi', 'Hello'), 'none');
});

test('an empty cell over an inherited value is a missing translation, not a change', () => {
  assert.equal(pairChange(null, '', undefined), 'none');
  assert.equal(isMissingValue('', undefined), true);
  assert.equal(inheritedHint('', undefined, 'Goodbye'), 'Goodbye');
  assert.equal(inheritedHint(' ', undefined, 'Goodbye'), 'Goodbye');
});

test('typing the inherited text saves it as the language\'s own', () => {
  assert.equal(pairChange(null, 'Goodbye', undefined), 'save');
  assert.equal(isMissingValue('Goodbye', undefined), false);
  assert.equal(inheritedHint('Goodbye', undefined, 'Goodbye'), undefined);
});

test('clearing an own value over an inherited one deletes it, and the hint comes back', () => {
  assert.equal(pairChange('Pa', '', undefined), 'delete');
  assert.equal(inheritedHint('', undefined, 'Goodbye'), 'Goodbye');
});

test('an own read-only default hides the inherited value and is no missing translation', () => {
  assert.equal(isMissingValue('', 'Cześć'), false);
  assert.equal(inheritedHint('', 'Cześć', 'Hello'), undefined);
  assert.equal(pairChange('Cześć', '', 'Cześć'), 'none');
});

test('without an inherited value there is no hint', () => {
  assert.equal(inheritedHint('', undefined, undefined), undefined);
});
