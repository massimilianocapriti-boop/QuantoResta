// Quanto Resta — interfaccia del programma per il PC. Parla solo con /api/* del programma.
// Ogni testo che arriva dai dati va nella pagina con textContent (funzione el), mai come HTML.
'use strict';
(function () {
  const F = window.Formato;
  const $ = (s, r) => (r || document).querySelector(s);
  const CONTI = { bper: 'BPER', nexi: 'Nexi', paypal: 'PayPal', satispay: 'Satispay', contanti: 'Contanti' };
  const FREQUENZE = { 1: 'Ogni mese', 2: 'Ogni 2 mesi', 3: 'Ogni 3 mesi', 6: 'Ogni 6 mesi', 12: 'Ogni anno' };

  // ---------- utilità ----------
  function el(tag, attrs, ...figli) {
    const e = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs || {})) {
      if (v === null || v === undefined || v === false) continue;
      if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
      else if (k === 'class') e.className = v;
      else if (k === 'value') e.value = v;
      else e.setAttribute(k, v === true ? '' : v);
    }
    for (const f of figli.flat(Infinity)) {
      if (f === null || f === undefined || f === false) continue;
      e.append(f instanceof Node ? f : document.createTextNode(String(f)));
    }
    return e;
  }
  const NS = 'http://www.w3.org/2000/svg';
  function svg(tag, attrs, ...figli) {
    const e = document.createElementNS(NS, tag);
    for (const [k, v] of Object.entries(attrs || {})) {
      if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
      else e.setAttribute(k, v);
    }
    for (const f of figli) e.append(f instanceof Node ? f : document.createTextNode(String(f)));
    return e;
  }
  const due = (n) => String(n).padStart(2, '0');
  function oggi() { const d = new Date(); return d.getFullYear() + '-' + due(d.getMonth() + 1) + '-' + due(d.getDate()); }
  const meseDi = (data) => data.slice(0, 7);
  function meseDopo(mese, n) {
    const [a, m] = mese.split('-').map(Number);
    const d = new Date(a, m - 1 + n, 1);
    return d.getFullYear() + '-' + due(d.getMonth() + 1);
  }
  function giorniNelMese(mese) { const [a, m] = mese.split('-').map(Number); return new Date(a, m, 0).getDate(); }
  function aggiungiGiorni(data, n) {
    const [a, m, g] = data.split('-').map(Number);
    const d = new Date(a, m - 1, g + n);
    return d.getFullYear() + '-' + due(d.getMonth() + 1) + '-' + due(d.getDate());
  }

  // ---------- importi nascosti ----------
  let nascosti = localStorage.getItem('qr-nascondi-importi') === '1';
  /** Unica funzione che trasforma un importo in testo: rispetta il pulsante a occhio. */
  function soldi(c) { return nascosti ? '••••' : F.euro(c); }
  function cifra(c, classe) { return el('span', { class: 'cifra ' + (classe || '') }, soldi(c)); }
  function compatto(c) {
    if (nascosti) return '';
    return String(Math.round(c / 100)).replace(/\B(?=(\d{3})+(?!\d))/g, '.') + ' €';
  }
  function aggiornaOcchio() {
    const b = $('#occhio');
    b.setAttribute('aria-pressed', nascosti ? 'true' : 'false');
    b.title = nascosti ? 'Mostra gli importi' : 'Nascondi gli importi';
    $('.etichetta-occhio', b).textContent = nascosti ? 'Mostra importi' : 'Nascondi importi';
  }

  // ---------- comunicazione con il programma ----------
  let controlloRete = null;
  async function api(metodo, percorso, corpo) {
    let r;
    try {
      const opz = { method: metodo, headers: { 'X-QuantoResta': '1' } };
      if (corpo !== undefined) { opz.headers['Content-Type'] = 'application/json'; opz.body = JSON.stringify(corpo); }
      r = await fetch(percorso, opz);
    } catch (e) {
      erroreRete();
      throw new Error('Quanto Resta non risponde.');
    }
    const testo = await r.text();
    let dati = null;
    try { dati = testo ? JSON.parse(testo) : null; } catch (e) { dati = null; }
    if (!r.ok) throw new Error((dati && dati.errore) || ('Errore ' + r.status));
    return dati;
  }
  function erroreRete() {
    $('#barra-errore').hidden = false;
    if (controlloRete) return;
    controlloRete = setInterval(async () => {
      try {
        const r = await fetch('/api/stato', { headers: { 'X-QuantoResta': '1' } });
        if (!r.ok) return;
        clearInterval(controlloRete); controlloRete = null;
        $('#barra-errore').hidden = true;
        await caricaCategorie();
        mostra();
      } catch (e) { /* ancora chiuso */ }
    }, 4000);
  }

  // ---------- categorie ----------
  let categorie = [];
  async function caricaCategorie() { categorie = await api('GET', '/api/categorie'); }
  function nomeCategoria(id) {
    if (!id) return 'Da sistemare';
    const c = categorie.find((x) => x.id === id);
    return c ? c.nome : id;
  }
  const categorieScelte = () => categorie.filter((c) => !c.sistema);

  // ---------- avvisi e finestre ----------
  let timerAvviso = null;
  function avviso(testo, annulla) {
    const a = $('#avviso');
    a.replaceChildren(el('span', null, testo));
    if (annulla) a.append(el('button', { type: 'button', onclick: async () => { a.hidden = true; await annulla(); } }, 'Annulla'));
    a.hidden = false;
    clearTimeout(timerAvviso);
    timerAvviso = setTimeout(() => { a.hidden = true; }, 8000);
  }

  /** Apre una finestra con un modulo. salva() restituisce true per chiudere. */
  function finestra(titolo, contenuto, opz) {
    const errore = el('div', { class: 'campo-errore', role: 'alert' });
    const piede = el('div', { class: 'piede' });
    if (opz.elimina) piede.append(el('button', { type: 'button', class: 'pericolo', onclick: async () => { if (await opz.elimina()) d.close(); } }, opz.etichettaElimina || 'Elimina'), el('span', { class: 'spazio' }));
    piede.append(
      el('button', { type: 'button', class: 'secondario', onclick: () => d.close() }, 'Annulla'),
      el('button', { type: 'submit', class: 'principale' }, opz.etichettaSalva || 'Salva'));
    const form = el('form', { novalidate: true }, el('h2', null, titolo), contenuto, errore, piede);
    const d = el('dialog', null, form);
    form.addEventListener('submit', async (ev) => {
      ev.preventDefault();
      errore.textContent = '';
      try { if (await opz.salva(errore)) d.close(); }
      catch (e) { errore.textContent = e.message; }
    });
    d.addEventListener('close', () => d.remove());
    document.body.append(d);
    d.showModal();
    const primo = form.querySelector('[autofocus]');
    if (primo) primo.focus();
    return d;
  }

  function segmenti(opzioni, scelto, cambia) {
    const box = el('div', { class: 'segmenti', role: 'group' });
    const disegna = () => {
      box.replaceChildren(...opzioni.map(([v, t]) => el('button', {
        type: 'button', class: v === scelto ? 'scelto' : '', 'aria-pressed': v === scelto ? 'true' : 'false',
        onclick: () => { scelto = v; disegna(); cambia(v); }
      }, t)));
    };
    disegna();
    return box;
  }

  // ---------- navigazione ----------
  let meseScelto = meseDi(oggi());
  let annoScelto = Number(oggi().slice(0, 4));
  let cercato = '';
  let giro = 0;
  const viste = { mese: vistaMese, movimenti: vistaMovimenti, pagamenti: vistaPagamenti, anno: vistaAnno, impostazioni: vistaImpostazioni };

  async function mostra() {
    const nome = viste[location.hash.slice(1)] ? location.hash.slice(1) : 'mese';
    document.querySelectorAll('.schede a').forEach((a) => a.classList.toggle('attiva', a.dataset.vista === nome));
    const mio = ++giro;
    try {
      const contenuto = await viste[nome]();
      if (mio === giro) $('#vista').replaceChildren(contenuto);
    } catch (e) {
      if (mio === giro) $('#vista').replaceChildren(el('p', { class: 'vuoto' }, e.message));
    }
  }

  function navMese(titolo, indietro, avanti, extra) {
    return el('div', { class: 'navmese' },
      el('button', { type: 'button', class: 'freccia', title: 'Prima', 'aria-label': 'Prima', onclick: indietro }, '‹'),
      el('h1', null, titolo),
      el('button', { type: 'button', class: 'freccia', title: 'Dopo', 'aria-label': 'Dopo', onclick: avanti }, '›'),
      el('span', { class: 'spazio' }),
      extra);
  }
  function cambiaMese(n) { meseScelto = meseDopo(meseScelto, n); mostra(); }
  function tornaAOggi() {
    return meseScelto === meseDi(oggi()) ? null
      : el('button', { type: 'button', class: 'link', onclick: () => { meseScelto = meseDi(oggi()); mostra(); } }, 'Torna a questo mese');
  }

  // ---------- vista Mese ----------
  async function vistaMese() {
    const r = await api('GET', '/api/mese?m=' + meseScelto);
    const meseOggi = meseDi(oggi());
    const passato = meseScelto < meseOggi, futuro = meseScelto > meseOggi;

    let dettaglio;
    if (passato) dettaglio = 'Mese chiuso';
    else if (futuro) dettaglio = 'Previsione: il mese non è ancora iniziato';
    else if (r.tiRestano < 0) dettaglio = 'Hai già superato quello che entra questo mese';
    else dettaglio = 'fino al ' + giorniNelMese(meseScelto) + ' · ' + soldi(r.alGiorno) + ' al giorno';

    const riquadro = el('section', { class: 'scheda resta' + (r.tiRestano < 0 ? ' rosso' : '') },
      el('div', { class: 'etichetta' }, passato ? 'Ti sono rimasti' : 'Ti restano'),
      el('div', { class: 'grande' }, soldi(r.tiRestano)),
      el('div', { class: 'dettaglio' }, dettaglio),
      r.speseImportateFino ? el('div', { class: 'importate' + (r.importazioneVecchia ? ' vecchia' : '') },
        'Spese importate fino al ' + F.breve(r.speseImportateFino)) : null);

    const messi = r.spostati > 0 && r.spostati < r.quota
      ? [el('span', { class: 'cifra' }, soldi(r.spostati) + ' di ' + soldi(r.quota))]
      : [cifra(-r.messiDaParte)];
    const righe = el('section', { class: 'scheda righe' },
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Entrate (busta)', r.entrateStimate ? el('span', { class: 'stima', title: 'La busta di questo mese non è ancora arrivata: uso il netto del mese prima' }, 'stima') : null), cifra(r.entrate, 'piu')),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Messi da parte'), ...messi),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Già spesi'), cifra(-r.spese)),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Ancora da pagare',
        r.daPagareVoci.length ? el('div', { class: 'nota' }, r.daPagareVoci.map((v) =>
          v.nome + ' (' + F.breve(v.scadenza) + (v.inRitardo ? ', in ritardo' : '') + ')').join(' · ')) : null),
        cifra(-r.daPagare)));

    const conConfronto = r.categorie.some((c) => c.solito !== null);
    const massimo = Math.max(1, ...r.categorie.map((c) => Math.max(c.speso, c.solito || 0)));
    const confronto = r.categorie.length === 0
      ? el('p', { class: 'vuoto' }, 'Ancora nessuna spesa in questo mese.')
      : el('section', { class: 'scheda righe confronto' }, r.categorie.map((c) => {
        let variazione = '—', classe = '';
        if (c.variazionePercento !== null) {
          variazione = (c.variazionePercento > 0 ? '+' : c.variazionePercento < 0 ? '−' : '') + Math.abs(c.variazionePercento) + '%';
          if (c.evidenzia) classe = c.variazionePercento > 0 ? 'su' : 'giu';
        }
        return el('div', { class: 'riga' },
          el('span', { class: 'nome' }, c.nome),
          el('span', { class: 'barretta', 'aria-hidden': 'true' }, el('i', { style: 'width:' + Math.round(100 * Math.max(0, c.speso) / massimo) + '%' })),
          cifra(c.speso),
          el('span', { class: 'variazione ' + classe }, variazione, c.evidenzia && c.variazionePercento > 0 ? ' ◀' : ''),
          el('span', { class: 'solito' }, c.solito === null ? '' : 'di solito ' + soldi(c.solito)));
      }));

    return el('div', null,
      navMese(F.meseEsteso(meseScelto), () => cambiaMese(-1), () => cambiaMese(1), tornaAOggi()),
      riquadro, righe,
      el('h2', null, passato ? 'Il mese rispetto al solito' : 'Questo mese rispetto al solito'),
      !conConfronto && r.categorie.length ? el('p', { class: 'sotto' }, 'Il confronto compare quando ci sono almeno due mesi di spese.') : null,
      confronto,
      el('div', { class: 'azioni' }, el('button', { type: 'button', class: 'principale grande-piu', onclick: () => apriSpesa() }, '+ Spesa')));
  }

  // ---------- scelta "È il pagamento di…" ----------
  /** Select dei pagamenti fissi; restituisce null se non ce ne sono. */
  function sceltaPagamento(ricorrenti, scelto, cambia) {
    if (!ricorrenti.length && !scelto) return null;
    const s = el('select', { 'aria-label': 'È il pagamento di' }, el('option', { value: '' }, '— Nessuno —'),
      ricorrenti.map((r) => el('option', { value: r.id, selected: r.id === scelto },
        r.nome + (r.prossimaScadenza ? ' · scadenza ' + F.breve(r.prossimaScadenza) : ''))));
    if (cambia) s.addEventListener('change', () => cambia(ricorrenti.find((r) => r.id === s.value) || null));
    return s;
  }

  // ---------- nuova spesa ----------
  async function categoriePiuUsate() {
    const o = oggi();
    const mesi = [0, -1, -2, -3].map((n) => meseDopo(meseDi(o), n));
    const elenchi = await Promise.all(mesi.map((m) => api('GET', '/api/movimenti?m=' + m)));
    const limite = aggiungiGiorni(o, -90);
    const conta = {};
    for (const m of elenchi.flat()) if (m.categoria && m.data >= limite) conta[m.categoria] = (conta[m.categoria] || 0) + 1;
    const tutte = categorieScelte();
    const usate = tutte.filter((c) => conta[c.id]).sort((a, b) => conta[b.id] - conta[a.id]).slice(0, 6);
    return usate.concat(tutte.filter((c) => !usate.includes(c)));
  }

  async function apriSpesa() {
    const [ordine, ricorrenti] = await Promise.all([categoriePiuUsate(), api('GET', '/api/ricorrenti')]);
    let modo = 'contanti', conto = 'bper', categoria = null;
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', placeholder: '0,00', autofocus: true, 'aria-label': 'Importo in euro' });
    const data = el('input', { type: 'date', value: oggi(), max: aggiungiGiorni(oggi(), 366) });
    const descrizione = el('input', { type: 'text', placeholder: 'Es. mercato, pizzeria, parrucchiere', maxlength: '120' });
    const nota = el('input', { type: 'text', placeholder: 'Facoltativa', maxlength: '200' });
    const gettoni = el('div', { class: 'gettoni' });
    const disegnaGettoni = () => gettoni.replaceChildren(...ordine.map((c) => el('button', {
      type: 'button', class: c.id === categoria ? 'scelto' : '', 'aria-pressed': c.id === categoria ? 'true' : 'false',
      onclick: () => { categoria = categoria === c.id ? null : c.id; disegnaGettoni(); }
    }, c.nome)));
    disegnaGettoni();
    const bloccoConto = el('div', { hidden: true }, el('label', null, 'Carta'), segmenti([['bper', 'BPER'], ['nexi', 'Nexi']], conto, (v) => { conto = v; }),
      el('p', { class: 'sotto' }, 'Resta "provvisoria" finché non importi i movimenti della banca: allora le due righe si uniscono.'));
    const bloccoCategoria = el('div', null, el('label', null, 'Categoria'), gettoni);
    const pagamento = sceltaPagamento(ricorrenti, null, (r) => {
      if (!r) return;
      if (!importo.value.trim()) importo.value = F.euro(r.importoPrevisto).replace(' €', '');
      if (!categoria && r.categoria) { categoria = r.categoria; disegnaGettoni(); }
      if (!descrizione.value.trim()) descrizione.value = r.nome;
    });
    const bloccoPagamento = pagamento ? el('div', null, el('label', null, 'È il pagamento di (bollette, rate…)'), pagamento) : null;
    let dlg = null;
    const scegliModo = (v) => {
      modo = v;
      if (dlg) dlg.querySelector('h2').textContent = v === 'entrata' ? 'Nuova entrata' : 'Nuova spesa';
      bloccoConto.hidden = v !== 'carta';
      bloccoCategoria.hidden = v === 'entrata';
      if (bloccoPagamento) bloccoPagamento.hidden = v === 'entrata';
    };
    const contenuto = el('div', null,
      segmenti([['contanti', 'Contanti'], ['carta', 'Carta'], ['entrata', 'Entrata']], modo, scegliModo),
      el('label', null, 'Importo'), importo,
      bloccoConto, bloccoCategoria, bloccoPagamento,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Data'), data),
        el('div', null, el('label', null, 'Descrizione'), descrizione)),
      el('label', null, 'Nota'), nota);
    dlg = finestra('Nuova spesa', contenuto, {
      salva: async (errore) => {
        const c = F.leggiEuro(importo.value);
        if (c === null) { errore.textContent = 'Importo non valido'; importo.focus(); return false; }
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const m = { data: data.value, descrizione: descrizione.value.trim() || null, nota: nota.value.trim() || null, fonte: 'manuale' };
        if (modo === 'contanti') Object.assign(m, { tipo: 'portafoglio', portafoglio: 'contanti', conto: 'contanti', centesimi: -c, categoria });
        else if (modo === 'carta') Object.assign(m, { tipo: 'spesa', provvisorio: true, conto, centesimi: -c, categoria });
        else Object.assign(m, { tipo: 'entrata', conto: 'bper', centesimi: c, categoria: null });
        if (modo !== 'entrata' && pagamento && pagamento.value) m.ricorrente = pagamento.value;
        if (!m.descrizione) m.descrizione = modo === 'entrata' ? 'Entrata' : (categoria ? nomeCategoria(categoria) : (modo === 'contanti' ? 'Spesa in contanti' : 'Spesa con la carta'));
        await api('POST', '/api/movimenti', m);
        avviso(modo === 'entrata' ? 'Entrata salvata' : 'Spesa salvata');
        mostra();
        return true;
      }
    });
  }

  // ---------- modifica di un movimento ----------
  async function apriMovimento(m) {
    const daBusta = m.fonte === 'busta';
    const conCategoria = m.tipo === 'spesa' || m.tipo === 'portafoglio';
    const ricorrenti = conCategoria ? await api('GET', '/api/ricorrenti') : [];
    const pagamento = conCategoria ? sceltaPagamento(ricorrenti, m.ricorrente, null) : null;
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', value: F.euro(Math.abs(m.centesimi)).replace(' €', ''), disabled: daBusta });
    const data = el('input', { type: 'date', value: m.data, disabled: daBusta });
    const descrizione = el('input', { type: 'text', value: m.descrizione || '', maxlength: '120', disabled: daBusta });
    const nota = el('input', { type: 'text', value: m.nota || '', maxlength: '200' });
    const scelta = el('select', null, el('option', { value: '' }, '— Da sistemare —'),
      categorieScelte().map((c) => el('option', { value: c.id, selected: c.id === m.categoria }, c.nome)));
    const impara = el('input', { type: 'checkbox' });
    const testoRegola = el('input', { type: 'text', value: m.descrizione || '', maxlength: '80', 'aria-label': 'Testo da riconoscere' });
    const contenuto = el('div', null,
      el('p', { class: 'sotto' }, F.giorno(m.data), ' · ', CONTI[m.conto] || m.conto, m.provvisorio ? ' · provvisoria' : ''),
      el('label', null, 'Importo'), importo,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Data'), data),
        el('div', null, el('label', null, 'Descrizione'), descrizione)),
      conCategoria ? [el('label', null, 'Categoria'), scelta,
        el('label', { class: 'spunta' }, impara, 'Usa questa categoria anche per i prossimi movimenti che contengono:'), testoRegola,
        pagamento ? [el('label', null, 'È il pagamento di (bollette, rate…)'), pagamento] : null] : null,
      el('label', null, 'Nota'), nota,
      daBusta ? el('p', { class: 'sotto' }, 'Importo e data vengono dalla busta paga.') : null);
    finestra('Modifica', contenuto, {
      salva: async (errore) => {
        const c = F.leggiEuro(importo.value);
        if (c === null) { errore.textContent = 'Importo non valido'; return false; }
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const nuovo = Object.assign({}, m, {
          centesimi: (m.centesimi < 0 ? -1 : 1) * c, data: data.value,
          descrizione: descrizione.value.trim() || m.descrizione, nota: nota.value.trim() || null
        });
        if (conCategoria) {
          nuovo.categoria = scelta.value || null;
          if (pagamento && (pagamento.value || null) !== (m.ricorrente || null)) {
            nuovo.ricorrente = pagamento.value || null;
            nuovo.scadenza = null;
          }
          if (impara.checked) {
            if (!nuovo.categoria) { errore.textContent = 'Scegli prima una categoria'; return false; }
            if (!testoRegola.value.trim()) { errore.textContent = 'Scrivi il testo da riconoscere'; return false; }
            nuovo.imparaRegola = testoRegola.value.trim();
          }
        }
        await api('POST', '/api/movimenti', nuovo);
        avviso('Salvato');
        mostra();
        return true;
      },
      elimina: async () => {
        await api('DELETE', '/api/movimenti/' + encodeURIComponent(m.id));
        avviso('Eliminato', async () => { await api('POST', '/api/movimenti/' + encodeURIComponent(m.id) + '/ripristina'); mostra(); });
        mostra();
        return true;
      }
    });
  }

  // ---------- vista Movimenti ----------
  function etichettaTipo(m) {
    switch (m.tipo) {
      case 'stipendio': return 'Stipendio';
      case 'entrata': return 'Entrata';
      case 'spostamento': return m.centesimi < 0 ? 'Messo da parte' : 'Ripreso dai risparmi';
      case 'carico': return m.portafoglio === 'satispay' ? 'Ricarica Satispay' : 'Prelievo';
      case 'giroconto': return 'Giroconto';
      default: return nomeCategoria(m.categoria);
    }
  }
  function rigaMovimento(m, evidenzia) {
    const entrata = m.centesimi > 0;
    const titolo = m.descrizione || etichettaTipo(m);
    const tipo = etichettaTipo(m) === titolo ? '' : etichettaTipo(m) + ' · ';
    return el('button', { type: 'button', class: 'mov' + (evidenzia ? ' da-sistemare' : ''), onclick: () => apriMovimento(m).catch((e) => avviso(e.message)) },
      el('span', { class: 'desc' },
        el('b', null, titolo),
        el('span', null, tipo, CONTI[m.conto] || m.conto,
          m.provvisorio ? el('span', { class: 'etichetta-piccola avviso-e' }, 'provvisoria') : null,
          m.ricorrente ? el('span', { class: 'etichetta-piccola' }, 'pagamento fisso') : null,
          m.nota ? ' · ' + m.nota : null)),
      cifra(m.centesimi, entrata ? 'piu' : 'meno'));
  }
  function perGiorno(elenco) {
    const out = [];
    let ultimo = null;
    for (const m of elenco) {
      if (m.data !== ultimo) { out.push(el('div', { class: 'giorno-titolo' }, F.giorno(m.data))); ultimo = m.data; }
      out.push(rigaMovimento(m));
    }
    return out;
  }

  async function vistaMovimenti() {
    const campo = el('input', { type: 'search', placeholder: 'Cerca in tutti i mesi (es. esselunga)', value: cercato, 'aria-label': 'Cerca' });
    let attesa = null;
    campo.addEventListener('input', () => { clearTimeout(attesa); attesa = setTimeout(() => { cercato = campo.value.trim(); mostra().then(() => { const c = $('#vista input[type=search]'); if (c) { c.focus(); c.setSelectionRange(c.value.length, c.value.length); } }); }, 350); });
    const piu = el('button', { type: 'button', class: 'principale', onclick: () => apriSpesa() }, '+ Spesa');
    if (cercato) {
      const trovati = await api('GET', '/api/movimenti?q=' + encodeURIComponent(cercato));
      return el('div', null,
        el('div', { class: 'cerca' }, campo, el('button', { type: 'button', class: 'secondario', onclick: () => { cercato = ''; mostra(); } }, 'Torna al mese')),
        el('h2', null, 'Risultati per «' + cercato + '»' + (trovati.length >= 200 ? ' (i primi 200)' : '')),
        trovati.length ? perGiorno(trovati) : el('p', { class: 'vuoto' }, 'Nessun movimento trovato.'));
    }
    const [daSistemare, elenco] = await Promise.all([api('GET', '/api/da-sistemare'), api('GET', '/api/movimenti?m=' + meseScelto)]);
    return el('div', null,
      navMese(F.meseEsteso(meseScelto), () => cambiaMese(-1), () => cambiaMese(1), [tornaAOggi(), piu]),
      el('div', { class: 'cerca' }, campo),
      daSistemare.length ? [
        el('h2', null, 'Da sistemare (' + daSistemare.length + ')'),
        el('p', { class: 'sotto' }, 'Spese senza categoria: aprile e scegli dove metterle.'),
        daSistemare.map((m) => rigaMovimento(m, true))] : null,
      el('h2', null, 'Movimenti di ' + F.meseEsteso(meseScelto).toLowerCase()),
      elenco.length ? perGiorno(elenco) : el('p', { class: 'vuoto' }, 'Nessun movimento in questo mese. Usa "+ Spesa" per segnare una spesa in contanti.'));
  }

  // ---------- vista Pagamenti ----------
  const ignorati = () => { try { return JSON.parse(localStorage.getItem('qr-suggerimenti-ignorati') || '[]'); } catch (e) { return []; } };

  async function vistaPagamenti() {
    const [elenco, suggeriti] = await Promise.all([api('GET', '/api/ricorrenti'), api('GET', '/api/ricorrenti/suggerimenti')]);
    const o = oggi(), fineMese = meseDi(o) + '-' + due(giorniNelMese(meseDi(o)));
    const righe = elenco.map((r) => {
      let stato;
      if (!r.prossimaScadenza) stato = el('span', { class: 'stato-pag pagato' }, 'Finito');
      else if (r.prossimaScadenza < o) stato = el('span', { class: 'stato-pag ritardo' }, 'In ritardo');
      else if (r.prossimaScadenza > fineMese) stato = el('span', { class: 'stato-pag pagato' }, 'Pagato questo mese');
      else stato = el('span', { class: 'stato-pag dapagare' }, 'Da pagare');
      return el('button', { type: 'button', class: 'mov', onclick: () => apriRicorrente(r) },
        el('span', { class: 'desc' },
          el('b', null, r.nome),
          el('span', null, FREQUENZE[r.frequenzaMesi] || '', r.prossimaScadenza ? ' · prossimo ' + F.breve(r.prossimaScadenza) : '',
            r.categoria ? ' · ' + nomeCategoria(r.categoria) : '')),
        stato,
        el('span', { class: 'cifra' }, r.variabile ? 'circa ' : '', soldi(r.importoPrevisto)));
    });
    const via = ignorati();
    const proposti = suggeriti.filter((s) => !via.includes(s.testo));
    return el('div', null,
      el('div', { class: 'navmese titolo' }, el('h1', null, 'Rate e contratti'), el('span', { class: 'spazio' }),
        el('button', { type: 'button', class: 'principale', onclick: () => apriRicorrente(null) }, '+ Aggiungi pagamento')),
      el('p', { class: 'sotto' }, 'Bollette, rate, abbonamenti: quelli non ancora pagati entrano in "Ancora da pagare" del mese.'),
      righe.length ? righe : el('p', { class: 'vuoto' }, 'Nessun pagamento fisso. Aggiungi luce, gas, telefono, assicurazioni, abbonamenti e rate.'),
      proposti.length ? [
        el('h2', null, 'Suggeriti'),
        el('p', { class: 'sotto' }, 'Spese che si ripetono ogni mese: vuoi seguirle tra i pagamenti fissi?'),
        proposti.map((s) => el('div', { class: 'mov' },
          el('span', { class: 'desc' }, el('b', null, s.nome), el('span', null, 'Ogni mese · ultima il ' + F.breve(s.inizio))),
          cifra(s.centesimi),
          el('button', { type: 'button', class: 'link', onclick: () => apriRicorrente(Object.assign({}, s, { inizio: aggiungiMesiData(s.inizio, 1) })) }, 'Aggiungi'),
          el('button', { type: 'button', class: 'link', onclick: () => { localStorage.setItem('qr-suggerimenti-ignorati', JSON.stringify(ignorati().concat([s.testo]))); mostra(); } }, 'Ignora')))] : null);
  }
  function aggiungiMesiData(data, n) {
    const [a, m, g] = data.split('-').map(Number);
    const ultimo = new Date(a, m - 1 + n + 1, 0).getDate();
    const d = new Date(a, m - 1 + n, Math.min(g, ultimo));
    return d.getFullYear() + '-' + due(d.getMonth() + 1) + '-' + due(d.getDate());
  }

  function apriRicorrente(r) {
    const nuovo = !r || !r.id;
    r = r || { frequenzaMesi: 1, tolleranzaPercento: 0, inizio: oggi() };
    const nome = el('input', { type: 'text', value: r.nome || '', maxlength: '80', autofocus: true, placeholder: 'Es. Luce, Rata auto, Netflix' });
    const importo = el('input', { type: 'text', inputmode: 'decimal', value: r.centesimi ? F.euro(r.centesimi).replace(' €', '') : '', placeholder: '0,00' });
    const variabile = el('input', { type: 'checkbox', checked: !!r.variabile });
    const frequenza = el('select', null, Object.entries(FREQUENZE).map(([v, t]) => el('option', { value: v, selected: Number(v) === r.frequenzaMesi }, t)));
    const inizio = el('input', { type: 'date', value: r.inizio || oggi() });
    const tipoFine = r.fine ? 'data' : r.rate > 0 ? 'rate' : 'mai';
    const fine = el('select', null,
      el('option', { value: 'mai', selected: tipoFine === 'mai' }, 'Nessuna fine'),
      el('option', { value: 'data', selected: tipoFine === 'data' }, 'Fino a una data'),
      el('option', { value: 'rate', selected: tipoFine === 'rate' }, 'Numero di rate'));
    const dataFine = el('input', { type: 'date', value: r.fine || '' });
    const rate = el('input', { type: 'number', min: '1', max: '600', value: r.rate > 0 ? String(r.rate) : '' });
    const aggiornaFine = () => { dataFine.hidden = fine.value !== 'data'; rate.hidden = fine.value !== 'rate'; };
    fine.addEventListener('change', aggiornaFine);
    aggiornaFine();
    const categoria = el('select', null, el('option', { value: '' }, '—'),
      categorieScelte().map((c) => el('option', { value: c.id, selected: c.id === r.categoria }, c.nome)));
    const testo = el('input', { type: 'text', value: r.testo || '', maxlength: '80', placeholder: 'Es. ENEL: il testo che compare nel movimento della banca' });
    const conto = el('select', null, el('option', { value: '' }, 'Qualsiasi'),
      Object.entries(CONTI).map(([v, t]) => el('option', { value: v, selected: v === r.conto }, t)));
    let tolleranzaToccata = !nuovo;
    const tolleranza = el('input', { type: 'number', min: '0', max: '100', value: String(r.tolleranzaPercento || 0), oninput: () => { tolleranzaToccata = true; } });
    variabile.addEventListener('change', () => { if (!tolleranzaToccata) tolleranza.value = variabile.checked ? '20' : '0'; });
    if (nuovo && r.variabile && !r.tolleranzaPercento) tolleranza.value = '20';

    const contenuto = el('div', null,
      el('label', null, 'Nome'), nome,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Importo previsto'), importo, el('label', { class: 'spunta' }, variabile, 'Cambia ogni volta (bollette)')),
        el('div', null, el('label', null, 'Categoria'), categoria)),
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Quanto spesso'), frequenza),
        el('div', null, el('label', null, 'Primo pagamento'), inizio)),
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Fine'), fine),
        el('div', null, el('label', null, ' '), dataFine, rate)),
      el('label', null, 'Come riconoscerlo tra i movimenti'), testo,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Conto'), conto),
        el('div', null, el('label', null, 'Tolleranza sull\'importo (%)'), tolleranza)));
    finestra(nuovo ? 'Nuovo pagamento fisso' : 'Modifica pagamento', contenuto, {
      salva: async (errore) => {
        const c = F.leggiEuro(importo.value);
        if (!nome.value.trim()) { errore.textContent = 'Scrivi il nome'; return false; }
        if (c === null) { errore.textContent = 'Importo non valido'; return false; }
        const dati = Object.assign({}, r, {
          nome: nome.value.trim(), centesimi: c, variabile: variabile.checked, frequenzaMesi: Number(frequenza.value),
          inizio: inizio.value, fine: fine.value === 'data' ? (dataFine.value || null) : null,
          rate: fine.value === 'rate' ? Number(rate.value) || 0 : 0,
          categoria: categoria.value || null, testo: testo.value.trim() || null, conto: conto.value || null,
          tolleranzaPercento: Number(tolleranza.value) || 0
        });
        delete dati.prossimaScadenza; delete dati.importoPrevisto;
        if (fine.value === 'data' && !dati.fine) { errore.textContent = 'Scegli la data di fine'; return false; }
        if (fine.value === 'rate' && dati.rate < 1) { errore.textContent = 'Scrivi quante rate'; return false; }
        await api('POST', '/api/ricorrenti', dati);
        avviso('Pagamento salvato');
        mostra();
        return true;
      },
      elimina: nuovo ? null : async () => {
        if (!confirm('Eliminare «' + r.nome + '» dai pagamenti fissi?')) return false;
        await api('DELETE', '/api/ricorrenti/' + encodeURIComponent(r.id));
        avviso('Pagamento eliminato');
        mostra();
        return true;
      }
    });
  }

  // ---------- vista Anno ----------
  function scalaBella(massimo) {
    if (massimo <= 0) return { top: 100000, passo: 25000 };
    const grezzo = massimo / 4;
    const p = Math.pow(10, Math.floor(Math.log10(grezzo)));
    const passo = [1, 2, 2.5, 5, 10].map((k) => k * p).find((s) => s >= grezzo);
    return { top: passo * Math.ceil(massimo / passo), passo };
  }

  /** Il risparmio vero di un mese, oppure perché non c'è. */
  function testoRisparmio(m) {
    if (m.risparmioVero !== null) return soldi(m.risparmioVero);
    if (m.stato === 'in-corso') return 'mese in corso';
    if (!m.seguito) return 'spese non segnate';
    if (m.entrateStimate) return 'busta mancante';
    return '—';
  }

  function graficoAnno(mesi) {
    const W = 720, H = 270, sx = 64, dx = 8, su = 12, giu = 26;
    const larg = W - sx - dx, alt = H - su - giu;
    mesi = mesi.map((m) => m.stato === 'futuro' ? Object.assign({}, m, { entrate: 0, spese: 0 }) : m);
    const massimo = Math.max(...mesi.map((m) => Math.max(m.entrate, m.spese)));
    const { top, passo } = scalaBella(massimo);
    const y = (v) => su + alt - (Math.max(0, v) / top) * alt;
    const gruppo = larg / 12;
    const barra = Math.min(16, (gruppo - 12) / 2);
    const g = svg('svg', { viewBox: '0 0 ' + W + ' ' + H, role: 'img', 'aria-label': 'Entrate e spese mese per mese' });
    for (let v = 0; v <= top + 1; v += passo) {
      g.append(svg('line', { class: v === 0 ? 'base' : 'asse', x1: sx, x2: W - dx, y1: y(v), y2: y(v) }));
      g.append(svg('text', { x: sx - 8, y: y(v) + 4, 'text-anchor': 'end' }, compatto(v)));
    }
    const colonna = (x, h, colore) => {
      if (h <= 0) return null;
      const yy = su + alt - h, r = Math.min(4, h);
      return svg('path', { fill: colore, d: 'M' + x + ',' + (su + alt) + 'V' + (yy + r) + 'q0,-' + r + ' ' + r + ',-' + r + 'h' + (barra - 2 * r) + 'q' + r + ',0 ' + r + ',' + r + 'V' + (su + alt) + 'Z' });
    };
    const stile = getComputedStyle(document.documentElement);
    const c1 = stile.getPropertyValue('--serie-1').trim(), c2 = stile.getPropertyValue('--serie-2').trim();
    const tip = $('#suggerimento-grafico');
    mesi.forEach((m, i) => {
      const x0 = sx + i * gruppo;
      const centro = x0 + gruppo / 2;
      const col = svg('g', { class: 'colonna' });
      col.append(svg('rect', { class: 'sfondo-colonna', x: x0 + 2, y: su, width: gruppo - 4, height: alt, fill: 'transparent', rx: 6 }));
      const b1 = colonna(centro - barra - 1, Math.max(0, m.entrate) / top * alt, c1);
      const b2 = colonna(centro + 1, Math.max(0, m.spese) / top * alt, c2);
      if (b1) col.append(b1);
      if (b2) col.append(b2);
      col.append(svg('text', { x: centro, y: H - 8, 'text-anchor': 'middle' }, F.MESI[i].slice(0, 3)));
      col.addEventListener('mousemove', (ev) => {
        if (m.stato === 'futuro') { tip.hidden = true; return; }
        tip.replaceChildren(
          el('b', null, F.meseEsteso(m.mese)),
          el('div', { class: 't-riga' }, el('span', null, el('i', { style: 'background:' + c1 }), 'Entrate'), el('span', null, soldi(m.entrate))),
          el('div', { class: 't-riga' }, el('span', null, el('i', { style: 'background:' + c2 }), 'Spese'), el('span', null, soldi(m.spese))),
          el('div', { class: 't-riga' }, el('span', null, 'Risparmio vero'), el('span', null, testoRisparmio(m))));
        tip.hidden = false;
        const w = tip.offsetWidth;
        tip.style.left = Math.min(window.innerWidth - w - 8, ev.clientX + 14) + 'px';
        tip.style.top = (ev.clientY + 14) + 'px';
      });
      col.addEventListener('mouseleave', () => { tip.hidden = true; });
      g.append(col);
    });
    return el('div', { class: 'grafico' },
      el('div', { class: 'legenda' },
        el('span', null, el('i', { style: 'background:' + c1 }), 'Entrate'),
        el('span', null, el('i', { style: 'background:' + c2 }), 'Spese')),
      g);
  }

  async function vistaAnno() {
    const r = await api('GET', '/api/anno?a=' + annoScelto);
    const conDati = r.mesi.filter((m) => m.stato !== 'futuro' && (m.entrate !== 0 || m.spese !== 0));
    const nav = navMese(String(annoScelto), () => { annoScelto--; mostra(); }, () => { annoScelto++; mostra(); }, null);
    if (!conDati.length) return el('div', null, nav, el('p', { class: 'vuoto' }, 'Nessun dato per il ' + annoScelto + '.'));
    // Il risparmio vero c'è solo per i mesi chiusi in cui si segnavano già le spese: il totale conta solo quelli.
    const chiusi = conDati.filter((m) => m.risparmioVero !== null);
    const tot = chiusi.reduce((a, m) => ({ entrate: a.entrate + m.entrate, spese: a.spese + m.spese, risparmioVero: a.risparmioVero + m.risparmioVero, quota: a.quota + m.quota }), { entrate: 0, spese: 0, risparmioVero: 0, quota: 0 });
    const rispettoQuota = (m) => {
      if (m.risparmioVero === null) return testoRisparmio(m);
      const d = m.risparmioVero - m.quota;
      if (nascosti) return '••••';
      return d >= 0 ? '✓ +' + F.euro(d) : 'sotto di ' + F.euro(-d);
    };
    const tabella = el('table', { class: 'tabella' },
      el('thead', null, el('tr', null, ['Mese', 'Entrate', 'Spese', 'Risparmio vero', 'Quota', 'Rispetto alla quota'].map((t) => el('th', { scope: 'col' }, t)))),
      el('tbody', null, conDati.map((m) => el('tr', null,
        el('td', null, F.meseEsteso(m.mese)),
        el('td', null, soldi(m.entrate), m.entrateStimate ? el('span', { class: 'stima', title: 'Busta non arrivata: netto del mese prima' }, 'stima') : null),
        el('td', null, m.seguito ? soldi(m.spese) : '—'),
        el('td', null, testoRisparmio(m)), el('td', null, soldi(m.quota)), el('td', null, rispettoQuota(m))))),
      chiusi.length ? el('tfoot', null, el('tr', null, el('th', { scope: 'row' }, chiusi.length === 1 ? 'Totale (1 mese chiuso)' : 'Totale (' + chiusi.length + ' mesi chiusi)'), el('th', null, soldi(tot.entrate)), el('th', null, soldi(tot.spese)),
        el('th', null, soldi(tot.risparmioVero)), el('th', null, soldi(tot.quota)), el('th', null, rispettoQuota(tot)))) : null);
    const massimo = Math.max(1, ...r.categorie.map((c) => c.speso));
    return el('div', null, nav,
      el('section', { class: 'scheda' }, graficoAnno(r.mesi)),
      el('h2', null, 'Mese per mese'),
      el('p', { class: 'sotto' }, 'Il risparmio vero (entrate meno spese) compare quando il mese è chiuso, a partire dal primo mese in cui hai segnato le spese.'),
      el('section', { class: 'scheda' }, tabella),
      el('h2', null, 'Dove sono andati i soldi nel ' + annoScelto),
      r.categorie.length ? el('section', { class: 'scheda' }, r.categorie.map((c) => el('div', { class: 'cat-barra' },
        el('span', null, c.nome),
        el('span', { class: 'traccia', 'aria-hidden': 'true' }, el('i', { style: 'width:' + Math.max(0, Math.round(100 * c.speso / massimo)) + '%' })),
        cifra(c.speso)))) : el('p', { class: 'vuoto' }, 'Nessuna spesa nell\'anno.'));
  }

  // ---------- vista Impostazioni ----------
  async function vistaImpostazioni() {
    const [imp, regole, stato] = await Promise.all([api('GET', '/api/impostazioni'), api('GET', '/api/regole'), api('GET', '/api/stato')]);
    await caricaCategorie();
    const salvaImp = async (cambi, messaggio) => {
      const nuove = await api('POST', '/api/impostazioni', Object.assign({}, imp, cambi));
      Object.assign(imp, nuove);
      avviso(messaggio || 'Impostazioni salvate');
    };

    // quota
    let tipo = imp.quotaTipo || 'euro';
    const valore = el('input', { type: 'text', inputmode: 'decimal', style: 'max-width:180px' });
    const mettiValore = () => { valore.value = tipo === 'euro' ? (imp.quotaCentesimi ? F.euro(imp.quotaCentesimi).replace(' €', '') : '') : String(imp.quotaPercento || ''); };
    mettiValore();
    const unita = el('span', { class: 'sotto' });
    const aggiornaUnita = () => { unita.textContent = tipo === 'euro' ? '€ al mese' : '% delle entrate'; };
    aggiornaUnita();
    const erroreQuota = el('div', { class: 'campo-errore' });
    const quota = el('section', { class: 'scheda' },
      el('p', { class: 'info' }, '"Paga prima te stesso": appena arriva lo stipendio metti da parte questa quota. Viene tolta subito da "Ti restano".'),
      segmenti([['euro', 'Cifra fissa'], ['percento', 'Percentuale']], tipo, (v) => { tipo = v; mettiValore(); aggiornaUnita(); }),
      el('div', { class: 'azioni' }, valore, unita, el('button', {
        type: 'button', class: 'principale', onclick: async () => {
          erroreQuota.textContent = '';
          try {
            if (tipo === 'euro') {
              const c = valore.value.trim() === '' ? 0 : F.leggiEuro(valore.value);
              if (c === null) { erroreQuota.textContent = 'Importo non valido'; return; }
              await salvaImp({ quotaTipo: 'euro', quotaCentesimi: c });
            } else {
              const p = Number(valore.value.replace(',', '.'));
              if (!Number.isInteger(p) || p < 0 || p > 100) { erroreQuota.textContent = 'Scrivi una percentuale intera tra 0 e 100'; return; }
              await salvaImp({ quotaTipo: 'percento', quotaPercento: p });
            }
          } catch (e) { erroreQuota.textContent = e.message; }
        }
      }, 'Salva')), erroreQuota);

    // copia di sicurezza e buste
    const backup = el('input', { type: 'checkbox', checked: !!imp.backup, onchange: async (ev) => { await salvaImp({ backup: ev.target.checked }, ev.target.checked ? 'Copia di sicurezza accesa' : 'Copia di sicurezza spenta'); } });
    const copia = el('section', { class: 'scheda' },
      el('label', { class: 'spunta' }, backup, 'Fai una copia di sicurezza ogni giorno in OneDrive (Documenti\\Quanto Resta\\Backup), tenendo le ultime 30'),
      el('p', { class: 'info' }, stato.ultimoBackup ? 'Ultima copia: ' + stato.ultimoBackup : 'Nessuna copia ancora fatta.'));
    const buste = el('section', { class: 'scheda' },
      el('p', { class: 'info' }, 'Cartella: ', imp.cartellaBuste || '—'),
      el('p', { class: 'info' }, stato.ultimaBusta ? 'Ultima busta letta: accredito del ' + F.giorno(stato.ultimaBusta) : 'Nessuna busta letta finora.',
        stato.ultimaLetturaBuste ? ' (ultimo controllo: ' + stato.ultimaLetturaBuste + ')' : ''));

    // categorie
    const nuovaCat = el('input', { type: 'text', placeholder: 'Nuova categoria', maxlength: '40', style: 'max-width:260px' });
    const erroreCat = el('div', { class: 'campo-errore' });
    const righeCat = categorie.map((c) => {
      const nome = el('input', { type: 'text', value: c.nome, maxlength: '40', 'aria-label': 'Nome della categoria' });
      return el('div', { class: 'riga' },
        el('span', { class: 'nome' }, nome, c.sistema ? el('span', { class: 'etichetta-piccola' }, 'di sistema') : null),
        el('button', { type: 'button', class: 'link', onclick: async () => { erroreCat.textContent = ''; try { await api('POST', '/api/categorie', Object.assign({}, c, { nome: nome.value })); avviso('Categoria rinominata'); await caricaCategorie(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Rinomina'),
        c.sistema ? null : el('button', { type: 'button', class: 'link', onclick: async () => { erroreCat.textContent = ''; try { await api('DELETE', '/api/categorie/' + encodeURIComponent(c.id)); avviso('Categoria eliminata'); await caricaCategorie(); mostra(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Elimina'));
    });
    const sezCat = el('section', { class: 'scheda righe elenco-imp' }, righeCat,
      el('div', { class: 'azioni' }, nuovaCat, el('button', { type: 'button', class: 'secondario', onclick: async () => { erroreCat.textContent = ''; try { await api('POST', '/api/categorie', { nome: nuovaCat.value }); avviso('Categoria aggiunta'); await caricaCategorie(); mostra(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Aggiungi')),
      erroreCat);

    // regole
    const erroreReg = el('div', { class: 'campo-errore' });
    const sezReg = el('section', { class: 'scheda righe elenco-imp' },
      regole.length ? regole.map((g) => el('div', { class: 'riga' },
        el('span', { class: 'nome' }, g.testo),
        el('select', { 'aria-label': 'Categoria per ' + g.testo, onchange: async (ev) => { erroreReg.textContent = ''; try { await api('POST', '/api/regole', Object.assign({}, g, { categoria: ev.target.value })); avviso('Regola aggiornata'); } catch (e) { erroreReg.textContent = e.message; } } },
          categorieScelte().map((c) => el('option', { value: c.id, selected: c.id === g.categoria }, c.nome))),
        el('button', { type: 'button', class: 'link', onclick: async () => { await api('DELETE', '/api/regole/' + encodeURIComponent(g.id)); avviso('Regola eliminata'); mostra(); } }, 'Elimina'))) : el('p', { class: 'vuoto' }, 'Nessuna regola.'),
      erroreReg);

    return el('div', null,
      el('h1', null, 'Impostazioni'),
      el('h2', null, 'Quanto mettere da parte ogni mese'), quota,
      el('h2', null, 'Copia di sicurezza'), copia,
      el('h2', null, 'Buste paga'), buste,
      el('h2', null, 'Categorie'), sezCat,
      el('h2', null, 'Regole delle categorie'),
      el('p', { class: 'sotto' }, 'Quando la descrizione di un movimento contiene il testo, la categoria viene messa da sola.'), sezReg,
      el('h2', null, 'Programma'),
      el('section', { class: 'scheda' }, el('p', { class: 'info' }, 'Versione del ' + (stato.versione || '—')), el('p', { class: 'info' }, 'Dati: ', stato.fileDati || '—')));
  }

  // ---------- aggiornamenti del programma ----------
  let versioneAttuale = null;
  async function controllaVersione() {
    try {
      const s = await api('GET', '/api/stato');
      if (versioneAttuale && s.versione !== versioneAttuale) { location.reload(); return; }
      versioneAttuale = s.versione;
      $('#barra-aggiorna').hidden = !s.versioneNuova;
      $('#versione-nuova').textContent = s.versioneNuova || '';
    } catch (e) { /* la barra d'errore se ne occupa */ }
  }
  async function aggiornaOra() {
    const b = $('#aggiorna-ora');
    b.disabled = true;
    b.textContent = 'Aggiornamento in corso…';
    try { await api('POST', '/api/aggiorna'); }
    catch (e) { avviso(e.message); b.disabled = false; b.textContent = 'Aggiorna ora'; return; }
    const prova = setInterval(async () => {
      try {
        const r = await fetch('/api/stato', { headers: { 'X-QuantoResta': '1' } });
        if (!r.ok) return;
        const s = await r.json();
        if (s.versione !== versioneAttuale) { clearInterval(prova); location.reload(); }
      } catch (e) { /* si sta riavviando */ }
    }, 1500);
  }

  // ---------- avvio ----------
  async function avvia() {
    aggiornaOcchio();
    $('#occhio').addEventListener('click', () => {
      nascosti = !nascosti;
      localStorage.setItem('qr-nascondi-importi', nascosti ? '1' : '0');
      aggiornaOcchio();
      mostra();
    });
    $('#aggiorna-ora').addEventListener('click', aggiornaOra);
    window.addEventListener('hashchange', () => { $('#suggerimento-grafico').hidden = true; mostra(); });
    try { await caricaCategorie(); } catch (e) { /* riprova la barra d'errore */ }
    await mostra();
    controllaVersione();
    setInterval(controllaVersione, 60000);
  }
  avvia();
})();
