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

test('quando: oggi, domani, tra N giorni e in ritardo', () => {
  assert.deepStrictEqual(F.quando('2026-12-10', '2026-12-10'), { testo: 'Oggi', stato: 'oggi' });
  assert.deepStrictEqual(F.quando('2026-12-11', '2026-12-10'), { testo: 'Domani', stato: 'presto' });
  assert.deepStrictEqual(F.quando('2026-12-13', '2026-12-10'), { testo: 'Tra 3 giorni', stato: 'presto' });
  assert.deepStrictEqual(F.quando('2026-12-22', '2026-12-10'), { testo: 'Tra 12 giorni · 22 dic', stato: '' });
  assert.deepStrictEqual(F.quando('2026-12-09', '2026-12-10'), { testo: 'In ritardo di 1 giorno', stato: 'ritardo' });
  assert.deepStrictEqual(F.quando('2026-12-05', '2026-12-10'), { testo: 'In ritardo di 5 giorni', stato: 'ritardo' });
  assert.deepStrictEqual(F.quando('2027-01-02', '2026-12-30'), { testo: 'Tra 3 giorni', stato: 'presto' });
});

test('leggiNumero capisce virgola e punto', () => {
  assert.strictEqual(F.leggiNumero('1,5'), 1.5);
  assert.strictEqual(F.leggiNumero('1.234,567'), 1234.567);
  assert.strictEqual(F.leggiNumero('0.5'), 0.5);
  assert.strictEqual(F.leggiNumero('1.234'), 1234);
  assert.strictEqual(F.leggiNumero('0.123'), 0.123);
  assert.strictEqual(F.leggiNumero('12.5'), 12.5);
  assert.strictEqual(F.leggiNumero(' 7 '), 7);
  assert.strictEqual(F.leggiNumero('0,000001'), 0.000001);
  assert.strictEqual(F.leggiNumero('1.234.567,5'), 1234567.5);
  assert.strictEqual(F.leggiNumero('1 234,5'), 1234.5);
});

test('leggiNumero rifiuta i testi non validi', () => {
  for (const t of ['abc', '', '0', '0,0', '-1', '1,2,3', '1,123456789', '1.123456789', '12 5', null, undefined]) {
    assert.strictEqual(F.leggiNumero(t), null, String(t));
  }
});

test('numero all\'italiana', () => {
  assert.strictEqual(F.numero(1234.5), '1.234,5');
  assert.strictEqual(F.numero(22.197, 3), '22,197');
  assert.strictEqual(F.numero(22.1974, 3), '22,197');
  assert.strictEqual(F.numero(10, 2), '10');
  assert.strictEqual(F.numero(1234567.891, 2), '1.234.567,89');
  assert.strictEqual(F.numero(-2.5), '−2,5');
  assert.strictEqual(F.numero(0.1 + 0.2), '0,3');
  assert.strictEqual(F.numero(-0.0000001), '0');
});

test('leggiSaldo accetta lo zero (un conto vuoto), il meno e la casella vuota', () => {
  assert.strictEqual(F.leggiSaldo('0'), 0);
  assert.strictEqual(F.leggiSaldo('0,00'), 0);
  assert.strictEqual(F.leggiSaldo('0.0'), 0);
  assert.strictEqual(F.leggiSaldo('€ 0'), 0);
  assert.strictEqual(F.leggiSaldo('-0'), 0);
  assert.strictEqual(F.leggiSaldo('2.345,67'), 234567);
  assert.strictEqual(F.leggiSaldo('-12,50'), -1250);
  assert.strictEqual(F.leggiSaldo('− 3'), -300);
  assert.strictEqual(F.leggiSaldo(''), undefined);
  assert.strictEqual(F.leggiSaldo('   '), undefined);
  assert.strictEqual(F.leggiSaldo('abc'), null);
  assert.strictEqual(F.leggiSaldo('0,001'), null);
});

