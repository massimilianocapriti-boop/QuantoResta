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

  /** Un saldo: come leggiEuro, ma accetta lo zero (un conto vuoto) e il meno davanti (conto in rosso).
   *  undefined = casella vuota, null = cifra sbagliata. */
  function leggiSaldo(testo) {
    const t = String(testo === null || testo === undefined ? '' : testo).trim();
    if (!t) return undefined;
    const meno = /^[-−]/.test(t);
    const resto = t.replace(/^[-−]\s*/, '');
    if (/^(€\s*)?0+([.,]0{1,2})?(\s*€)?$/.test(resto)) return 0;
    const c = leggiEuro(resto);
    return c === null ? null : (meno ? -c : c);
  }

  /** Quote e quantità: "1,5" → 1.5; "1.234,567" → 1234.567; "0.5" → 0.5; "1.234" → 1234 (punto e 3 cifre = migliaia,
   *  ma "0.123" è 0,123). Fino a 6 decimali. Null se il testo non è un numero positivo. */
  /** Una percentuale come "2,75%" o "2,75": il simbolo % è facoltativo; lo zero vale 0; null = sbagliata. */
  function leggiPercentuale(testo) {
    if (testo === null || testo === undefined) return null;
    const s = String(testo).trim().replace(/\s*%$/, '');
    if (/^0+(?:[.,]0*)?$/.test(s)) return 0;
    return leggiNumero(s);
  }

  function leggiNumero(testo) {
    if (testo === null || testo === undefined) return null;
    let s = String(testo).trim();
    if (/\s/.test(s)) {
      if (!/^\d{1,3}(\s\d{3})+(,\d{1,6})?$/.test(s)) return null;
      s = s.replace(/\s/g, '');
    }
    let n = null;
    let m;
    if (/^\d+$/.test(s)) n = Number(s);
    else if (/^[1-9]\d{0,2}(\.\d{3})+$/.test(s)) n = Number(s.replace(/\./g, ''));
    else if ((m = /^(\d+)\.(\d{1,6})$/.exec(s))) n = Number(m[1] + '.' + m[2]);
    else if ((m = /^(\d{1,3}(?:\.\d{3})+|\d+),(\d{1,6})$/.exec(s))) n = Number(m[1].replace(/\./g, '') + '.' + m[2]);
    if (n === null || !Number.isFinite(n) || n <= 0) return null;
    return n;
  }

  /** 1234.5 → "1.234,5"; 22.197 con 3 → "22,197". Senza zeri inutili in fondo; al massimo 6 decimali. */
  function numero(n, decimaliMax) {
    const d = decimaliMax === undefined ? 6 : decimaliMax;
    const testo = Math.abs(Number(n) || 0).toFixed(d);
    const segno = Number(n) < 0 && Number(testo) !== 0 ? '−' : '';
    let [intera, dec] = testo.split('.');
    dec = (dec || '').replace(/0+$/, '');
    intera = intera.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
    return segno + intera + (dec ? ',' + dec : '');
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

  function giornoUtc(data) {
    const [a, m, g] = data.split('-').map(Number);
    return Date.UTC(a, m - 1, g) / 86400000;
  }

  /** Scadenza scritta in chiaro rispetto a oggi: "Domani", "Tra 12 giorni · 22 dic", "In ritardo di 5 giorni". */
  function quando(scadenza, oggi) {
    const n = giornoUtc(scadenza) - giornoUtc(oggi);
    if (n < 0) return { testo: 'In ritardo di ' + (-n) + (n === -1 ? ' giorno' : ' giorni'), stato: 'ritardo' };
    if (n === 0) return { testo: 'Oggi', stato: 'oggi' };
    if (n === 1) return { testo: 'Domani', stato: 'presto' };
    if (n <= 3) return { testo: 'Tra ' + n + ' giorni', stato: 'presto' };
    return { testo: 'Tra ' + n + ' giorni · ' + breve(scadenza), stato: '' };
  }

  const GRUPPI_RISPARMIO = [['fondo', 'Fondi pensione'], ['conto', 'Conti deposito e libretti'], ['polizza', 'Polizze e investimenti']];
  /**
   * La risposta di /api/risparmi raggruppata per la Home: una riga per tipo (fondi, conti deposito,
   * polizze, azioni possedute) con quante voci ha e la somma dei valori; null se non c'è nessun risparmio.
   */
  function riassuntoRisparmi(r) {
    const voci = r.voci || [];
    const possedute = ((r.azioni && r.azioni.righe) || []).filter((x) => x.quantita !== 0);
    if (!voci.length && !possedute.length) return null;
    const somma = (valori) => valori.reduce((t, v) => (v === null || v === undefined ? t : (t || 0) + v), null);
    const gruppi = [];
    for (const [tipo, nome] of GRUPPI_RISPARMIO) {
      const del = voci.filter((v) => v.tipo === tipo);
      if (del.length) gruppi.push({ tipo, nome, quante: del.length, valore: somma(del.map((v) => v.valore)) });
    }
    if (possedute.length) {
      const valore = r.azioni.valore === undefined ? null : r.azioni.valore;
      gruppi.push({ tipo: 'azioni', nome: 'Azioni', quante: possedute.length, valore });
    }
    const senzaValore = voci.filter((v) => v.valore === null || v.valore === undefined).map((v) => v.nome);
    if (possedute.length && (r.azioni.valore === null || r.azioni.valore === undefined)) senzaValore.push('Azioni');
    return { gruppi, totale: r.totale === undefined ? null : r.totale, senzaValore };
  }

  const Formato = { leggiEuro, leggiSaldo, leggiNumero, leggiPercentuale, riassuntoRisparmi, numero, euro, meseEsteso, giorno, breve, quando, MESI };
  if (typeof module !== 'undefined' && module.exports) module.exports = Formato;
  else radice.Formato = Formato;
})(this);
