// Importi e date in italiano. Script normale nel browser (window.Formato) e modulo per i test con Node.
(function (radice) {
  'use strict';

  const MESI = ['gennaio', 'febbraio', 'marzo', 'aprile', 'maggio', 'giugno', 'luglio', 'agosto',
    'settembre', 'ottobre', 'novembre', 'dicembre'];
  const GIORNI = ['domenica', 'lunedì', 'martedì', 'mercoledì', 'giovedì', 'venerdì', 'sabato'];

  function centesimi(intera, decimali) {
    const d = (decimali || '').padEnd(2, '0');
    return parseInt(intera, 10) * 100 + parseInt(d, 10);
  }

  /** "12,50" → 1250; "1.234,56" → 123456; "12.5" → 1250. Null se il testo non è un importo positivo. */
  function leggiEuro(testo) {
    if (testo === null || testo === undefined) return null;
    let s = String(testo).trim().replace(/^€\s*/, '').replace(/\s*€$/, '');
    // Spazi ammessi solo tra i gruppi delle migliaia ("1 234,56"): "12 50" non è 1.250 €.
    if (/\s/.test(s)) {
      if (!/^\d{1,3}(\s\d{3})+(,\d{1,2})?$/.test(s)) return null;
      s = s.replace(/\s/g, '');
    }
    let c = null;
    let m;
    if (/^\d+$/.test(s)) c = centesimi(s, '');
    else if (/^\d{1,3}(\.\d{3})+$/.test(s)) c = centesimi(s.replace(/\./g, ''), '');
    else if ((m = /^(\d+)\.(\d{1,2})$/.exec(s))) c = centesimi(m[1], m[2]);
    else if ((m = /^(\d{1,3}(?:\.\d{3})+|\d+),(\d{1,2})$/.exec(s))) c = centesimi(m[1].replace(/\./g, ''), m[2]);
    if (c === null || !Number.isSafeInteger(c) || c <= 0) return null;
    return c;
  }

  /** 123456 → "1.234,56 €"; -4500 → "−45,00 €" */
  function euro(cent) {
    const n = Math.round(Number(cent) || 0);
    const segno = n < 0 ? '−' : '';
    const a = Math.abs(n);
    const intera = String(Math.floor(a / 100)).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
    return segno + intera + ',' + String(a % 100).padStart(2, '0') + ' €';
  }

  /** "2026-12" → "Dicembre 2026" */
  function meseEsteso(mese) {
    const [a, m] = mese.split('-').map(Number);
    const nome = MESI[m - 1];
    return nome.charAt(0).toUpperCase() + nome.slice(1) + ' ' + a;
  }

  /** "2026-12-08" → "martedì 8 dicembre" */
  function giorno(data) {
    const [a, m, g] = data.split('-').map(Number);
    const settimana = new Date(Date.UTC(a, m - 1, g)).getUTCDay();
    return GIORNI[settimana] + ' ' + g + ' ' + MESI[m - 1];
  }

  /** "2026-12-08" → "8 dic" */
  function breve(data) {
    const [, m, g] = data.split('-').map(Number);
    return g + ' ' + MESI[m - 1].slice(0, 3);
  }

  const Formato = { leggiEuro, euro, meseEsteso, giorno, breve, MESI };
  if (typeof module !== 'undefined' && module.exports) module.exports = Formato;
  else radice.Formato = Formato;
})(this);