test('leggiPercentuale accetta il simbolo % e lo zero', () => {
  assert.strictEqual(F.leggiPercentuale('2,75%'), 2.75);
  assert.strictEqual(F.leggiPercentuale('4,5 %'), 4.5);
  assert.strictEqual(F.leggiPercentuale('2.25'), 2.25);
  assert.strictEqual(F.leggiPercentuale('4'), 4);
  assert.strictEqual(F.leggiPercentuale('0%'), 0);
  assert.strictEqual(F.leggiPercentuale('0,00'), 0);
  assert.strictEqual(F.leggiPercentuale('%'), null);
  assert.strictEqual(F.leggiPercentuale('tre%'), null);
  assert.strictEqual(F.leggiPercentuale(''), null);
});

test('riassuntoRisparmi: ogni voce su una riga sua (fondi, conti deposito, polizze), poi ogni titolo posseduto, con il guadagno', () => {
  const r = F.riassuntoRisparmi({
    voci: [
      { nome: 'Fondo A', tipo: 'fondo', valore: 100000, versatoAllaData: 90000, guadagno: 10000, percento: 11.1 },
      { nome: 'Polizza B', tipo: 'polizza', valore: 30000, versatoAllaData: 32000, guadagno: -2000, percento: -6.25 },
      { nome: 'Fondo C', tipo: 'fondo', valore: 50000, versatoAllaData: 50000, guadagno: 0, percento: 0 },
      { nome: 'Libretto D', tipo: 'conto', valore: 20000, versatoAllaData: 19000, guadagno: 1000, percento: 5.26 }],
    azioni: { righe: [
      { nome: 'Titolo X', sigla: 'TX', quantita: 3, valore: 9000, guadagno: 1500, percento: 20 },
      { nome: 'Titolo venduto', sigla: 'TV', quantita: 0, valore: 0, guadagno: 500, percento: null }],
      valore: 9000, pagatoNetto: 7000, guadagno: 2000 },
    totale: 209000
  });
  assert.deepStrictEqual(r.righe, [
    { tipo: 'fondo', nome: 'Fondo A', sotto: 'Fondo pensione', valore: 100000, guadagno: 10000, percento: 11.1 },
    { tipo: 'fondo', nome: 'Fondo C', sotto: 'Fondo pensione', valore: 50000, guadagno: 0, percento: 0 },
    { tipo: 'conto', nome: 'Libretto D', sotto: 'Conto deposito o libretto', valore: 20000, guadagno: 1000, percento: 5.26 },
    { tipo: 'polizza', nome: 'Polizza B', sotto: 'Polizza o investimento', valore: 30000, guadagno: -2000, percento: -6.25 },
    { tipo: 'azioni', nome: 'Titolo X', sotto: 'Azione · TX', valore: 9000, guadagno: 1500, percento: 20 }]);
  assert.strictEqual(r.totale, 209000);
  // Come nella pagina Risparmi: il guadagno delle azioni comprende anche i titoli già venduti.
  assert.strictEqual(r.guadagno, 11000);
  assert.strictEqual(r.percento, 11000 * 100 / 198000);
  assert.deepStrictEqual(r.senzaValore, []);
});

test('riassuntoRisparmi: voci senza valore e niente risparmi', () => {
  const r = F.riassuntoRisparmi({
    voci: [
      { nome: 'Fondo A', tipo: 'fondo', valore: 1000, versatoAllaData: 800, guadagno: 200, percento: 25 },
      { nome: 'Fondo nuovo', tipo: 'fondo', valore: null, versatoAllaData: 500, guadagno: null, percento: null },
      { nome: 'Conto nuovo', tipo: 'conto', valore: null, versatoAllaData: 0, guadagno: null, percento: null }],
    azioni: { righe: [], valore: null, pagatoNetto: 0, guadagno: null },
    totale: 1000
  });
  assert.deepStrictEqual(r.righe, [
    { tipo: 'fondo', nome: 'Fondo A', sotto: 'Fondo pensione', valore: 1000, guadagno: 200, percento: 25 },
    { tipo: 'fondo', nome: 'Fondo nuovo', sotto: 'Fondo pensione', valore: null, guadagno: null, percento: null },
    { tipo: 'conto', nome: 'Conto nuovo', sotto: 'Conto deposito o libretto', valore: null, guadagno: null, percento: null }]);
  assert.strictEqual(r.totale, 1000);
  assert.strictEqual(r.guadagno, 200);
  assert.strictEqual(r.percento, 25);
  assert.deepStrictEqual(r.senzaValore, ['Fondo nuovo', 'Conto nuovo']);
  assert.strictEqual(F.riassuntoRisparmi({ voci: [], azioni: { righe: [{ quantita: 0 }], valore: null }, totale: null }), null);
});

