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
      if (!/^\d{1,3}(\s\d{3})+(,\d{1,8})?$/.test(s)) return null;
      s = s.replace(/\s/g, '');
    }
    let n = null;
    let m;
    if (/^\d+$/.test(s)) n = Number(s);
    else if (/^[1-9]\d{0,2}(\.\d{3})+$/.test(s)) n = Number(s.replace(/\./g, ''));
    else if ((m = /^(\d+)\.(\d{1,8})$/.exec(s))) n = Number(m[1] + '.' + m[2]);
    else if ((m = /^(\d{1,3}(?:\.\d{3})+|\d+),(\d{1,8})$/.exec(s))) n = Number(m[1].replace(/\./g, '') + '.' + m[2]);
    if (n === null || !Number.isFinite(n) || n <= 0) return null;
    return n;
  }

  /** 1234.5 → "1.234,5"; 22.197 con 3 → "22,197". Senza zeri inutili in fondo; al massimo 6 decimali, o decimaliMax. */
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

  const TIPI_VOCE_RISPARMIO = [['fondo', 'Fondo pensione'], ['conto', 'Conto deposito o libretto'], ['polizza', 'Polizza o investimento']];
  /**
   * La risposta di /api/risparmi per la Home: ogni voce su una riga sua, con il tipo sotto il nome
   * (prima i fondi pensione, poi i conti deposito, poi le polizze: richiesta del 16/12/2026), poi ogni
   * titolo posseduto con il suo nome e la sigla (17/12/2026); null se non c'è nessun risparmio.
   * Se un titolo non ha il prezzo il programma toglie tutte le azioni dal totale: qui allora nessun
   * titolo mostra la cifra, così la somma delle righe resta uguale al totale.
   */
  function riassuntoRisparmi(r) {
    const voci = r.voci || [];
    const possedute = ((r.azioni && r.azioni.righe) || []).filter((x) => x.quantita !== 0);
    if (!voci.length && !possedute.length) return null;
    const oNull = (c) => (c === undefined ? null : c);
    const righe = [];
    for (const [tipo, sotto] of TIPI_VOCE_RISPARMIO) {
      for (const v of voci) {
        if (v.tipo === tipo) righe.push({ tipo, nome: v.nome, sotto, valore: oNull(v.valore), guadagno: oNull(v.guadagno), percento: oNull(v.percento) });
      }
    }
    const azioniNelTotale = possedute.length > 0 && oNull(r.azioni.valore) !== null;
    for (const t of possedute) {
      righe.push({
        tipo: 'azioni', nome: t.nome || t.sigla, sotto: 'Azione · ' + t.sigla, valore: azioniNelTotale ? oNull(t.valore) : null,
        guadagno: azioniNelTotale ? oNull(t.guadagno) : null, percento: azioniNelTotale ? oNull(t.percento) : null
      });
    }
    const senzaValore = voci.filter((v) => v.valore === null || v.valore === undefined).map((v) => v.nome);
    if (!azioniNelTotale) for (const t of possedute) senzaValore.push(t.nome || t.sigla);
    // Guadagno totale fatto come nella pagina Risparmi: voci con un valore, più le azioni intere
    // (compresi i titoli già venduti), confrontato con il versato alla stessa data.
    let versato = 0, guadagno = 0;
    for (const v of voci) if (oNull(v.valore) !== null) { versato += v.versatoAllaData || 0; guadagno += v.guadagno || 0; }
    const az = r.azioni;
    if (az && (az.righe || []).length && oNull(az.valore) !== null) { versato += az.pagatoNetto || 0; guadagno += az.guadagno || 0; }
    const totale = oNull(r.totale);
    return {
      righe, totale, senzaValore,
      guadagno: totale === null ? null : guadagno,
      percento: totale === null || versato <= 0 ? null : guadagno * 100 / versato
    };
  }

  /**
   * Il movimento di "Sposta soldi". da e a sono { tipo: 'conto' | 'risparmio', id, nome, portafoglio, carta }.
   * Tra conti: giroconto (cambiano i due saldi) o carico verso contanti e Satispay (spesa "da dividere").
   * Con un risparmio (18/12/2026): uno spostamento collegato, che conta in "Messi da parte" del mese
   * e nel versato del risparmio; il segno è quello del conto (meno se i soldi escono, più se tornano).
   */
  function movimentoSposta(da, a, centesimi, data, nota) {
    if (da.tipo === 'risparmio' && a.tipo === 'risparmio') throw new Error('Scegli almeno un conto');
    if (da.id === a.id) throw new Error('Scegli due conti diversi');
    const base = { data, centesimi: -centesimi, conto: da.id, nota, fonte: 'manuale' };
    if (a.tipo === 'risparmio') {
      return Object.assign(base, { tipo: 'spostamento', risparmio: a.id, descrizione: 'Messo da parte · ' + a.nome });
    }
    if (da.tipo === 'risparmio') {
      return Object.assign(base, { centesimi, conto: a.id, tipo: 'spostamento', risparmio: da.id, descrizione: 'Ripreso da ' + da.nome });
    }
    if (a.portafoglio && !da.portafoglio) {
      return Object.assign(base, { tipo: 'carico', portafoglio: a.id, descrizione: a.id === 'contanti' ? 'Prelievo' : 'Ricarica Satispay' });
    }
    return Object.assign(base, { tipo: 'giroconto', altroConto: a.id, descrizione: a.carta ? 'Pagamento ' + a.nome : da.nome + ' → ' + a.nome });
  }

  /** "Ripeti" in Sposta soldi (18/12/2026): dal movimento costruito da movimentoSposta al corpo per
   * POST /api/spostamenti-fissi. Il modello tiene solo i campi che servono a rifare lo spostamento. */
  function spostamentoFisso(m, frequenzaMesi, fine) {
    return {
      modello: {
        tipo: m.tipo, conto: m.conto, centesimi: m.centesimi,
        risparmio: m.risparmio || null, altroConto: m.altroConto || null, portafoglio: m.portafoglio || null,
        descrizione: m.descrizione || null, nota: m.nota || null
      },
      frequenzaMesi, inizio: m.data, fine: fine || null
    };
  }

  /** Spesa con la carta: provvisoria finché si importa il file della banca. Il file di Revolut non si
   * importa, quindi con Revolut la spesa è subito definitiva. */
  function spesaCarta(conto) {
    return conto === 'revolut'
      ? { provvisoria: false, nota: 'Con Revolut la spesa è subito definitiva.' }
      : { provvisoria: true, nota: 'Resta "provvisoria" finché non importi i movimenti della banca: allora le due righe si uniscono.' };
  }

  const Formato = { leggiEuro, leggiSaldo, leggiNumero, leggiPercentuale, riassuntoRisparmi, movimentoSposta, spostamentoFisso, spesaCarta, numero, euro, meseEsteso, giorno, breve, quando, MESI };
  if (typeof module !== 'undefined' && module.exports) module.exports = Formato;
  else radice.Formato = Formato;
})(this);
