// node --test pc/test/js/
const test = require('node:test');
const assert = require('node:assert');
const F = require('../../web/formato.js');

test('leggiEuro capisce gli importi scritti all\'italiana', () => {
  assert.strictEqual(F.leggiEuro('12,50'), 1250);
  assert.strictEqual(F.leggiEuro('1.234,56'), 123456);
  assert.strictEqual(F.leggiEuro('12.5'), 1250);
  assert.strictEqual(F.leggiEuro(' 7 '), 700);
  assert.strictEqual(F.leggiEuro('1.234'), 123400);
  assert.strictEqual(F.leggiEuro('0,5'), 50);
  assert.strictEqual(F.leggiEuro('€ 3,20'), 320);
});

test('leggiEuro rifiuta i testi non validi', () => {
  assert.strictEqual(F.leggiEuro('abc'), null);
  assert.strictEqual(F.leggiEuro(''), null);
  assert.strictEqual(F.leggiEuro('0'), null);
  assert.strictEqual(F.leggiEuro('-5'), null);
  assert.strictEqual(F.leggiEuro('12,345'), null);
  assert.strictEqual(F.leggiEuro('1,2,3'), null);
  assert.strictEqual(F.leggiEuro(null), null);
});

// Revisione finale: uno spazio al posto della virgola non deve diventare un importo cento volte più grande.
test('leggiEuro rifiuta gli spazi dentro il numero, tranne tra le migliaia', () => {
  assert.strictEqual(F.leggiEuro('12 50'), null);
  assert.strictEqual(F.leggiEuro('1 2,50'), null);
  assert.strictEqual(F.leggiEuro('1 234,56'), 123456);
  assert.strictEqual(F.leggiEuro('12,50 €'), 1250);
});

test('euro scrive gli importi con le migliaia e il meno tipografico', () => {
  assert.strictEqual(F.euro(123456), '1.234,56 €');
  assert.strictEqual(F.euro(-4500), '−45,00 €');
  assert.strictEqual(F.euro(0), '0,00 €');
  assert.strictEqual(F.euro(5), '0,05 €');
  assert.strictEqual(F.euro(123456789), '1.234.567,89 €');
});

test('meseEsteso e giorno', () => {
  assert.strictEqual(F.meseEsteso('2026-12'), 'Dicembre 2026');
  assert.strictEqual(F.giorno('2026-12-08'), 'martedì 8 dicembre');
});