test('riassuntoRisparmi: un titolo senza prezzo toglie tutte le azioni dal totale, come nella pagina Risparmi', () => {
  const r = F.riassuntoRisparmi({
    voci: [],
    azioni: { righe: [
      { nome: 'Titolo X', sigla: 'TX', quantita: 2, valore: 500, guadagno: 100, percento: 25 },
      { nome: '', sigla: 'TZ', quantita: 1, valore: null, guadagno: null, percento: null }],
      valore: null, pagatoNetto: 700, guadagno: null },
    totale: null
  });
  assert.deepStrictEqual(r.righe, [
    { tipo: 'azioni', nome: 'Titolo X', sotto: 'Azione · TX', valore: null, guadagno: null, percento: null },
    { tipo: 'azioni', nome: 'TZ', sotto: 'Azione · TZ', valore: null, guadagno: null, percento: null }]);
  assert.strictEqual(r.totale, null);
  assert.strictEqual(r.guadagno, null);
  assert.strictEqual(r.percento, null);
  assert.deepStrictEqual(r.senzaValore, ['Titolo X', 'TZ']);
});

test('leggiNumero accetta fino a 8 decimali (le frazioni di azioni, difetto del 17/12/2026)', () => {
  assert.strictEqual(F.leggiNumero('3,14159265'), 3.14159265);
  assert.strictEqual(F.leggiNumero('3.14159265'), 3.14159265);
  assert.strictEqual(F.leggiNumero('0,00000001'), 0.00000001);
  assert.strictEqual(F.leggiNumero('1 234,12345678'), 1234.12345678);
  assert.strictEqual(F.leggiNumero('1,123456789'), null);
  assert.strictEqual(F.numero(3.14159265, 8), '3,14159265');
});

test('movimentoSposta: tra due conti, verso una carta e verso un portafoglio', () => {
  const bper = { tipo: 'conto', id: 'bper', nome: 'Conto BPER', portafoglio: false, carta: false };
  const nexi = { tipo: 'conto', id: 'nexi', nome: 'Carta Nexi', portafoglio: false, carta: true };
  const rev = { tipo: 'conto', id: 'revolut', nome: 'Revolut', portafoglio: false, carta: false };
  const contanti = { tipo: 'conto', id: 'contanti', nome: 'Contanti', portafoglio: true, carta: false };
  const satispay = { tipo: 'conto', id: 'satispay', nome: 'Satispay', portafoglio: true, carta: false };
  assert.deepStrictEqual(F.movimentoSposta(bper, rev, 5000, '2027-01-10', null),
    { data: '2027-01-10', centesimi: -5000, conto: 'bper', nota: null, fonte: 'manuale', tipo: 'giroconto', altroConto: 'revolut', descrizione: 'Conto BPER → Revolut' });
  assert.deepStrictEqual(F.movimentoSposta(bper, nexi, 10000, '2027-01-10', 'saldo'),
    { data: '2027-01-10', centesimi: -10000, conto: 'bper', nota: 'saldo', fonte: 'manuale', tipo: 'giroconto', altroConto: 'nexi', descrizione: 'Pagamento Carta Nexi' });
  assert.deepStrictEqual(F.movimentoSposta(bper, contanti, 2000, '2027-01-10', null),
    { data: '2027-01-10', centesimi: -2000, conto: 'bper', nota: null, fonte: 'manuale', tipo: 'carico', portafoglio: 'contanti', descrizione: 'Prelievo' });
  assert.deepStrictEqual(F.movimentoSposta(bper, satispay, 2000, '2027-01-10', null),
    { data: '2027-01-10', centesimi: -2000, conto: 'bper', nota: null, fonte: 'manuale', tipo: 'carico', portafoglio: 'satispay', descrizione: 'Ricarica Satispay' });
  assert.throws(() => F.movimentoSposta(bper, bper, 100, '2027-01-10', null), /Scegli due conti diversi/);
});

test('movimentoSposta: verso un risparmio e da un risparmio (18/12/2026)', () => {
  const bper = { tipo: 'conto', id: 'bper', nome: 'Conto BPER', portafoglio: false, carta: false };
  const contanti = { tipo: 'conto', id: 'contanti', nome: 'Contanti', portafoglio: true, carta: false };
  const lib = { tipo: 'risparmio', id: 'ris-1', nome: 'Libretto di prova' };
  const fondo = { tipo: 'risparmio', id: 'ris-2', nome: 'Fondo di prova' };
  assert.deepStrictEqual(F.movimentoSposta(bper, lib, 10000, '2027-01-10', null),
    { data: '2027-01-10', centesimi: -10000, conto: 'bper', nota: null, fonte: 'manuale', tipo: 'spostamento', risparmio: 'ris-1', descrizione: 'Messo da parte · Libretto di prova' });
  assert.deepStrictEqual(F.movimentoSposta(lib, bper, 4000, '2027-01-11', 'per le vacanze'),
    { data: '2027-01-11', centesimi: 4000, conto: 'bper', nota: 'per le vacanze', fonte: 'manuale', tipo: 'spostamento', risparmio: 'ris-1', descrizione: 'Ripreso da Libretto di prova' });
  // Dai risparmi ai contanti non è un prelievo dal conto: è uno spostamento, senza spesa "da dividere".
  assert.strictEqual(F.movimentoSposta(lib, contanti, 1000, '2027-01-11', null).tipo, 'spostamento');
  assert.strictEqual(F.movimentoSposta(contanti, lib, 1000, '2027-01-11', null).tipo, 'spostamento');
  assert.throws(() => F.movimentoSposta(lib, fondo, 100, '2027-01-10', null), /Scegli almeno un conto/);
  assert.throws(() => F.movimentoSposta(lib, lib, 100, '2027-01-10', null), /Scegli almeno un conto/);
});

test('spesaCarta: Revolut subito definitiva, le altre carte provvisorie (18/12/2026)', () => {
  assert.deepStrictEqual(F.spesaCarta('revolut'), { provvisoria: false, nota: 'Con Revolut la spesa è subito definitiva.' });
  for (const c of ['bper', 'bpercredito', 'nexi'])
    assert.deepStrictEqual(F.spesaCarta(c), { provvisoria: true, nota: 'Resta "provvisoria" finché non importi i movimenti della banca: allora le due righe si uniscono.' });
});

test('spostamentoFisso: dal movimento di Sposta soldi al corpo per l\'API (18/12/2026)', () => {
  const bper = { tipo: 'conto', id: 'bper', nome: 'Conto BPER', portafoglio: false, carta: false };
  const fondo = { tipo: 'risparmio', id: 'r-prova', nome: 'Fondo di prova' };
  const rev = { tipo: 'conto', id: 'revolut', nome: 'Revolut', portafoglio: false, carta: false };
  assert.deepStrictEqual(F.spostamentoFisso(F.movimentoSposta(bper, fondo, 12345, '2027-01-05', null), 1, ''), {
    modello: { tipo: 'spostamento', conto: 'bper', centesimi: -12345, risparmio: 'r-prova', altroConto: null, portafoglio: null, descrizione: 'Messo da parte · Fondo di prova', nota: null },
    frequenzaMesi: 1, inizio: '2027-01-05', fine: null
  });
  const giro = F.spostamentoFisso(F.movimentoSposta(bper, rev, 5000, '2027-01-10', 'spese comuni'), 3, '2027-12-31');
  assert.deepStrictEqual(giro, {
    modello: { tipo: 'giroconto', conto: 'bper', centesimi: -5000, risparmio: null, altroConto: 'revolut', portafoglio: null, descrizione: 'Conto BPER → Revolut', nota: 'spese comuni' },
    frequenzaMesi: 3, inizio: '2027-01-10', fine: '2027-12-31'
  });
  assert.strictEqual('data' in giro.modello || 'fonte' in giro.modello || 'id' in giro.modello, false);
});
