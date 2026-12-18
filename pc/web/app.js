// Quanto Resta — interfaccia del programma per il PC. Parla solo con /api/* del programma.
// Ogni testo che arriva dai dati va nella pagina con textContent (funzione el), mai come HTML.
'use strict';
(function () {
  const F = window.Formato;
  const $ = (s, r) => (r || document).querySelector(s);
  const CONTI = { bper: 'BPER', revolut: 'Revolut', nexi: 'Nexi', bpercredito: 'Credito BPER', paypal: 'PayPal', satispay: 'Satispay', contanti: 'Contanti' };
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
  /** Icona dal foglio di simboli di pagina.html. */
  function icona(id) {
    const s = svg('svg', { class: 'ic', 'aria-hidden': 'true' });
    s.append(svg('use', { href: '#' + id }));
    return s;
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
  async function api(metodo, percorso, corpo, ripetuta) {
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
    if (!r.ok) {
      if (r.status === 401 && dati && dati.bloccato) { blocca(); throw new Error('Quanto Resta è bloccato'); }
      if (r.status === 403 && dati && dati.serveCodice && !ripetuta) {
        if (await chiediConferma()) return api(metodo, percorso, corpo, true);
        throw new Error('Modifica non salvata: serve il codice');
      }
      throw new Error((dati && dati.errore) || ('Errore ' + r.status));
    }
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
        aggiornaMenuRisparmi();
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
  /** Come Calcolo.EFissa: una spesa è fissa se viene da un pagamento fisso o se la sua categoria è segnata "fissa". */
  function eFissa(m) {
    if (m.tipo !== 'spesa' && m.tipo !== 'portafoglio') return false;
    if (m.ricorrente) return true;
    const c = categorie.find((x) => x.id === m.categoria);
    return !!(c && c.fissa);
  }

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

  // ---------- codice di sblocco ----------
  // La finestra si apre con il codice (spec codice-sblocco). Il programma lo chiede di nuovo prima di
  // salvare i valori importanti: api() apre la finestrella e ripete la richiesta.
  let sbloccato = false;
  let partito = false;
  let ultimaAttivita = 0;

  /** Campo per il codice: le cifre restano nascoste, ma non è un campo password (Edge non propone di salvarlo). */
  function campoCodice(nome, attrs) {
    return el('input', Object.assign({ type: 'text', name: nome, class: 'codice', inputmode: 'numeric', maxlength: '6',
      autocomplete: 'off', spellcheck: 'false', 'aria-label': 'Codice' }, attrs || {}));
  }
  /** Primo controllo di un codice nuovo; i codici troppo facili li rifiuta il programma. */
  function erroreCodiceNuovo(c1, c2) {
    if (!/^\d{6}$/.test(c1)) return 'Il codice deve avere 6 cifre';
    if (c1 !== c2) return 'I due codici non sono uguali';
    return null;
  }

  /** La schermata sopra tutto: scegli | riserva | sblocca | dimenticato. messaggio: da mostrare subito. */
  function schermata(modo, riserva, messaggio) {
    const b = $('#blocco');
    b.dataset.modo = modo;
    const errore = el('div', { class: 'campo-errore', role: 'alert' }, messaggio || null);
    const modulo = (figli, invia) => {
      const f = el('form', { novalidate: true }, figli, errore);
      f.addEventListener('submit', async (ev) => {
        ev.preventDefault();
        errore.textContent = '';
        try { await invia(); } catch (e) { errore.textContent = e.message; }
      });
      return f;
    };
    let contenuto;
    if (modo === 'scegli') {
      const c1 = campoCodice('codice', { autofocus: true }), c2 = campoCodice('ripeti', { 'aria-label': 'Ripeti il codice' });
      contenuto = modulo([
        el('h1', null, 'Scegli il codice di sblocco'),
        el('p', { class: 'sotto' }, 'Sei cifre da ricordare. Te lo chiederò ogni volta che apri Quanto Resta, e prima di cambiare saldi, risparmi e spese fisse o di eliminare qualcosa.'),
        el('label', null, 'Codice'), c1,
        el('label', null, 'Ripeti il codice'), c2,
        el('div', { class: 'piede' }, el('button', { type: 'submit', class: 'principale' }, 'Continua'))
      ], async () => {
        const sbagliato = erroreCodiceNuovo(c1.value.trim(), c2.value.trim());
        if (sbagliato) throw new Error(sbagliato);
        let r;
        try { r = await api('POST', '/api/codice/imposta', { codice: c1.value.trim() }); }
        catch (e) {
          // Scelto nel frattempo da un'altra finestra: qui resta solo da sbloccare.
          if (e.message === 'Il codice c\'è già') { schermata('sblocca', null, 'Il codice è già stato scelto: scrivilo per entrare'); return; }
          throw e;
        }
        schermata('riserva', r.riserva);
      });
    } else if (modo === 'riserva') {
      const spunta = el('input', { type: 'checkbox' });
      const continua = el('button', { type: 'submit', class: 'principale', disabled: true }, 'Continua');
      spunta.addEventListener('change', () => { continua.disabled = !spunta.checked; });
      contenuto = modulo([
        el('h1', null, 'Il tuo codice di riserva'),
        el('p', { class: 'sotto' }, 'Scrivilo su un foglio e tienilo in un posto sicuro: serve se dimentichi il codice e per aprire le copie di sicurezza in OneDrive. Non lo vedrai più.'),
        el('p', { class: 'riserva' }, riserva),
        el('label', { class: 'spunta' }, spunta, 'L\'ho scritto su un foglio'),
        el('div', { class: 'piede' }, continua)
      ], async () => { if (spunta.checked) await entra(); });
    } else if (modo === 'dimenticato') {
      const ris = el('input', { type: 'text', name: 'riserva', class: 'codice-riserva', autocomplete: 'off', spellcheck: 'false', autofocus: true, placeholder: 'XXXX-XXXX-XXXX' });
      const c1 = campoCodice('codice', { 'aria-label': 'Nuovo codice' }), c2 = campoCodice('ripeti', { 'aria-label': 'Ripeti il nuovo codice' });
      contenuto = modulo([
        el('h1', null, 'Hai dimenticato il codice?'),
        el('p', { class: 'sotto' }, 'Scrivi il codice di riserva che hai annotato quando hai scelto il codice, poi scegline uno nuovo.'),
        el('label', null, 'Codice di riserva'), ris,
        el('label', null, 'Nuovo codice'), c1,
        el('label', null, 'Ripeti il nuovo codice'), c2,
        el('div', { class: 'piede' },
          el('button', { type: 'button', class: 'link', onclick: () => schermata('sblocca') }, 'Torna indietro'),
          el('span', { class: 'spazio' }),
          el('button', { type: 'submit', class: 'principale' }, 'Cambia e sblocca'))
      ], async () => {
        const sbagliato = erroreCodiceNuovo(c1.value.trim(), c2.value.trim());
        if (sbagliato) throw new Error(sbagliato);
        await api('POST', '/api/codice/riserva', { riserva: ris.value, nuovo: c1.value.trim() });
        await entra();
      });
    } else {
      const c = campoCodice('codice', { autofocus: true });
      contenuto = modulo([
        el('h1', null, 'Quanto Resta è bloccato'),
        el('p', { class: 'sotto' }, 'Scrivi il codice per vedere i tuoi conti.'),
        el('label', null, 'Codice'), c,
        el('div', { class: 'piede' },
          el('button', { type: 'button', class: 'link', onclick: () => schermata('dimenticato') }, 'Ho dimenticato il codice'),
          el('span', { class: 'spazio' }),
          el('button', { type: 'submit', class: 'principale' }, 'Sblocca'))
      ], async () => {
        try { await api('POST', '/api/codice/sblocca', { codice: c.value.trim() }); }
        catch (e) {
          c.value = '';
          if (e.message === 'Il codice non è ancora stato scelto') { schermata('scegli'); return; }
          throw e;
        }
        await entra();
      });
    }
    b.replaceChildren(el('div', { class: 'blocco-scheda' },
      el('div', { class: 'marchio' }, el('span', { class: 'moneta', 'aria-hidden': 'true' }, '€'), ' Quanto Resta'), contenuto));
    b.hidden = false;
    const primo = b.querySelector('[autofocus]');
    if (primo) primo.focus();
  }

  async function entra() {
    sbloccato = true;
    ultimaAttivita = Date.now();
    const b = $('#blocco');
    b.hidden = true;
    b.replaceChildren();
    delete b.dataset.modo;
    if (!partito) { partito = true; await partenza(); return; }
    try { await caricaCategorie(); } catch (e) { /* la barra d'errore se ne occupa */ }
    aggiornaMenuRisparmi();
    await mostra();
  }

  /** Chiude le finestre aperte, toglie le cifre dalla pagina e chiede il codice. */
  function blocca() {
    if (!sbloccato && !$('#blocco').hidden) return; // già bloccata: non cancellare quello che si sta scrivendo
    sbloccato = false;
    document.querySelectorAll('dialog[open]').forEach((d) => d.close());
    $('#vista').replaceChildren();
    $('#testa-vista').replaceChildren();
    schermata('sblocca');
  }

  /** Prima di salvare un valore importante: true se il codice è giusto, false con "Annulla". */
  function chiediConferma() {
    return new Promise((risolvi) => {
      let confermato = false;
      const c = campoCodice('codice', { autofocus: true });
      const d = finestra('Inserisci il codice per salvare', el('div', null,
        el('p', { class: 'sotto' }, 'Per non cambiare niente per sbaglio, prima di salvare questa modifica serve il codice. Per 5 minuti non te lo chiederò più.'),
        el('label', null, 'Codice'), c), {
        etichettaSalva: 'Conferma',
        salva: async () => {
          await api('POST', '/api/codice/conferma', { codice: c.value.trim() });
          confermato = true;
          return true;
        }
      });
      d.addEventListener('close', () => risolvi(confermato));
    });
  }

  /** Il programma chiude la sessione dopo 5 minuti senza usarla, e quando si blocca Windows. */
  async function controllaBlocco() {
    if (!sbloccato) return;
    try {
      const r = await fetch('/api/stato', { headers: { 'X-QuantoResta': '1' } });
      if (!r.ok) return;
      const s = await r.json();
      if (s.sbloccato === false) blocca();
    } catch (e) { /* la barra d'errore se ne occupa */ }
  }

  /** Mouse e tastiera tengono aperta la sessione: al massimo un avviso al minuto. */
  function segnaAttivita() {
    if (!sbloccato) return;
    const adesso = Date.now();
    if (adesso - ultimaAttivita < 60000) return;
    ultimaAttivita = adesso;
    fetch('/api/codice/attivo', { method: 'POST', headers: { 'X-QuantoResta': '1' } }).catch(() => { });
  }

  function cambiaCodice() {
    const attuale = campoCodice('attuale', { autofocus: true, 'aria-label': 'Codice attuale' });
    const nuovo = campoCodice('nuovo', { 'aria-label': 'Nuovo codice' }), ripeti = campoCodice('ripeti', { 'aria-label': 'Ripeti il nuovo codice' });
    finestra('Cambia il codice', el('div', null,
      el('label', null, 'Codice attuale'), attuale,
      el('label', null, 'Nuovo codice'), nuovo,
      el('label', null, 'Ripeti il nuovo codice'), ripeti,
      el('p', { class: 'sotto' }, 'Le copie di sicurezza già fatte si aprono ancora con il codice vecchio, o con il codice di riserva.')), {
      salva: async () => {
        const sbagliato = erroreCodiceNuovo(nuovo.value.trim(), ripeti.value.trim());
        if (sbagliato) throw new Error(sbagliato);
        await api('POST', '/api/codice/cambia', { attuale: attuale.value.trim(), nuovo: nuovo.value.trim() });
        avviso('Codice cambiato');
        return true;
      }
    });
  }

  function nuovaRiserva() {
    const c = campoCodice('codice', { autofocus: true });
    finestra('Nuovo codice di riserva', el('div', null,
      el('p', { class: 'sotto' }, 'Il codice di riserva di adesso non varrà più. Le copie di sicurezza già fatte si aprono ancora con quello vecchio.'),
      el('label', null, 'Codice'), c), {
      etichettaSalva: 'Continua',
      salva: async () => {
        const r = await api('POST', '/api/codice/nuova-riserva', { codice: c.value.trim() });
        const spunta = el('input', { type: 'checkbox' });
        finestra('Il tuo nuovo codice di riserva', el('div', null,
          el('p', { class: 'riserva' }, r.riserva),
          el('p', { class: 'sotto' }, 'Scrivilo su un foglio al posto di quello vecchio e tienilo in un posto sicuro.'),
          el('label', { class: 'spunta' }, spunta, 'L\'ho scritto su un foglio')), {
          etichettaSalva: 'Fatto',
          salva: async () => { if (!spunta.checked) throw new Error('Prima scrivilo su un foglio e spunta la casella'); return true; }
        });
        return true;
      }
    });
  }

  function ripristinaCopia() {
    const file = el('input', { type: 'file', accept: '.json,application/json' });
    const codice = el('input', { type: 'text', name: 'codice-copia', class: 'codice-copia', autocomplete: 'off', spellcheck: 'false' });
    finestra('Ripristina una copia', el('div', null,
      el('p', { class: 'sotto' }, 'I dati di adesso vengono sostituiti da quelli della copia. Prima li metto da parte in un file accanto ai dati, così non si perdono.'),
      el('label', null, 'File della copia (OneDrive\\Documenti\\Quanto Resta\\Backup)'), file,
      el('label', null, 'Codice o codice di riserva di quando è stata fatta la copia'), codice), {
      etichettaSalva: 'Ripristina',
      salva: async () => {
        const f = file.files[0];
        if (!f) throw new Error('Scegli il file della copia');
        await api('POST', '/api/copie/ripristina', { contenuto: await f.text(), codice: codice.value.trim() });
        avviso('Copia ripristinata');
        try { await caricaCategorie(); } catch (e) { /* la barra d'errore se ne occupa */ }
        aggiornaMenuRisparmi();
        mostra();
        return true;
      }
    });
  }

  // ---------- navigazione ----------
  let meseScelto = meseDi(oggi());
  let annoScelto = Number(oggi().slice(0, 4));
  let cercato = '';
  let giro = 0;
  const viste = {
    mese: vistaMese, movimenti: vistaMovimenti, pagamenti: vistaPagamenti, anno: vistaAnno, impostazioni: vistaImpostazioni,
    risparmi: vistaRisparmi, risparmio: vistaRisparmio, azioni: vistaAzioni
  };

  /** "#risparmio/ris-1" → { nome: 'risparmio', arg: 'ris-1' }; una vista sconosciuta diventa la Home. */
  function hashVista() {
    const h = location.hash.slice(1);
    const i = h.indexOf('/');
    let nome = i < 0 ? h : h.slice(0, i);
    let arg = null;
    if (i >= 0) { try { arg = decodeURIComponent(h.slice(i + 1)); } catch (e) { nome = ''; } }
    if (!viste[nome]) return { nome: 'mese', arg: null };
    return { nome, arg };
  }
  /** La voce attiva del menu è quella che porta esattamente qui (anche con l'argomento). */
  function segnaVoceAttiva() {
    const { nome, arg } = hashVista();
    const qui = '#' + nome + (arg !== null ? '/' + encodeURIComponent(arg) : '');
    document.querySelectorAll('.lato a[href^="#"]').forEach((a) => {
      const si = a.getAttribute('href') === qui;
      a.classList.toggle('attiva', si);
      if (si) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
    });
  }

  /** Ogni vista restituisce { testa, corpo }: testa va nella barra in alto, corpo nella pagina. */
  async function mostra() {
    const { nome, arg } = hashVista();
    segnaVoceAttiva();
    $('#suggerimento-grafico').hidden = true;
    aggiornaConteggi();
    const mio = ++giro;
    try {
      const { testa, corpo } = await viste[nome](arg);
      if (mio !== giro) return;
      $('#testa-vista').replaceChildren(...[].concat(testa || []).filter(Boolean));
      $('#vista').replaceChildren(corpo);
    } catch (e) {
      if (mio === giro) $('#vista').replaceChildren(el('p', { class: 'vuoto' }, e.message));
    }
  }

  /** Numerini nel menu: spese senza categoria e pagamenti in ritardo. Sono conteggi, non soldi: restano visibili. */
  async function aggiornaConteggi() {
    try {
      const [daSistemare, ricorrenti] = await Promise.all([api('GET', '/api/da-sistemare'), api('GET', '/api/ricorrenti')]);
      const o = oggi();
      const ritardo = ricorrenti.filter((r) => r.prossimaScadenza && r.prossimaScadenza < o).length;
      const metti = (id, n, testo) => {
        const c = $(id);
        c.hidden = n === 0;
        c.textContent = String(n);
        c.title = testo;
      };
      metti('#conta-sistemare', daSistemare.length, daSistemare.length === 1 ? '1 spesa da sistemare' : daSistemare.length + ' spese da sistemare');
      metti('#conta-ritardo', ritardo, ritardo === 1 ? '1 pagamento in ritardo' : ritardo + ' pagamenti in ritardo');
    } catch (e) { /* la barra d'errore se ne occupa */ }
  }

  function freccia(etichetta, simbolo, azione) {
    return el('button', { type: 'button', class: 'freccia', title: etichetta, 'aria-label': etichetta, onclick: azione }, icona(simbolo));
  }
  /** Mese con le frecce e i 12 mesi dell'anno, per Home e Spese. */
  function barraMese() {
    const anno = meseScelto.slice(0, 4);
    return [
      el('div', { class: 'mese-nav' },
        freccia('Mese prima', 'i-sx', () => cambiaMese(-1)),
        el('h1', null, F.meseEsteso(meseScelto)),
        freccia('Mese dopo', 'i-dx', () => cambiaMese(1))),
      el('div', { class: 'mesi', role: 'group', 'aria-label': 'Mesi del ' + anno }, F.MESI.map((nome, i) => {
        const m = anno + '-' + due(i + 1);
        return el('button', {
          type: 'button', class: m === meseScelto ? 'scelto' : '', 'aria-pressed': m === meseScelto ? 'true' : 'false',
          title: nome.charAt(0).toUpperCase() + nome.slice(1) + ' ' + anno,
          onclick: () => { meseScelto = m; mostra(); }
        }, nome.charAt(0).toUpperCase() + nome.slice(1, 3));
      })),
      tornaAOggi()];
  }
  function cambiaMese(n) { meseScelto = meseDopo(meseScelto, n); mostra(); }
  function tornaAOggi() {
    return meseScelto === meseDi(oggi()) ? null
      : el('button', { type: 'button', class: 'link', onclick: () => { meseScelto = meseDi(oggi()); mostra(); } }, 'Torna a oggi');
  }
  /** Titolo semplice nella barra in alto, con eventuali pulsanti accanto. */
  function titolo(testo, ...extra) { return [el('h1', null, testo), ...extra]; }

  // ---------- vista Home (mese) ----------
  const tip = () => $('#suggerimento-grafico');
  /** Suggerimento al passaggio del mouse: righe di testo, la prima in grassetto. */
  function suggerimento(nodo, righe) {
    nodo.addEventListener('mousemove', (ev) => {
      const t = tip();
      const [prima, ...altre] = righe();
      t.replaceChildren(el('b', null, prima), ...altre.map((r) => el('div', { class: 't-riga' }, r)));
      t.hidden = false;
      t.style.left = Math.min(window.innerWidth - t.offsetWidth - 8, ev.clientX + 14) + 'px';
      t.style.top = (ev.clientY + 14) + 'px';
    });
    nodo.addEventListener('mouseleave', () => { tip().hidden = true; });
    return nodo;
  }

  function riquadroRestano(r, stato) {
    const rosso = r.tiRestano < 0;
    const etichetta = stato === 'passato' ? 'Ti sono rimasti' : stato === 'futuro' ? 'Ti resteranno (previsione)' : 'Ti restano';
    let dettaglio;
    if (rosso) dettaglio = el('div', { class: 'dettaglio' }, 'Hai già superato le entrate di ', el('b', null, soldi(-r.tiRestano)));
    else if (stato === 'passato') dettaglio = el('div', { class: 'dettaglio' }, 'Mese chiuso');
    else if (stato === 'futuro') dettaglio = el('div', { class: 'dettaglio' }, 'Il mese non è ancora iniziato');
    else dettaglio = el('div', { class: 'dettaglio' }, el('b', null, soldi(r.alGiorno)), ' al giorno fino al ' + giorniNelMese(meseScelto) + ' ' + F.MESI[Number(meseScelto.slice(5)) - 1]);

    // Dove vanno le entrate: il totale è il più grande tra entrate e soldi usati, così la barra non supera mai il 100%.
    const variabili = Math.max(0, r.speseVariabili), fisse = Math.max(0, r.speseFisse);
    const messi = Math.max(0, r.messiDaParte), daPagare = Math.max(0, r.daPagare);
    const resta = Math.max(0, r.tiRestano);
    const totale = Math.max(r.entrate, variabili + fisse + messi + daPagare);
    const parti = [
      ['seg-variabili', 'Spese di tutti i giorni', variabili], ['seg-fisse', 'Spese fisse pagate', fisse],
      ['seg-fisse-dapagare', 'Spese fisse ancora da pagare', daPagare], ['seg-messi', 'Messi da parte', messi],
      ['seg-resta', rosso ? 'Ti restano' : etichetta, resta]];
    const barra = totale > 0 ? el('div', {
      class: 'barra-soldi', role: 'img',
      'aria-label': 'Entrate ' + soldi(r.entrate) + ': ' + parti.map(([, n, c]) => n.toLowerCase() + ' ' + soldi(c)).join(', ')
    }, parti.filter(([, , c]) => c > 0).map(([classe, nome, c]) => {
      const s = el('span', { class: classe, style: 'flex:' + c + ' 1 0' });
      return suggerimento(s, () => [nome, soldi(c) + (r.entrate > 0 ? ' · ' + Math.round(100 * c / r.entrate) + '% delle entrate' : '')]);
    })) : null;
    const parziale = r.spostati > 0 && r.spostati < r.quota;
    const voce = (classe, nome, c, extra, altra) => el('div', { class: 'voce-soldi' + (altra || '') },
      el('span', { class: 'nome' }, classe ? el('i', { class: classe }) : null, nome), el('span', { class: 'cifra' }, soldi(c)), extra);
    const parte = (classe, nome, c) => el('span', { class: 'parte' }, el('i', { class: classe }), nome, el('b', null, soldi(c)));

    return el('section', { class: 'scheda eroe' + (rosso ? ' rosso' : '') },
      el('div', { class: 'riga-alta' },
        el('span', { class: 'etichetta' }, etichetta),
        stato === 'corrente' && r.giorniRimasti > 0 ? el('span', { class: 'pillola' }, r.giorniRimasti === 1 ? 'ultimo giorno del mese' : r.giorniRimasti + ' giorni a fine mese') : null),
      el('div', { class: 'grande' }, soldi(r.tiRestano)),
      dettaglio,
      el('div', { class: 'su-entrate' },
        r.entrate > 0 ? ['Entrate del mese: ', el('b', null, soldi(r.entrate))]
          : stato === 'passato' ? 'Nessuna entrata in questo mese.' : 'La busta di questo mese non è ancora arrivata.',
        r.entrateStimate ? el('span', { class: 'stima', title: 'La busta di questo mese non è ancora arrivata: uso il netto del mese prima' }, 'stima') : null),
      barra,
      el('div', { class: 'voci-soldi' },
        voce(null, 'Già spesi', Math.max(0, r.spese), [parte('seg-fisse', 'fisse', r.speseFisse), parte('seg-variabili', 'di tutti i giorni', r.speseVariabili)]),
        voce('seg-fisse-dapagare', 'Ancora da pagare', daPagare, el('span', { class: 'nota' }, 'spese fisse')),
        voce('seg-messi', 'Messi da parte', messi, parziale ? el('span', { class: 'nota' }, 'spostati ' + soldi(r.spostati)) : null),
        voce('seg-resta', rosso ? 'Oltre le entrate' : 'Ti restano', r.tiRestano, null, ' resta' + (rosso ? ' rosso' : ''))),
      r.speseImportateFino ? el('div', { class: 'importate' + (r.importazioneVecchia ? ' vecchia' : '') },
        icona('i-cartella'), 'Movimenti della banca importati fino al ' + F.breve(r.speseImportateFino)) : null);
  }

  /** I due gruppi di spese, nell'ordine in cui si mostrano: prima quelle su cui si può risparmiare. */
  const GRUPPI = [[false, 'Di tutti i giorni', 'seg-variabili'], [true, 'Spese fisse', 'seg-fisse']];

  function riquadroCategorie(r, stato) {
    const conConfronto = r.categorie.some((c) => c.solito !== null);
    const massimo = Math.max(1, ...r.categorie.map((c) => Math.max(c.speso, c.solito || 0)));
    const riga = (c) => {
      let variazione = '', classe = '';
      if (c.variazionePercento !== null) {
        const p = c.variazionePercento;
        if (c.evidenzia) classe = p > 0 ? ' su' : ' giu';
        variazione = (c.evidenzia ? (p > 0 ? '▲ ' : '▼ ') : '') + (p > 0 ? '+' : p < 0 ? '−' : '') + Math.abs(p) + '%';
      }
      const traccia = el('span', { class: 'traccia', 'aria-hidden': 'true' },
        el('i', { style: 'width:' + (100 * Math.max(0, c.speso) / massimo) + '%' }),
        c.solito > 0 ? el('b', { style: 'left:' + (100 * c.solito / massimo) + '%' }) : null);
      const r1 = el('div', { class: 'cat' + (c.fissa ? ' fissa' : '') }, el('span', { class: 'nome' }, c.nome), traccia, cifra(c.speso),
        el('span', { class: 'variazione' + classe }, variazione));
      return suggerimento(r1, () => [c.nome + (c.fissa ? ' (spese fisse)' : ''), (stato === 'corrente' ? 'Questo mese ' : 'Nel mese ') + soldi(c.speso),
        c.solito === null ? 'Di solito: ancora pochi mesi per dirlo' : 'Di solito ' + soldi(c.solito)]);
    };
    const gruppi = GRUPPI.map(([fissa, nome, colore]) => {
      const voci = r.categorie.filter((c) => c.fissa === fissa);
      if (!voci.length) return null;
      return [el('div', { class: 'gruppo-cat' }, el('i', { class: colore }), nome, el('span', { class: 'spazio' }),
        cifra(voci.reduce((t, c) => t + c.speso, 0))), voci.map(riga)];
    }).filter(Boolean);
    return el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' },
        el('h2', null, 'Dove vanno i soldi'),
        el('span', { class: 'sotto' }, 'rispetto al solito'),
        el('span', { class: 'spazio' }),
        conConfronto ? el('span', { class: 'legenda' }, el('span', null, el('i', { class: 'tacca' }), 'Di solito')) : null),
      !conConfronto && r.categorie.length ? el('p', { class: 'sotto' }, 'Il confronto compare quando ci sono almeno due mesi di spese.') : null,
      gruppi.length ? gruppi : el('p', { class: 'vuoto' }, 'Ancora nessuna spesa in questo mese.'));
  }

  function riquadroDaPagare(r, ricorrenti, stato) {
    const o = oggi();
    const righe = r.daPagareVoci.map((v) => {
      const ric = ricorrenti.find((x) => x.id === v.ricorrente);
      const q = F.quando(v.scadenza, o);
      return el('div', { class: 'mov' },
        el('button', {
          type: 'button', class: 'spunta-pag', title: 'Segna come pagato', 'aria-label': 'Segna ' + v.nome + ' come pagato',
          onclick: () => apriSpesa({ modo: 'carta', ricorrente: v.ricorrente }).catch((e) => avviso(e.message))
        }, icona('i-spunta')),
        el('span', { class: 'desc', title: ric ? [FREQUENZE[ric.frequenzaMesi], ric.categoria ? nomeCategoria(ric.categoria) : null].filter(Boolean).join(' · ') : null },
          el('b', null, v.nome),
          el('span', { class: 'quando ' + q.stato }, q.stato === 'ritardo' ? icona('i-attenzione') : null, q.testo)),
        cifra(v.centesimi));
    });
    return el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, stato === 'corrente' ? 'Da pagare questo mese' : 'Da pagare a ' + F.MESI[Number(meseScelto.slice(5)) - 1]), el('span', { class: 'spazio' }),
        el('a', { class: 'vedi', href: '#pagamenti' }, 'Tutti i pagamenti')),
      righe.length ? [el('div', { class: 'elenco' }, righe),
        el('div', { class: 'totale' }, el('span', null, 'Totale ancora da pagare'), cifra(r.daPagare))]
        : el('p', { class: 'vuoto' }, stato === 'corrente' ? 'Niente da pagare: bollette e rate di questo mese sono a posto.' : 'Niente da pagare in questo mese.'));
  }

  function riquadroUltime(elenco) {
    const spese = elenco.filter((m) => m.tipo === 'spesa' || m.tipo === 'portafoglio').slice(0, 6);
    return el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Ultime spese'), el('span', { class: 'spazio' }),
        el('a', { class: 'vedi', href: '#movimenti' }, 'Vedi tutte')),
      spese.length ? el('div', { class: 'elenco' }, spese.map((m) => {
        const [, mm, gg] = m.data.split('-').map(Number);
        return el('button', { type: 'button', class: 'mov', onclick: () => apriMovimento(m).catch((e) => avviso(e.message)) },
          el('span', { class: 'giorno' }, el('b', null, String(gg)), F.MESI[mm - 1].slice(0, 3)),
          el('span', { class: 'desc' },
            el('b', null, m.descrizione || etichettaTipo(m)),
            el('span', null, (m.categoria ? nomeCategoria(m.categoria) + ' · ' : '') + (CONTI[m.conto] || m.conto),
              !m.categoria ? el('span', { class: 'etichetta-piccola avviso-e' }, 'da sistemare')
                : m.provvisorio ? el('span', { class: 'etichetta-piccola avviso-e' }, 'provvisoria') : null)),
          cifra(m.centesimi, m.centesimi > 0 ? 'piu' : ''));
      })) : el('p', { class: 'vuoto' }, 'Ancora nessuna spesa in questo mese.'));
  }

  async function vistaMese() {
    const [r, daSistemare, elenco, ricorrenti, saldi, risparmi] = await Promise.all([
      api('GET', '/api/mese?m=' + meseScelto), api('GET', '/api/da-sistemare'),
      api('GET', '/api/movimenti?m=' + meseScelto), api('GET', '/api/ricorrenti'), api('GET', '/api/saldi'),
      // Se il calcolo dei risparmi non risponde la Home si apre lo stesso, senza quel riquadro.
      api('GET', '/api/risparmi').catch(() => null)]);
    const meseOggi = meseDi(oggi());
    const stato = meseScelto < meseOggi ? 'passato' : meseScelto > meseOggi ? 'futuro' : 'corrente';
    const sinistra = el('div', { class: 'colonna' },
      riquadroRestano(r, stato),
      stato === 'corrente' ? riquadroConti(saldi) : null,
      stato === 'corrente' && risparmi ? riquadroRisparmi(F.riassuntoRisparmi(risparmi)) : null,
      daSistemare.length ? el('div', { class: 'da-sistemare' },
        el('span', { class: 'icona' }, icona('i-attenzione')),
        el('span', { class: 'testo' },
          el('b', null, daSistemare.length === 1 ? '1 spesa da sistemare' : daSistemare.length + ' spese da sistemare'),
          el('span', { class: 'sotto' }, 'Non hanno una categoria: scegli dove metterle e il conto torna giusto.')),
        el('button', { type: 'button', class: 'secondario', onclick: () => { location.hash = '#movimenti'; } }, 'Sistema ora')) : null,
      el('div', { class: 'rapide' },
        el('button', { type: 'button', onclick: () => apriSpesa({ modo: 'contanti' }).catch((e) => avviso(e.message)) }, el('span', { class: 'piu' }, '+'), 'Spesa in contanti'),
        el('button', { type: 'button', onclick: () => apriSpesa({ modo: 'carta' }).catch((e) => avviso(e.message)) }, el('span', { class: 'piu' }, '+'), 'Spesa con la carta'),
        el('button', { type: 'button', onclick: () => apriSpesa({ modo: 'entrata' }).catch((e) => avviso(e.message)) }, el('span', { class: 'piu' }, '+'), 'Entrata')),
      riquadroCategorie(r, stato));
    const destra = el('div', { class: 'colonna' }, riquadroDaPagare(r, ricorrenti, stato), riquadroUltime(elenco));
    return { testa: barraMese(), corpo: el('div', { class: 'colonne' }, sinistra, destra) };
  }

  // ---------- saldi dei conti (spec saldi-conti) ----------
  // "Ti restano" resta il conto del mese; qui ci sono i soldi veri, da allineare con la banca.

  function suggerimentoSaldo(c) {
    switch (c.conto) {
      case 'bper': return 'Il saldo disponibile nell\'app della banca';
      case 'revolut': return 'Il saldo del conto principale nell\'app Revolut, senza il conto deposito';
      case 'nexi': case 'bpercredito': return 'Quanto devi ancora pagare: speso e non ancora addebitato sul conto';
      case 'paypal': return 'Il saldo PayPal (di solito 0)';
      case 'satispay': return 'Il saldo nell\'app Satispay';
      case 'contanti': return 'I contanti che hai nel portafoglio';
      default: return '';
    }
  }
  function campoSaldo(nome, attrs) {
    return el('input', Object.assign({ type: 'text', inputmode: 'decimal', class: 'importo-saldo', name: nome, placeholder: '0,00', autocomplete: 'off' }, attrs || {}));
  }
  // undefined = casella vuota, null = cifra sbagliata; accetta lo zero e il meno davanti.
  const leggiSaldo = F.leggiSaldo;

  function riquadroConti(s) {
    const testa = el('div', { class: 'testa-scheda' }, el('h2', null, 'Nei tuoi conti'), el('span', { class: 'spazio' }),
      el('button', { type: 'button', class: 'link', onclick: () => apriSposta(s) }, 'Sposta soldi'));
    if (!s.qualcunoSeguito) {
      return el('section', { class: 'scheda scheda-conti' }, testa,
        el('p', { class: 'sotto' }, 'Scrivi quanto hai su ogni conto e quanto devi ancora pagare con le carte. Da quel giorno Quanto Resta tiene i saldi aggiornati con le spese che segni, e li puoi allineare con la banca.'),
        el('div', { class: 'azioni' }, el('button', { type: 'button', class: 'principale', onclick: () => apriPartenza(s) }, 'Imposta i saldi di partenza')));
    }
    const righe = s.conti.map((c) => el('div', { class: 'mov conto-riga' + (c.seguito ? '' : ' non-seguito'), 'data-conto': c.conto },
      el('span', { class: 'desc' }, el('b', null, c.nome),
        el('span', null, !c.seguito ? 'non ancora impostato'
          : (c.tipo === 'carta' ? 'da pagare · ' : '') + 'allineato il ' + F.breve(c.ultimoAllineamento))),
      c.seguito ? cifra(c.centesimi) : null,
      el('button', { type: 'button', class: 'link', onclick: () => apriAllinea(c) }, c.seguito ? 'Allinea' : 'Imposta')));
    return el('section', { class: 'scheda scheda-conti' }, testa, el('div', { class: 'elenco' }, righe),
      el('div', { class: 'totale' }, el('span', null, 'Soldi tuoi oggi'), cifra(s.totale)));
  }

  // ---------- i risparmi nella Home (spec risparmi-in-home) ----------
  // Una riga per voce e per titolo con il suo guadagno, e lo stesso totale (e guadagno) della pagina
  // Risparmi; niente riquadro senza risparmi.
  function riquadroRisparmi(x) {
    if (!x) return null;
    const cifraOTrattino = (c) => (c === null ? el('span', { class: 'cifra' }, '—') : cifra(c));
    const conPercento = (g, p) => segnato(g) + (percento(p) ? ' (' + percento(p) + ')' : '');
    return el('section', { class: 'scheda scheda-risparmi' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'I tuoi risparmi'), el('span', { class: 'spazio' }),
        el('a', { class: 'vedi', href: '#risparmi' }, 'Vedi tutti')),
      el('div', { class: 'elenco' }, x.righe.map((g) => el('div', { class: 'mov risparmio-riga', 'data-tipo': g.tipo },
        el('span', { class: 'desc' }, el('b', null, g.nome), el('span', null, g.sotto)),
        el('span', { class: 'valori' }, cifraOTrattino(g.valore),
          g.guadagno === null ? null : el('span', { class: 'cifra guadagno-voce ' + classeGuadagno(g.guadagno) }, conPercento(g.guadagno, g.percento)))))),
      el('div', { class: 'totale' }, el('span', null, 'Totale dei risparmi'), cifraOTrattino(x.totale)),
      x.guadagno === null ? null : el('div', { class: 'guadagno-totale' }, 'Guadagno ',
        el('b', { class: 'cifra ' + classeGuadagno(x.guadagno) }, segnato(x.guadagno)), percento(x.percento) ? ' (' + percento(x.percento) + ')' : ''),
      x.senzaValore.length ? el('p', { class: 'sotto' }, x.senzaValore.map((n) => '«' + n + '»').join(', ')
        + (x.senzaValore.length === 1 ? ' non ha' : ' non hanno') + ' ancora un valore: non entra nel totale.') : null);
  }

  function apriPartenza(s) {
    const data = el('input', { type: 'date', name: 'data', value: oggi(), max: oggi() });
    const campi = s.conti.filter((c) => !c.seguito).map((c) => ({ c, input: campoSaldo('saldo-' + c.conto) }));
    finestra('Saldi di partenza', el('div', null,
      el('p', { class: 'sotto' }, 'Scrivi le cifre di oggi come le vedi nelle app della banca e delle carte. Lascia vuoto un conto che non vuoi seguire: potrai impostarlo dopo.'),
      el('label', null, 'Data'), data,
      el('div', { class: 'campi-saldo' }, campi.map(({ c, input }) => el('div', null,
        el('label', null, c.nome + (c.tipo === 'carta' ? ' — da pagare' : '')), input,
        el('span', { class: 'sotto' }, suggerimentoSaldo(c)))))), {
      salva: async () => {
        if (!data.value) throw new Error('Scegli la data');
        const saldi = {};
        for (const { c, input } of campi) {
          const v = leggiSaldo(input.value);
          if (v === undefined) continue;
          if (v === null) { input.focus(); throw new Error('Cifra non valida: ' + c.nome); }
          saldi[c.conto] = c.tipo === 'carta' ? -v : v;
        }
        if (!Object.keys(saldi).length) throw new Error('Scrivi almeno un saldo');
        await api('POST', '/api/saldi/partenza', { data: data.value, saldi });
        avviso('Saldi di partenza salvati');
        mostra();
        return true;
      }
    });
  }

  function apriAllinea(c) {
    const nuovo = !c.seguito;
    const segno = c.tipo === 'carta' ? -1 : 1;   // per le carte si scrive quanto c'è da pagare
    const valore = campoSaldo('valore', { autofocus: true });
    const data = el('input', { type: 'date', name: 'data', value: oggi(), max: oggi(), min: c.partenza || null });
    const calcolato = el('p', { class: 'calcolato' });
    const differenza = el('p', { class: 'differenza' });
    const spese = el('input', { type: 'radio', name: 'come', value: 'spese', checked: true });
    const soloSaldo = el('input', { type: 'radio', name: 'come', value: 'saldo' });
    const scelta = el('div', { class: 'scelta-differenza', hidden: true },
      el('label', { class: 'spunta' }, spese, 'Sono spese che non ho segnato'),
      el('p', { class: 'sotto' }, 'Contano in «Spese non segnate» di questo mese, così vedi quanto ti sfugge.'),
      el('label', { class: 'spunta' }, soloSaldo, 'È un\'altra cosa (un pagamento della carta, soldi spostati…): cambia solo il saldo'));
    let attuale = c.centesimi;
    const aggiorna = () => {
      if (nuovo) return;
      calcolato.replaceChildren('Per Quanto Resta: ', el('b', null, F.euro(segno * attuale)), c.tipo === 'carta' ? ' da pagare' : '');
      const v = leggiSaldo(valore.value);
      if (v === undefined || v === null) { differenza.textContent = ''; scelta.hidden = true; return; }
      const d = segno * v - attuale;
      differenza.textContent = d === 0 ? 'Il saldo torna già' : 'Differenza: ' + F.euro(d);
      scelta.hidden = d >= 0;
    };
    valore.addEventListener('input', aggiorna);
    data.addEventListener('change', async () => {
      if (nuovo || !data.value) return;
      try {
        const s = await api('GET', '/api/saldi?data=' + encodeURIComponent(data.value));
        const x = s.conti.find((y) => y.conto === c.conto);
        attuale = x && x.seguito ? x.centesimi : 0;
        aggiorna();
      } catch (e) { /* la data si controlla quando salvi */ }
    });
    aggiorna();
    finestra(nuovo ? 'Imposta il saldo di «' + c.nome + '»' : 'Allinea «' + c.nome + '»', el('div', null,
      calcolato,
      el('label', null, c.tipo === 'carta' ? 'Quanto devi pagare' : c.conto === 'contanti' ? 'Quanti contanti hai' : 'Il saldo di adesso'),
      valore, el('span', { class: 'sotto' }, suggerimentoSaldo(c) + '. Prima segna le spese di oggi.'),
      el('label', null, 'Data'), data,
      differenza, scelta), {
      salva: async () => {
        const v = leggiSaldo(valore.value);
        if (v === undefined || v === null) throw new Error('Scrivi la cifra');
        if (!data.value) throw new Error('Scegli la data');
        const r = await api('POST', '/api/saldi/allinea', { conto: c.conto, data: data.value, centesimi: segno * v, spese: spese.checked });
        avviso(nuovo ? 'Saldo impostato' : r.differenza === 0 ? 'Il saldo torna già' : 'Saldo allineato');
        mostra();
        return true;
      }
    });
  }

  function apriSposta(s) {
    // Conti e risparmi (18/12/2026): un risparmio ha il valore "r:<id>".
    const voce = (valore) => {
      if (valore.startsWith('r:')) {
        const v = risparmiMenu.find((x) => x.id === valore.slice(2)) || { id: valore.slice(2), nome: valore.slice(2) };
        return { tipo: 'risparmio', id: v.id, nome: v.nome };
      }
      const c = s.conti.find((x) => x.conto === valore) || { conto: valore, nome: valore, tipo: 'conto' };
      return { tipo: 'conto', id: c.conto, nome: c.nome, portafoglio: c.tipo === 'portafoglio', carta: c.tipo === 'carta' };
    };
    const opzioni = (scelto) => [
      el('optgroup', { label: 'Conti' }, s.conti.map((c) => el('option', { value: c.conto, selected: c.conto === scelto }, c.nome))),
      risparmiMenu.length ? el('optgroup', { label: 'Risparmi' }, risparmiMenu.map((v) => el('option', { value: 'r:' + v.id }, v.nome))) : null];
    const da = el('select', { name: 'da' }, opzioni('bper'));
    const a = el('select', { name: 'a' }, opzioni('nexi'));
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', name: 'importo', placeholder: '0,00', autofocus: true, 'aria-label': 'Importo in euro' });
    const data = el('input', { type: 'date', name: 'data', value: oggi(), max: aggiungiGiorni(oggi(), 366) });
    const nota = el('input', { type: 'text', name: 'nota', placeholder: 'Facoltativa', maxlength: '200' });
    const spiega = el('p', { class: 'sotto' });
    // "Ripeti" (18/12/2026): lo spostamento diventa fisso e il programma lo segna da solo.
    const ripeti = el('input', { type: 'checkbox', name: 'ripeti' });
    const frequenzaRipeti = el('select', { name: 'frequenza' }, Object.entries(FREQUENZE).map(([v, t]) => el('option', { value: v }, t)));
    const fino = el('input', { type: 'date', name: 'fino' });
    const sceltaRipeti = el('div', { class: 'due', hidden: true },
      el('div', null, el('label', null, 'Quanto spesso'), frequenzaRipeti),
      el('div', null, el('label', null, 'Fino al (facoltativo)'), fino));
    const notaRipeti = el('p', { class: 'sotto', hidden: true }, 'Si ripete da solo: il programma lo segna nel giorno previsto. Se quel giorno il PC è spento, lo segna appena lo accendi.');
    ripeti.addEventListener('change', () => { sceltaRipeti.hidden = !ripeti.checked; notaRipeti.hidden = !ripeti.checked; });
    const aggiorna = () => {
      const x = voce(da.value), y = voce(a.value);
      spiega.textContent = x.tipo === 'risparmio' && y.tipo === 'risparmio' ? 'Scegli almeno un conto: tra due risparmi i soldi non si spostano da qui.'
        : y.tipo === 'risparmio' ? 'Messo da parte: i soldi escono da «' + x.nome + '» e vanno in «' + y.nome + '». Contano in «Messi da parte» di questo mese.'
        : x.tipo === 'risparmio' ? 'Ripresi dai risparmi: escono da «' + x.nome + '» e tornano su «' + y.nome + '». Tolgono da «Messi da parte» di questo mese.'
        : y.portafoglio && !x.portafoglio ? (y.id === 'contanti' ? 'È un prelievo' : 'È una ricarica di Satispay') + ': conta subito come spesa «da dividere», come sempre. Le spese che segni dopo la dividono per categoria.'
        : 'Non è una spesa né un\'entrata: cambiano solo i due saldi. Per esempio l\'addebito della carta sul conto.';
    };
    da.addEventListener('change', aggiorna); a.addEventListener('change', aggiorna); aggiorna();
    finestra('Sposta soldi', el('div', null,
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Da'), da), el('div', null, el('label', null, 'A'), a)),
      spiega,
      el('label', null, 'Importo'), importo,
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Data'), data), el('div', null, el('label', null, 'Nota'), nota)),
      el('label', { class: 'spunta' }, ripeti, 'Ripeti'), sceltaRipeti, notaRipeti), {
      salva: async () => {
        const c = F.leggiEuro(importo.value);
        if (c === null || c <= 0) { importo.focus(); throw new Error('Importo non valido'); }
        if (!data.value) throw new Error('Scegli la data');
        const m = F.movimentoSposta(voce(da.value), voce(a.value), c, data.value, nota.value.trim() || null);
        if (ripeti.checked) {
          if (fino.value && fino.value < data.value) { fino.focus(); throw new Error('La data di fine viene prima della data'); }
          const f = await api('POST', '/api/spostamenti-fissi', F.spostamentoFisso(m, Number(frequenzaRipeti.value), fino.value));
          avviso('Spostamento fisso salvato' + (f.prossima ? ' · prossimo il ' + F.breve(f.prossima) : ''));
          mostra();
          return true;
        }
        await api('POST', '/api/movimenti', m);
        avviso(m.tipo !== 'spostamento' ? 'Soldi spostati' : m.centesimi < 0 ? 'Soldi messi da parte' : 'Soldi ripresi dai risparmi');
        mostra();
        return true;
      }
    });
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

  /** opz.modo: 'contanti' | 'carta' | 'entrata'; opz.ricorrente: id del pagamento fisso da segnare come pagato. */
  async function apriSpesa(opz) {
    opz = opz || {};
    const [ordine, ricorrenti] = await Promise.all([categoriePiuUsate(), api('GET', '/api/ricorrenti')]);
    let modo = opz.modo || 'contanti', conto = 'bper', categoria = null;
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', placeholder: '0,00', autofocus: true, 'aria-label': 'Importo in euro' });
    const data = el('input', { type: 'date', value: oggi(), max: aggiungiGiorni(oggi(), 366) });
    const descrizione = el('input', { type: 'text', placeholder: 'Es. mercato, pizzeria, parrucchiere', maxlength: '120' });
    const nota = el('input', { type: 'text', placeholder: 'Facoltativa', maxlength: '200' });
    const gettoni = el('div', { class: 'gettoni' });
    const notaCarta = el('p', { class: 'sotto' }, F.spesaCarta(conto).nota);
    const disegnaGettoni = () => gettoni.replaceChildren(...ordine.map((c) => el('button', {
      type: 'button', class: c.id === categoria ? 'scelto' : '', 'aria-pressed': c.id === categoria ? 'true' : 'false',
      onclick: () => { categoria = categoria === c.id ? null : c.id; disegnaGettoni(); }
    }, c.nome)));
    disegnaGettoni();
    const bloccoConto = el('div', { hidden: true }, el('label', null, 'Carta'), segmenti([['bper', 'Bancomat BPER'], ['bpercredito', 'Credito BPER'], ['nexi', 'Nexi'], ['revolut', 'Revolut']], conto, (v) => { conto = v; notaCarta.textContent = F.spesaCarta(v).nota; }),
      notaCarta);
    const bloccoCategoria = el('div', null, el('label', null, 'Categoria'), gettoni);
    const compila = (r) => {
      if (!r) return;
      if (!importo.value.trim()) importo.value = F.euro(r.importoPrevisto).replace(' €', '');
      if (!categoria && r.categoria) { categoria = r.categoria; disegnaGettoni(); }
      if (!descrizione.value.trim()) descrizione.value = r.nome;
    };
    const daPagare = opz.ricorrente ? ricorrenti.find((r) => r.id === opz.ricorrente) || null : null;
    const pagamento = sceltaPagamento(ricorrenti, daPagare ? daPagare.id : null, compila);
    compila(daPagare);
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
      segmenti([['contanti', 'Contanti'], ['carta', 'Carta'], ['satispay', 'Satispay'], ['entrata', 'Entrata']], modo, scegliModo),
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
        else if (modo === 'satispay') Object.assign(m, { tipo: 'portafoglio', portafoglio: 'satispay', conto: 'satispay', centesimi: -c, categoria });
        else if (modo === 'carta') Object.assign(m, { tipo: 'spesa', provvisorio: F.spesaCarta(conto).provvisoria, conto, centesimi: -c, categoria });
        else Object.assign(m, { tipo: 'entrata', conto: 'bper', centesimi: c, categoria: null });
        if (modo !== 'entrata' && pagamento && pagamento.value) m.ricorrente = pagamento.value;
        if (!m.descrizione) m.descrizione = modo === 'entrata' ? 'Entrata' : (categoria ? nomeCategoria(categoria) : (modo === 'contanti' ? 'Spesa in contanti' : modo === 'satispay' ? 'Spesa con Satispay' : 'Spesa con la carta'));
        await api('POST', '/api/movimenti', m);
        avviso(modo === 'entrata' ? 'Entrata salvata' : 'Spesa salvata');
        mostra();
        return true;
      }
    });
    scegliModo(modo);
  }

  // ---------- modifica di un movimento ----------
  async function apriMovimento(m) {
    const daBusta = m.fonte === 'busta';
    // Un saldo di partenza o un allineamento si cambia solo eliminandolo e rifacendolo con "Allinea".
    const bloccato = daBusta || m.tipo === 'allineamento';
    const conCategoria = m.tipo === 'spesa' || m.tipo === 'portafoglio';
    const ricorrenti = conCategoria ? await api('GET', '/api/ricorrenti') : [];
    const pagamento = conCategoria ? sceltaPagamento(ricorrenti, m.ricorrente, null) : null;
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', value: F.euro(Math.abs(m.centesimi)).replace(' €', ''), disabled: bloccato });
    const data = el('input', { type: 'date', value: m.data, disabled: bloccato });
    const descrizione = el('input', { type: 'text', value: m.descrizione || '', maxlength: '120', disabled: daBusta });
    const nota = el('input', { type: 'text', value: m.nota || '', maxlength: '200' });
    const scelta = el('select', null, el('option', { value: '' }, '— Da sistemare —'),
      categorieScelte().map((c) => el('option', { value: c.id, selected: c.id === m.categoria }, c.nome)));
    const impara = el('input', { type: 'checkbox' });
    const testoRegola = el('input', { type: 'text', value: m.descrizione || '', maxlength: '80', 'aria-label': 'Testo da riconoscere' });
    const perRisparmio = m.tipo === 'spostamento';
    const sceltaRisparmio = perRisparmio ? el('select', { name: 'risparmio' }, el('option', { value: '' }, 'Nessuno'),
      risparmiMenu.map((v) => el('option', { value: v.id, selected: v.id === m.risparmio }, v.nome))) : null;
    const contenuto = el('div', null,
      el('p', { class: 'sotto' }, F.giorno(m.data), ' · ', CONTI[m.conto] || m.conto, m.provvisorio ? ' · provvisoria' : ''),
      el('label', null, 'Importo'), importo,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Data'), data),
        el('div', null, el('label', null, 'Descrizione'), descrizione)),
      conCategoria ? [el('label', null, 'Categoria'), scelta,
        el('label', { class: 'spunta' }, impara, 'Usa questa categoria anche per i prossimi movimenti che contengono:'), testoRegola,
        pagamento ? [el('label', null, 'È il pagamento di (bollette, rate…)'), pagamento] : null] : null,
      perRisparmio ? [el('label', null, 'Va nel risparmio'), sceltaRisparmio,
        el('p', { class: 'sotto' }, 'Il fondo, la polizza o il conto a cui va (o da cui torna): conta nel versato.')] : null,
      el('label', null, 'Nota'), nota,
      daBusta ? el('p', { class: 'sotto' }, 'Importo e data vengono dalla busta paga.') : null,
      m.tipo === 'allineamento' ? el('p', { class: 'sotto' }, 'Un saldo si cambia con «Allinea» nella Home. Qui puoi solo eliminarlo.') : null);
    finestra('Modifica', contenuto, {
      salva: async (errore) => {
        const c = F.leggiEuro(importo.value);
        if (c === null) { errore.textContent = 'Importo non valido'; return false; }
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const nuovo = Object.assign({}, m, {
          centesimi: (m.centesimi < 0 ? -1 : 1) * c, data: data.value,
          descrizione: descrizione.value.trim() || m.descrizione, nota: nota.value.trim() || null
        });
        if (perRisparmio) nuovo.risparmio = sceltaRisparmio.value || null;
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

  // ---------- vista Spese (movimenti) ----------
  function etichettaTipo(m) {
    switch (m.tipo) {
      case 'stipendio': return 'Stipendio';
      case 'entrata': return 'Entrata';
      case 'spostamento': return m.centesimi < 0 ? 'Messo da parte' : 'Ripreso dai risparmi';
      case 'carico': return m.portafoglio === 'satispay' ? 'Ricarica Satispay' : 'Prelievo';
      case 'giroconto': return 'Giroconto';
      case 'allineamento': return 'Saldo allineato';
      default: return nomeCategoria(m.categoria);
    }
  }
  function rigaMovimento(m, evidenzia) {
    const entrata = m.centesimi > 0;
    const nome = m.descrizione || etichettaTipo(m);
    const tipo = etichettaTipo(m) === nome ? '' : etichettaTipo(m) + ' · ';
    return el('button', { type: 'button', class: 'mov' + (evidenzia ? ' da-sistemare-riga' : ''), onclick: () => apriMovimento(m).catch((e) => avviso(e.message)) },
      el('span', { class: 'desc' },
        el('b', null, nome),
        el('span', null, tipo, CONTI[m.conto] || m.conto,
          m.provvisorio ? el('span', { class: 'etichetta-piccola avviso-e' }, 'provvisoria') : null,
          m.ricorrente ? el('span', { class: 'etichetta-piccola' }, 'pagamento fisso')
            : eFissa(m) ? el('span', { class: 'etichetta-piccola fissa-e' }, 'fissa') : null,
          m.nota ? ' · ' + m.nota : null)),
      cifra(m.centesimi, entrata ? 'piu' : ''));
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
  /** Il movimento rientra nella categoria del riepilogo del mese? (anche le voci "di sistema") */
  function nellaCategoria(m, id) {
    if (id === 'senza-categoria') return (m.tipo === 'spesa' || m.tipo === 'portafoglio') && !m.categoria;
    if (id === 'contanti-da-dividere') return m.tipo === 'carico' && m.portafoglio === 'contanti';
    if (id === 'satispay-da-dividere') return m.tipo === 'carico' && m.portafoglio === 'satispay';
    return m.categoria === id;
  }
  function pulisciRicerca() { cercato = ''; $('#cerca').value = ''; mostra(); }

  /** Filtro della pagina Spese: { fissa, categoria } (categoria null = tutto il gruppo), oppure null. */
  let filtroCategoria = null;
  const nomeGruppo = (fissa) => fissa ? 'Spese fisse' : 'Spese di tutti i giorni';
  async function vistaMovimenti() {
    if (cercato) {
      const trovati = await api('GET', '/api/movimenti?q=' + encodeURIComponent(cercato));
      return {
        testa: titolo('Risultati per «' + cercato + '»', el('button', { type: 'button', class: 'secondario', onclick: pulisciRicerca }, 'Torna al mese')),
        corpo: el('section', { class: 'scheda' },
          trovati.length >= 200 ? el('p', { class: 'sotto' }, 'Qui sotto i primi 200: scrivi qualcosa in più per restringere la ricerca.') : null,
          trovati.length ? el('div', { class: 'elenco' }, perGiorno(trovati)) : el('p', { class: 'vuoto' }, 'Nessun movimento trovato in nessun mese.'))
      };
    }
    const [daSistemare, elenco, r] = await Promise.all([api('GET', '/api/da-sistemare'), api('GET', '/api/movimenti?m=' + meseScelto), api('GET', '/api/mese?m=' + meseScelto)]);
    const f = filtroCategoria;
    const delFiltro = f ? r.categorie.filter((c) => c.fissa === f.fissa && (f.categoria === null || c.categoria === f.categoria)) : [];
    if (f && !delFiltro.length) filtroCategoria = null;
    const scelta = filtroCategoria ? { nome: f.categoria === null ? nomeGruppo(f.fissa) : delFiltro[0].nome + (f.fissa ? ' (fisse)' : '') } : null;
    const mostrati = scelta ? elenco.filter((m) => eFissa(m) === f.fissa && delFiltro.some((c) => nellaCategoria(m, c.categoria))) : elenco;
    const totale = r.categorie.reduce((a, c) => a + Math.max(0, c.speso), 0);
    const massimo = Math.max(1, ...r.categorie.map((c) => c.speso));
    const premuto = (fissa, categoria) => !!f && filtroCategoria === f && f.fissa === fissa && f.categoria === categoria;
    const scegli = (fissa, categoria) => { filtroCategoria = premuto(fissa, categoria) ? null : { fissa, categoria }; mostra(); };
    const nomeMese = F.meseEsteso(meseScelto).toLowerCase();

    const sinistra = el('div', { class: 'colonna' },
      daSistemare.length ? el('section', { class: 'scheda' },
        el('div', { class: 'testa-scheda' }, el('h2', null, 'Da sistemare (' + daSistemare.length + ')'),
          el('span', { class: 'sotto' }, 'Spese senza categoria: aprile e scegli dove metterle.')),
        el('div', { class: 'elenco' }, daSistemare.map((m) => rigaMovimento(m, true)))) : null,
      el('section', { class: 'scheda' },
        el('div', { class: 'testa-scheda' }, el('h2', null, 'Movimenti di ' + nomeMese), el('span', { class: 'spazio' }),
          el('span', { class: 'sotto' }, mostrati.length === 1 ? '1 movimento' : mostrati.length + ' movimenti')),
        scelta ? el('div', { class: 'filtro-attivo' }, 'Solo ', el('b', null, scelta.nome),
          el('button', { type: 'button', class: 'link', onclick: () => { filtroCategoria = null; mostra(); } }, 'Mostra tutti')) : null,
        mostrati.length ? el('div', { class: 'elenco' }, perGiorno(mostrati))
          : el('p', { class: 'vuoto' }, scelta ? 'Nessun movimento di questa categoria nell\'elenco del mese.' : 'Nessun movimento in questo mese. Usa "+ Spesa" per segnare una spesa in contanti.')));

    const destra = el('div', { class: 'colonna' },
      el('section', { class: 'scheda' },
        el('div', { class: 'testa-scheda' }, el('h2', null, 'Per categoria'), el('span', { class: 'spazio' }), cifra(totale)),
        r.categorie.length ? GRUPPI.map(([fissa, , colore]) => {
          const voci = r.categorie.filter((c) => c.fissa === fissa);
          if (!voci.length) return null;
          const nome = nomeGruppo(fissa);
          return [
            el('button', {
              type: 'button', class: 'filtro-gruppo', 'aria-pressed': premuto(fissa, null) ? 'true' : 'false',
              title: premuto(fissa, null) ? 'Mostra tutti i movimenti' : 'Mostra solo le ' + nome.toLowerCase(), onclick: () => scegli(fissa, null)
            }, el('i', { class: colore }), nome, el('span', { class: 'spazio' }), cifra(voci.reduce((t, c) => t + Math.max(0, c.speso), 0))),
            voci.map((c) => el('button', {
              type: 'button', class: 'filtro-cat' + (fissa ? ' fissa' : ''), 'aria-pressed': premuto(fissa, c.categoria) ? 'true' : 'false',
              title: premuto(fissa, c.categoria) ? 'Mostra tutti i movimenti' : 'Mostra solo ' + c.nome, onclick: () => scegli(fissa, c.categoria)
            },
              el('span', { class: 'nome' }, c.nome),
              el('span', null, cifra(c.speso), ' ', el('span', { class: 'quota' }, totale > 0 ? Math.round(100 * Math.max(0, c.speso) / totale) + '%' : '')),
              el('span', { class: 'traccia', 'aria-hidden': 'true' }, el('i', { style: 'width:' + (100 * Math.max(0, c.speso) / massimo) + '%' }))))];
        }).filter(Boolean)
          : el('p', { class: 'vuoto' }, 'Nessuna spesa in questo mese.'),
        r.categorie.length ? el('p', { class: 'sotto' }, 'Clic su un gruppo o su una categoria per vedere solo i suoi movimenti.') : null));

    return { testa: barraMese(), corpo: el('div', { class: 'colonne' }, sinistra, destra) };
  }

  // ---------- vista Pagamenti ----------
  const ignorati = () => { try { return JSON.parse(localStorage.getItem('qr-suggerimenti-ignorati') || '[]'); } catch (e) { return []; } };

  async function vistaPagamenti() {
    const o = oggi(), meseOggi = meseDi(o);
    const [elenco, suggeriti, r, fissi] = await Promise.all([api('GET', '/api/ricorrenti'), api('GET', '/api/ricorrenti/suggerimenti'),
      api('GET', '/api/mese?m=' + meseOggi), api('GET', '/api/spostamenti-fissi')]);
    const fineMese = meseOggi + '-' + due(giorniNelMese(meseOggi));
    let pagati = 0, ritardo = 0;
    // Prima quelli con una scadenza (i ritardi vengono per primi perché hanno la data più vecchia), poi quelli finiti.
    const ordinati = elenco.slice().sort((a, b) => (a.prossimaScadenza || '9999').localeCompare(b.prossimaScadenza || '9999') || a.nome.localeCompare(b.nome));
    const righe = ordinati.map((p) => {
      let stato, prossimo = null;
      if (!p.prossimaScadenza) stato = el('span', { class: 'stato-pag pagato' }, 'Finito');
      else {
        const q = F.quando(p.prossimaScadenza, o);
        prossimo = el('span', { class: 'quando ' + q.stato }, q.stato === 'ritardo' ? icona('i-attenzione') : null, q.testo);
        if (p.prossimaScadenza < o) { stato = el('span', { class: 'stato-pag ritardo' }, 'In ritardo'); ritardo++; }
        else if (p.prossimaScadenza > fineMese) {
          stato = el('span', { class: 'stato-pag pagato' }, 'Pagato questo mese'); pagati++;
          prossimo = el('span', { class: 'quando' }, 'prossimo il ' + F.breve(p.prossimaScadenza));
        } else stato = el('span', { class: 'stato-pag dapagare' }, 'Da pagare');
      }
      return el('button', { type: 'button', class: 'mov', onclick: () => apriRicorrente(p) },
        el('span', { class: 'desc' },
          el('b', null, p.nome),
          el('span', null, [FREQUENZE[p.frequenzaMesi], p.categoria ? nomeCategoria(p.categoria) : null].filter(Boolean).join(' · '),
            prossimo ? ' · ' : null, prossimo)),
        stato,
        el('span', { class: 'cifra' }, p.variabile ? 'circa ' : '', soldi(p.importoPrevisto)));
    });
    const via = ignorati();
    const proposti = suggeriti.filter((s) => !via.includes(s.testo));
    const aggiungi = el('button', { type: 'button', class: 'principale', onclick: () => apriRicorrente(null) }, '+ Aggiungi pagamento');

    const schedaFissi = fissi.length ? el('section', { class: 'scheda scheda-fissi' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Spostamenti fissi')),
      el('p', { class: 'sotto' }, 'Si segnano da soli nel giorno previsto.'),
      el('div', { class: 'elenco' }, fissi.map((f) => el('button', { type: 'button', class: 'mov', onclick: () => apriSpostamentoFisso(f) },
        el('span', { class: 'desc' }, el('b', null, f.modello.descrizione || 'Spostamento'),
          el('span', null, FREQUENZE[f.frequenzaMesi] + ' · ' + (f.prossima ? 'prossimo il ' + F.breve(f.prossima) : 'Finito'))),
        cifra(Math.abs(f.modello.centesimi)))))) : null;
    const sinistra = el('div', { class: 'colonna' }, el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Bollette, rate e abbonamenti'), el('span', { class: 'spazio' }),
        el('span', { class: 'sotto' }, elenco.length === 1 ? '1 pagamento' : elenco.length + ' pagamenti')),
      el('p', { class: 'sotto' }, 'Quelli non ancora pagati entrano in "Ancora da pagare" del mese. Clic su un pagamento per modificarlo.'),
      righe.length ? el('div', { class: 'elenco' }, righe)
        : el('p', { class: 'vuoto' }, 'Nessun pagamento fisso. Aggiungi luce, gas, telefono, assicurazioni, abbonamenti e rate.')), schedaFissi);

    const riepilogo = el('section', { class: 'scheda riepilogo' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Questo mese')),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Ancora da pagare', el('div', { class: 'sotto' },
        r.daPagareVoci.length === 1 ? '1 scadenza' : r.daPagareVoci.length + ' scadenze')), cifra(r.daPagare)),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'In ritardo'), el('span', { class: 'cifra' + (ritardo ? ' stato-pag ritardo' : '') }, String(ritardo))),
      el('div', { class: 'riga' }, el('span', { class: 'nome' }, 'Già pagati questo mese'), el('span', { class: 'cifra' }, String(pagati))));

    const destra = el('div', { class: 'colonna' }, riepilogo,
      proposti.length ? el('section', { class: 'scheda' },
        el('div', { class: 'testa-scheda' }, el('h2', null, 'Suggeriti')),
        el('p', { class: 'sotto' }, 'Spese che si ripetono ogni mese: vuoi seguirle tra i pagamenti fissi?'),
        el('div', { class: 'elenco' }, proposti.map((s) => el('div', { class: 'mov' },
          el('span', { class: 'desc' }, el('b', null, s.nome), el('span', null, 'Ogni mese · ultima il ' + F.breve(s.inizio)),
            el('div', { class: 'azioni-riga' },
              el('button', { type: 'button', class: 'link', onclick: () => apriRicorrente(Object.assign({}, s, { inizio: aggiungiMesiData(s.inizio, 1) })) }, 'Aggiungi'),
              el('button', { type: 'button', class: 'link', onclick: () => { localStorage.setItem('qr-suggerimenti-ignorati', JSON.stringify(ignorati().concat([s.testo]))); mostra(); } }, 'Ignora'))),
          cifra(s.centesimi))))) : null);

    return { testa: titolo('Rate e contratti', aggiungi), corpo: el('div', { class: 'colonne' }, sinistra, destra) };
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

  /** Modifica di uno spostamento fisso: importo, frequenza e fine; "Non ripetere più" lo ferma. */
  function apriSpostamentoFisso(f) {
    const nome = f.modello.descrizione || 'questo spostamento';
    const importo = el('input', { type: 'text', inputmode: 'decimal', class: 'importo', name: 'importo', autofocus: true, 'aria-label': 'Importo in euro',
      value: F.euro(Math.abs(f.modello.centesimi)).replace(' €', '') });
    const frequenza = el('select', { name: 'frequenza' }, Object.entries(FREQUENZE).map(([v, t]) => el('option', { value: v, selected: Number(v) === f.frequenzaMesi }, t)));
    const fino = el('input', { type: 'date', name: 'fino', value: f.fine || '' });
    finestra('Spostamento fisso', el('div', null,
      el('p', { class: 'sotto' }, nome + (f.prossima ? ' · prossimo il ' + F.breve(f.prossima) : ' · finito')),
      el('label', null, 'Importo'), importo,
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Quanto spesso'), frequenza),
        el('div', null, el('label', null, 'Fino al (facoltativo)'), fino)),
      el('p', { class: 'sotto' }, 'Le modifiche valgono per i prossimi: quelli già segnati restano come sono.')), {
      salva: async (errore) => {
        const c = F.leggiEuro(importo.value);
        if (c === null || c <= 0) { errore.textContent = 'Importo non valido'; return false; }
        if (fino.value && fino.value < f.inizio) { errore.textContent = 'La data di fine viene prima del primo spostamento'; return false; }
        await api('POST', '/api/spostamenti-fissi', {
          id: f.id, modello: Object.assign({}, f.modello, { centesimi: f.modello.centesimi < 0 ? -c : c }),
          frequenzaMesi: Number(frequenza.value), inizio: f.inizio, fine: fino.value || null
        });
        avviso('Spostamento fisso salvato');
        mostra();
        return true;
      },
      etichettaElimina: 'Non ripetere più',
      elimina: async () => {
        if (!confirm('Non ripetere più «' + nome + '»? Gli spostamenti già segnati restano.')) return false;
        await api('DELETE', '/api/spostamenti-fissi/' + encodeURIComponent(f.id));
        avviso('Non si ripete più');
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
          m.speseFisse ? el('div', { class: 't-riga di-cui' }, el('span', null, 'di cui fisse'), el('span', null, soldi(m.speseFisse))) : null,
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
    const nav = el('div', { class: 'mese-nav' },
      freccia('Anno prima', 'i-sx', () => { annoScelto--; mostra(); }),
      el('h1', null, String(annoScelto)),
      freccia('Anno dopo', 'i-dx', () => { annoScelto++; mostra(); }));
    if (!conDati.length) return { testa: nav, corpo: el('section', { class: 'scheda' }, el('p', { class: 'vuoto' }, 'Nessun dato per il ' + annoScelto + '.')) };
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
    const categorieAnno = el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Dove sono andati i soldi')),
      r.categorie.length ? GRUPPI.map(([fissa, nome, colore]) => {
        const voci = r.categorie.filter((c) => !!c.fissa === fissa);
        if (!voci.length) return null;
        return [el('div', { class: 'gruppo-cat' }, el('i', { class: colore }), nome, el('span', { class: 'spazio' }), cifra(voci.reduce((t, c) => t + c.speso, 0))),
          voci.map((c) => el('div', { class: 'cat-barra' + (fissa ? ' fissa' : '') },
            el('span', null, c.nome),
            cifra(c.speso),
            el('span', { class: 'traccia', 'aria-hidden': 'true' }, el('i', { style: 'width:' + Math.max(0, 100 * c.speso / massimo) + '%' }))))];
      }).filter(Boolean)
        : el('p', { class: 'vuoto' }, "Nessuna spesa nell'anno."));
    return {
      testa: nav,
      corpo: el('div', { class: 'colonna' },
        el('div', { class: 'colonne' },
          el('section', { class: 'scheda' }, el('div', { class: 'testa-scheda' }, el('h2', null, 'Entrate e spese mese per mese')), graficoAnno(r.mesi)),
          categorieAnno),
        el('section', { class: 'scheda' },
          el('div', { class: 'testa-scheda' }, el('h2', null, 'Mese per mese')),
          el('p', { class: 'sotto' }, 'Il risparmio vero (entrate meno spese) compare quando il mese è chiuso, a partire dal primo mese in cui hai segnato le spese.'),
          tabella))
    };
  }

  // ---------- risparmi: fondi, polizze e il riepilogo ----------
  let risparmiMenu = [];
  const TIPI_RISPARMIO = { fondo: 'Fondo pensione', polizza: 'Polizza o investimento', conto: 'Conto deposito o libretto' };
  const hrefRisparmio = (id) => '#risparmio/' + encodeURIComponent(id);
  /** "2026-12-08" → "8 dicembre 2026" */
  function dataEstesa(data) { const [a, m, g] = data.split('-').map(Number); return g + ' ' + F.MESI[m - 1] + ' ' + a; }
  /** "2026-12-08" → "8 dic 2026" */
  function dataBreve(data) { return F.breve(data) + ' ' + data.slice(0, 4); }
  /** Guadagno con il segno: "+100,00 €", "−20,00 €". */
  function segnato(c) { return nascosti ? '••••' : (c > 0 ? '+' : '') + F.euro(c); }
  function percento(p) {
    if (nascosti || p === null || p === undefined) return '';
    return (p > 0 ? '+' : p < 0 ? '−' : '') + F.numero(Math.abs(p), 1) + '%';
  }
  const classeGuadagno = (c) => (c > 0 ? 'su' : c < 0 ? 'giu' : '');
  /** Come leggiEuro, ma accetta anche zero (un fondo appena aperto). */
  function euroOZero(t) { return /^\s*0+([.,]0+)?\s*€?\s*$/.test(String(t || '')) ? 0 : F.leggiEuro(t); }
  function vaiA(hash) { if (location.hash === hash) mostra(); else location.hash = hash; }

  /** Il gruppo "Risparmi" nel menu: titolo, una voce per fondo o polizza, Azioni, + Aggiungi. */
  async function aggiornaMenuRisparmi() {
    try { risparmiMenu = (await api('GET', '/api/risparmi')).voci; } catch (e) { return; }
    $('#menu-risparmi').replaceChildren(
      el('a', { class: 'titolo-gruppo', href: '#risparmi' }, 'Risparmi'),
      ...risparmiMenu.map((v) => el('a', { class: 'voce', href: hrefRisparmio(v.id), title: v.nome }, icona('i-risparmi'), el('span', { class: 'nome-voce' }, v.nome))),
      el('a', { class: 'voce', href: '#azioni' }, icona('i-azioni'), 'Azioni'),
      el('button', { type: 'button', class: 'aggiungi-menu', onclick: () => apriRisparmio(null) }, el('span', { class: 'piu', 'aria-hidden': 'true' }, '+'), ' Aggiungi'));
    segnaVoceAttiva();
  }

  async function vistaRisparmi() {
    const r = await api('GET', '/api/risparmi');
    const az = r.azioni;
    const testa = titolo('Risparmi', el('span', { class: 'spazio' }),
      el('button', { type: 'button', class: 'secondario', onclick: () => apriRisparmio(null) }, '+ Aggiungi'));
    if (!r.voci.length && !az.righe.length) {
      return {
        testa,
        corpo: el('section', { class: 'scheda vuota-grande' },
          el('h2', null, 'Tieni d\'occhio i tuoi risparmi'),
          el('p', null, 'Aggiungi i fondi pensione, le polizze, i conti deposito e gli investimenti: per ognuno vedi quanto hai versato, quanto vale e quanto hai guadagnato. Le azioni si aggiungono dalla pagina Azioni.'),
          el('div', { class: 'azioni' },
            el('button', { type: 'button', class: 'principale', onclick: () => apriRisparmio(null) }, '+ Aggiungi'),
            el('a', { class: 'vedi', href: '#azioni' }, 'Vai alle azioni')))
      };
    }
    const righe = r.voci.map((v) => ({
      nome: v.nome, href: hrefRisparmio(v.id), valore: v.valore, data: v.dataValore, versato: v.versatoAllaData,
      guadagno: v.guadagno, percento: v.percento, stimato: v.stimato,
      tipo: (TIPI_RISPARMIO[v.tipo] || v.tipo) + (v.tasso ? ' · ' + F.numero(v.tasso, 3) + '% l\'anno' : '')
    }));
    if (az.righe.length) {
      const date = az.righe.filter((x) => x.quantita !== 0 && x.dataPrezzo).map((x) => x.dataPrezzo).sort();
      righe.push({
        nome: 'Azioni', href: '#azioni', valore: az.valore, data: date[0] || null, versato: az.pagatoNetto,
        guadagno: az.guadagno, percento: az.percento, tipo: az.righe.length === 1 ? '1 titolo' : az.righe.length + ' titoli'
      });
    }
    const conValore = righe.filter((x) => x.valore !== null);
    const totVersato = conValore.reduce((t, x) => t + x.versato, 0);
    const totGuadagno = conValore.reduce((t, x) => t + (x.guadagno || 0), 0);
    const totPercento = totVersato > 0 ? totGuadagno * 100 / totVersato : null;
    const senzaValore = righe.filter((x) => x.valore === null);
    const eroe = el('section', { class: 'scheda eroe' },
      el('div', { class: 'riga-alta' }, el('span', { class: 'etichetta' }, 'Totale dei risparmi')),
      el('div', { class: 'grande' }, r.totale === null ? '—' : soldi(r.totale)),
      r.totale !== null ? el('div', { class: 'dettaglio' }, 'Versato ', el('b', null, soldi(totVersato)), ' · guadagno ',
        el('b', { class: 'cifra ' + classeGuadagno(totGuadagno) }, segnato(totGuadagno)), percento(totPercento) ? ' (' + percento(totPercento) + ')' : '') : null,
      r.dataPiuVecchia ? el('p', { class: 'avviso-date' }, icona('i-attenzione'), 'Valori di date diverse: il più vecchio è del ' + dataEstesa(r.dataPiuVecchia) + '.') : null);
    const tabella = el('table', { class: 'tabella tabella-risparmi' },
      el('thead', null, el('tr', null, ['Voce', 'Valore', 'Al', 'Versato o pagato', 'Guadagno', '%'].map((t) => el('th', { scope: 'col' }, t)))),
      el('tbody', null, righe.map((x) => el('tr', null,
        el('td', null, el('a', { class: 'link-voce', href: x.href }, x.nome), el('span', { class: 'tipo-voce' }, x.tipo)),
        el('td', null, x.valore === null ? '—' : soldi(x.valore)),
        el('td', null, x.data ? dataBreve(x.data) + (x.stimato ? ' · stima' : '') : '—'),
        el('td', null, soldi(x.versato)),
        el('td', { class: x.guadagno === null ? null : 'cifra ' + classeGuadagno(x.guadagno) }, x.guadagno === null ? '—' : segnato(x.guadagno)),
        el('td', null, percento(x.percento))))),
      el('tfoot', null, el('tr', null,
        el('th', { scope: 'row' }, 'Totale'), el('th', null, r.totale === null ? '—' : soldi(r.totale)), el('th', null, ''),
        el('th', null, soldi(totVersato)), el('th', { class: 'cifra ' + classeGuadagno(totGuadagno) }, segnato(totGuadagno)), el('th', null, percento(totPercento)))));
    return {
      testa,
      corpo: el('div', { class: 'colonna' }, eroe,
        el('section', { class: 'scheda' },
          el('div', { class: 'testa-scheda' }, el('h2', null, 'Tutte le voci'), el('span', { class: 'sotto' }, 'il guadagno confronta valore e versato alla stessa data')),
          tabella,
          senzaValore.length ? el('p', { class: 'sotto' }, senzaValore.map((x) => '«' + x.nome + '»').join(', ') + (senzaValore.length === 1 ? ' non ha' : ' non hanno') + ' ancora un valore: non entra nel totale.') : null))
    };
  }

  async function vistaRisparmio(id) {
    const d = await api('GET', '/api/risparmi/' + encodeURIComponent(id));
    const r = d.risparmio, x = d.risultato;
    const aQuote = r.modo === 'quote';
    const conto = r.tipo === 'conto';
    const testa = titolo(r.nome,
      r.sito ? el('a', { class: 'vedi', href: r.sito, target: '_blank', rel: 'noopener' }, 'Apri il sito ↗') : null,
      el('span', { class: 'spazio' }),
      el('button', { type: 'button', class: 'secondario', onclick: () => apriRisparmio(r) }, 'Modifica'));

    const riquadro = (nome, testo, nota, classe) => el('div', { class: 'riquadro-ris' },
      el('span', { class: 'nome' }, nome), el('span', { class: 'cifra ' + (classe || '') }, testo), nota ? el('span', { class: 'nota' }, nota) : null);
    const riquadri = [
      riquadro(conto ? 'Saldo' : 'Valore', x.valore === null ? '—' : soldi(x.valore),
        x.stimato ? ['stimato · dalla banca ', el('b', null, soldi(x.saldoBanca)), ' al ' + dataBreve(x.dataSaldoBanca)]
          : x.dataValore ? 'al ' + dataEstesa(x.dataValore) : null),
      riquadro('Versato', soldi(x.versatoAllaData),
        x.valore !== null && x.versatoOggi !== x.versatoAllaData ? ['oggi ', el('b', null, soldi(x.versatoOggi))] : x.dataValore ? 'alla stessa data' : null),
      riquadro(conto ? 'Interessi' : 'Guadagno', x.guadagno === null ? '—' : segnato(x.guadagno), percento(x.percento) || null, x.guadagno === null ? '' : classeGuadagno(x.guadagno)),
      riquadro('Versato quest\'anno', soldi(x.versatoAnno), r.testoBusta ? 'dalle buste paga e dal conto' : 'dai movimenti del conto')];
    if (conto && x.tasso) riquadri.splice(3, 0, riquadro('Interesse annuo', F.numero(x.tasso, 3) + '%',
      ['lordo · circa ', el('b', null, soldi(x.interesseAnno)), ' netti in un anno']));
    if (aQuote) {
      riquadri.push(
        riquadro('Valore della quota', x.valoreQuota === null ? '—' : F.numero(x.valoreQuota, 6) + ' €', x.meseQuota ? F.meseEsteso(x.meseQuota) : 'non ancora letto'),
        riquadro('Quote', x.quote === null ? '—' : nascosti ? '••••' : F.numero(x.quote, 3), x.quote === null ? null : x.quoteStimate ? 'stimate' : 'scritte da te'));
    }

    const note = [];
    if (r.testoBusta) note.push([false, 'I contributi arrivano al fondo qualche settimana dopo la busta: il valore sul sito può non avere ancora gli ultimi.']);
    if (x.stimato) note.push([false, 'Il saldo cresce da solo ogni giorno con l\'interesse annuo, tolto il 26% di tasse. Quando copi il saldo dalla banca con "Aggiorna il saldo", riparte da lì.']);
    if (x.senzaAzienda) note.push([true, 'Quota dell\'azienda non indicata in busta: nell\'ultima busta c\'è solo la tua.']);
    if (aQuote && x.valoreQuota === null) note.push([true, 'Il valore della quota non è ancora stato letto dalla pagina del fondo: serve la connessione a internet.']);
    else if (aQuote && x.meseQuota && x.meseQuota < meseDopo(meseDi(oggi()), -2)) note.push([true, 'Valore della quota non aggiornato: l\'ultimo letto è di ' + F.meseEsteso(x.meseQuota).toLowerCase() + '.']);

    const date = new Set(x.puntiValore.concat(x.puntiVersato).map((p) => p.data));
    const schedaGrafico = el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, conto ? 'Saldo e versato nel tempo' : 'Valore e versato nel tempo'), el('span', { class: 'spazio' }),
        el('button', { type: 'button', class: 'principale', onclick: () => apriValore(r) }, conto ? 'Aggiorna il saldo' : 'Aggiorna il valore')),
      date.size > 1 ? graficoRisparmio(x.puntiValore, x.puntiVersato, 'Versato', conto ? 'Saldo' : 'Valore')
        : el('p', { class: 'vuoto' }, 'Il grafico si riempie con i prossimi aggiornamenti e versamenti.'));

    // Aggiornamenti: il più vecchio con il versato è la partenza.
    const conVersato = d.valori.filter((v) => v.versato !== null);
    const partenza = conVersato.length ? conVersato[conVersato.length - 1].id : null;
    const elencoValori = el('div', { class: 'elenco-valori' }, d.valori.map((v) => el('div', { class: 'riga', 'data-partenza': v.id === partenza ? '1' : null },
      el('span', { class: 'data' }, dataBreve(v.data)),
      el('span', { class: 'desc' },
        el('b', null, aQuote ? (v.quote === null ? '—' : (nascosti ? '••••' : F.numero(v.quote, 6)) + ' quote') : (v.valore === null ? '—' : soldi(v.valore))),
        v.id === partenza ? el('span', { class: 'etichetta-piccola' }, 'partenza') : null,
        v.versato === null ? null : el('span', { class: 'versato' }, 'versato in tutto ' + soldi(v.versato))),
      el('button', {
        type: 'button', class: 'link elimina', 'aria-label': 'Elimina l\'aggiornamento del ' + dataEstesa(v.data),
        onclick: () => (v.id === partenza && conVersato.length === 1 ? avviso('È il punto di partenza: non si può eliminare')
          : eliminaValore(v).catch((e) => avviso(e.message)))
      }, 'Elimina'))));

    const versamenti = d.contributi.map((c) => ({
      data: c.mese + '-' + due(giorniNelMese(c.mese)), titolo: 'Busta di ' + F.meseEsteso(c.mese).toLowerCase(),
      dettaglio: ['tu ' + soldi(c.lavoratore), 'azienda ' + soldi(c.azienda), c.tfr ? 'TFR ' + soldi(c.tfr) : null].filter(Boolean).join(' · '),
      centesimi: c.lavoratore + c.azienda + c.tfr, movimento: null
    })).concat(d.movimenti.map((m) => ({
      data: m.data, titolo: m.descrizione || (m.centesimi < 0 ? 'Versamento dal conto' : 'Riscatto'),
      dettaglio: dataEstesa(m.data) + ' · ' + (CONTI[m.conto] || m.conto), centesimi: -m.centesimi, movimento: m
    }))).sort((a, b) => (a.data < b.data ? 1 : a.data > b.data ? -1 : 0));
    let tutti = false;
    const boxVersamenti = el('div', { class: 'elenco' });
    const disegnaVersamenti = () => {
      const riga = (v) => el(v.movimento ? 'button' : 'div', {
        type: v.movimento ? 'button' : null, class: 'mov',
        onclick: v.movimento ? () => apriMovimento(v.movimento).catch((e) => avviso(e.message)) : null
      }, el('span', { class: 'desc' }, el('b', null, v.titolo), el('span', null, v.dettaglio)), cifra(v.centesimi, v.centesimi < 0 ? 'meno' : ''));
      boxVersamenti.replaceChildren(...(tutti ? versamenti : versamenti.slice(0, 12)).map(riga));
      if (!tutti && versamenti.length > 12) {
        boxVersamenti.append(el('button', { type: 'button', class: 'link', onclick: () => { tutti = true; disegnaVersamenti(); } }, 'Mostra tutti (' + versamenti.length + ')'));
      }
    };
    disegnaVersamenti();

    return {
      testa,
      corpo: el('div', { class: 'colonna' },
        el('div', { class: 'riquadri' + (aQuote ? ' sei' : '') }, riquadri),
        note.length ? el('ul', { class: 'note-ris' }, note.map(([attenzione, t]) => el('li', { class: attenzione ? 'attenzione' : null }, attenzione ? icona('i-attenzione') : null, t))) : null,
        schedaGrafico,
        el('div', { class: 'colonne pari' },
          el('section', { class: 'scheda' }, el('div', { class: 'testa-scheda' }, el('h2', null, 'Aggiornamenti'), el('span', { class: 'sotto' }, conto ? 'saldi copiati dalla banca' : 'valori copiati dal sito')), elencoValori),
          el('section', { class: 'scheda' }, el('div', { class: 'testa-scheda' }, el('h2', null, 'Versamenti'), el('span', { class: 'sotto' }, 'contano nel versato')),
            versamenti.length ? boxVersamenti
              : el('p', { class: 'vuoto' }, r.testoBusta ? 'Ancora nessun contributo letto dalle buste paga.'
                : 'Nessun versamento collegato. Puoi collegare un movimento «messo da parte» a questo risparmio dalla sua scheda.'))))
    };
  }

  async function eliminaValore(v) {
    await api('DELETE', '/api/valori-risparmio/' + encodeURIComponent(v.id));
    avviso('Aggiornamento eliminato', async () => { await api('POST', '/api/valori-risparmio/' + encodeURIComponent(v.id) + '/ripristina'); mostra(); });
    mostra();
  }

  /** Nuovo risparmio (r null) o modifica. Da nuovo chiede anche il punto di partenza. */
  function apriRisparmio(r) {
    const nuovo = !r;
    r = r || { tipo: 'fondo', modo: 'valore' };
    let tipo = r.tipo, modo = r.modo;
    const campo = (nome, attr) => el('input', Object.assign({ type: 'text', name: nome }, attr));
    const nome = campo('nome', { value: r.nome || '', maxlength: '80', autofocus: true, placeholder: 'Es. Fondo pensione, Polizza vita, Libretto' });
    const sito = campo('sito', { inputmode: 'url', value: r.sito || '', placeholder: 'https://… (facoltativo)' });
    const testoBusta = campo('testoBusta', { value: r.testoBusta || '', maxlength: '60', placeholder: 'Il nome del fondo come compare nella busta' });
    const paginaQuota = campo('paginaQuota', { inputmode: 'url', value: r.paginaQuota || '', placeholder: 'https://… pagina con i valori mensili della quota' });
    const data = el('input', { type: 'date', name: 'data', value: oggi() });
    const versato = campo('versato', { inputmode: 'decimal', placeholder: '0,00' });
    const valore = campo('valore', { inputmode: 'decimal', placeholder: '0,00' });
    const quote = campo('quote', { inputmode: 'decimal', placeholder: 'Es. 1.234,567' });
    const tasso = campo('tasso', { inputmode: 'decimal', value: r.tasso ? F.numero(r.tasso, 3) : '', placeholder: 'Es. 3,25' });
    const bloccoTasso = el('div', null, el('label', null, 'Interesse annuo lordo, % (facoltativo)'), tasso,
      el('p', { class: 'sotto' }, 'Quello del contratto, prima delle tasse. Il saldo crescerà da solo ogni giorno, tolto il 26% di tasse.'));
    const bloccoBusta = el('div', null, el('label', null, 'Come compare nella busta paga (facoltativo)'), testoBusta,
      el('p', { class: 'sotto' }, 'Se lo scrivi, il programma legge da solo dalle buste i tuoi contributi, quelli dell\'azienda e il TFR.'));
    const bloccoPagina = el('div', null, el('label', null, 'Pagina con i valori della quota'), paginaQuota,
      el('p', { class: 'sotto' }, 'La pagina pubblica del fondo con il valore della quota del tuo comparto, mese per mese.'));
    const etichettaValore = el('label', null, 'Quanto vale');
    const rigaValore = el('div', null, etichettaValore, valore);
    const spiegazione = el('p', { class: 'sotto' });
    // Il segmento del modo si ridisegna: un conto torna sempre a "Lo scrivo io".
    const bloccoModo = el('div');
    const disegnaModo = () => bloccoModo.replaceChildren(el('label', null, 'Come conosco il valore'),
      segmenti([['valore', 'Lo scrivo io'], ['quote', 'Quote × valore pubblico']], modo, (v) => { modo = v; aggiorna(); }));
    const rigaQuote = el('div', null, el('label', null, 'Numero di quote'), quote);
    const aggiorna = () => {
      const conto = tipo === 'conto';
      bloccoBusta.hidden = tipo !== 'fondo';
      bloccoModo.hidden = conto;
      bloccoTasso.hidden = !conto;
      etichettaValore.textContent = conto ? 'Saldo' : 'Quanto vale';
      spiegazione.textContent = conto ? 'Dall\'app della banca: la data, quanto ci hai messo in tutto e il saldo.'
        : 'Copialo dal sito: la data, quanto hai versato in tutto e quanto vale.';
      bloccoPagina.hidden = modo !== 'quote';
      rigaValore.hidden = modo === 'quote';
      rigaQuote.hidden = modo !== 'quote';
    };
    const contenuto = el('div', null,
      el('label', null, 'Nome'), nome,
      el('label', null, 'Che cos\'è'), segmenti(Object.keys(TIPI_RISPARMIO).map((k) => [k, TIPI_RISPARMIO[k]]), tipo, (v) => {
        tipo = v;
        if (tipo === 'conto' && modo !== 'valore') { modo = 'valore'; disegnaModo(); }
        aggiorna();
      }),
      el('label', null, 'Sito (facoltativo)'), sito,
      bloccoTasso,
      bloccoBusta,
      bloccoModo,
      bloccoPagina,
      nuovo ? [el('h3', null, 'Punto di partenza'),
        spiegazione,
        el('div', { class: 'due' }, el('div', null, el('label', null, 'Data'), data), el('div', null, el('label', null, 'Versato in tutto'), versato)),
        rigaValore, rigaQuote] : null);
    disegnaModo();
    aggiorna();
    finestra(nuovo ? 'Nuovo risparmio' : 'Modifica «' + r.nome + '»', contenuto, {
      salva: async (errore) => {
        if (!nome.value.trim()) { errore.textContent = 'Scrivi il nome'; return false; }
        // Interesse annuo: vuoto o 0 = il saldo non cresce; da 0 a 20 con al massimo 3 decimali.
        let t = null;
        const testoTasso = tasso.value.trim();
        if (tipo === 'conto' && testoTasso) {
          t = F.leggiPercentuale(testoTasso);
          if (t === null || t > 20 || Math.abs(t * 1000 - Math.round(t * 1000)) > 1e-6) { errore.textContent = 'L\'interesse annuo deve essere un numero tra 0 e 20, per esempio 2,5'; return false; }
          if (t === 0) t = null;
        }
        const dati = Object.assign({}, r, {
          tasso: t,
          nome: nome.value.trim(), tipo, modo, sito: sito.value.trim() || null,
          testoBusta: tipo === 'fondo' ? (testoBusta.value.trim() || null) : null,
          paginaQuota: modo === 'quote' ? (paginaQuota.value.trim() || null) : null
        });
        if (modo === 'quote' && !dati.paginaQuota) { errore.textContent = 'Scrivi l\'indirizzo della pagina con i valori della quota'; return false; }
        if (nuovo) {
          const v = euroOZero(versato.value);
          if (v === null) { errore.textContent = 'Versato non valido'; return false; }
          if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
          dati.partenza = { data: data.value, versato: v };
          if (modo === 'quote') {
            const q = F.leggiNumero(quote.value);
            if (q === null) { errore.textContent = 'Numero di quote non valido'; return false; }
            dati.partenza.quote = q;
          } else {
            const val = euroOZero(valore.value);
            if (val === null) { errore.textContent = 'Valore non valido'; return false; }
            dati.partenza.valore = val;
          }
        }
        const salvato = await api('POST', '/api/risparmi', dati);
        await aggiornaMenuRisparmi();
        avviso(nuovo ? 'Aggiunto' : 'Salvato');
        vaiA(hrefRisparmio(salvato.id));
        return true;
      },
      elimina: nuovo ? null : async () => {
        await api('DELETE', '/api/risparmi/' + encodeURIComponent(r.id));
        await aggiornaMenuRisparmi();
        avviso('Eliminato', async () => {
          await api('POST', '/api/risparmi/' + encodeURIComponent(r.id) + '/ripristina');
          await aggiornaMenuRisparmi();
          vaiA(hrefRisparmio(r.id));
        });
        vaiA('#risparmi');
        return true;
      }
    });
  }

  /** "Aggiorna il valore": data, valore (o quote) e, se il sito lo mostra, il versato totale. */
  function apriValore(r) {
    const aQuote = r.modo === 'quote';
    const conto = r.tipo === 'conto';
    const data = el('input', { type: 'date', name: 'data', value: oggi() });
    const valore = el('input', { type: 'text', name: aQuote ? 'quote' : 'valore', inputmode: 'decimal', autofocus: true, placeholder: aQuote ? 'Es. 1.234,567' : '0,00' });
    const versato = el('input', { type: 'text', name: 'versato', inputmode: 'decimal', placeholder: 'Facoltativo' });
    const contenuto = el('div', null,
      el('div', { class: 'due' },
        el('div', null, el('label', null, 'Data'), data),
        el('div', null, el('label', null, aQuote ? 'Numero di quote' : conto ? 'Saldo' : 'Quanto vale'), valore)),
      el('label', null, 'Versato in tutto (facoltativo)'), versato,
      el('p', { class: 'sotto' }, 'Scrivilo se il sito lo mostra: il conto del versato si rimette in pari da qui in avanti.'));
    finestra(conto ? 'Aggiorna il saldo' : 'Aggiorna il valore', contenuto, {
      salva: async (errore) => {
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const dati = { risparmio: r.id, data: data.value };
        if (aQuote) {
          const q = F.leggiNumero(valore.value);
          if (q === null) { errore.textContent = 'Numero di quote non valido'; return false; }
          dati.quote = q;
        } else {
          const v = euroOZero(valore.value);
          if (v === null) { errore.textContent = 'Valore non valido'; return false; }
          dati.valore = v;
        }
        if (versato.value.trim()) {
          const v = euroOZero(versato.value);
          if (v === null) { errore.textContent = 'Versato non valido'; return false; }
          dati.versato = v;
        }
        await api('POST', '/api/valori-risparmio', dati);
        avviso(conto ? 'Saldo aggiornato' : 'Valore aggiornato');
        mostra();
        return true;
      }
    });
  }

  /** Valore (linea con punti) e versato (linea a gradini) nel tempo, su un solo asse in euro. */
  function graficoRisparmio(puntiValore, puntiVersato, etichettaVersato, etichettaValore = 'Valore') {
    const W = 760, H = 270, sx = 64, dx = 84, su = 14, giu = 28;
    const larg = W - sx - dx, alt = H - su - giu;
    const GIORNO = 86400000;
    const tempo = (d) => Date.UTC(+d.slice(0, 4), +d.slice(5, 7) - 1, +d.slice(8, 10));
    const tutti = puntiValore.concat(puntiVersato).map((p) => tempo(p.data));
    let t0 = Math.min(...tutti), t1 = Math.max(...tutti);
    if (t1 - t0 < 60 * GIORNO) { t0 -= 30 * GIORNO; t1 += 30 * GIORNO; }
    const massimo = Math.max(0, ...puntiValore.map((p) => p.centesimi), ...puntiVersato.map((p) => p.centesimi));
    const { top, passo } = scalaBella(massimo);
    const xt = (t) => sx + (t - t0) / (t1 - t0) * larg;
    const x = (d) => xt(tempo(d));
    const y = (v) => su + alt - Math.max(0, Math.min(v, top)) / top * alt;
    const stile = getComputedStyle(document.documentElement);
    const c1 = stile.getPropertyValue('--serie-1').trim(), c3 = stile.getPropertyValue('--serie-3').trim();
    const g = svg('svg', { viewBox: '0 0 ' + W + ' ' + H, role: 'img', 'aria-label': etichettaValore + ' e ' + etichettaVersato.toLowerCase() + ' nel tempo' });
    for (let v = 0; v <= top + 1; v += passo) {
      g.append(svg('line', { class: v === 0 ? 'base' : 'asse', x1: sx, x2: W - dx, y1: y(v), y2: y(v) }));
      g.append(svg('text', { class: 'y', x: sx - 8, y: y(v) + 4, 'text-anchor': 'end' }, compatto(v)));
    }
    // Tacche sotto: anni se il periodo è lungo, altrimenti mesi.
    const inizio = new Date(t0), fineT = new Date(t1);
    const a0 = inizio.getUTCFullYear(), m0 = inizio.getUTCMonth();
    const mesiTot = (fineT.getUTCFullYear() - a0) * 12 + fineT.getUTCMonth() - m0;
    const tacche = [];
    if (mesiTot > 30) {
      const salto = Math.max(1, Math.ceil((fineT.getUTCFullYear() - a0) / 8));
      for (let a = a0 + 1; Date.UTC(a, 0, 1) <= t1; a += salto) tacche.push([Date.UTC(a, 0, 1), String(a)]);
    } else {
      const salto = Math.max(1, Math.ceil(mesiTot / 7));
      for (let i = 1; Date.UTC(a0, m0 + i, 1) <= t1; i += salto) {
        const dt = new Date(Date.UTC(a0, m0 + i, 1));
        tacche.push([dt.getTime(), F.MESI[dt.getUTCMonth()].slice(0, 3) + (dt.getUTCMonth() === 0 || !tacche.length ? ' ' + dt.getUTCFullYear() : '')]);
      }
    }
    for (const [t, testo] of tacche) {
      g.append(svg('line', { class: 'base', x1: xt(t), x2: xt(t), y1: su + alt, y2: su + alt + 4 }));
      g.append(svg('text', { x: xt(t), y: H - 8, 'text-anchor': 'middle' }, testo));
    }
    if (puntiVersato.length) {
      const d = puntiVersato.map((p, i) => (i ? 'H' + x(p.data) + 'V' : 'M' + x(p.data) + ',') + y(p.centesimi)).join('');
      g.append(svg('path', { class: 'linea', d, stroke: c3 }));
    }
    if (puntiValore.length) {
      g.append(svg('path', { class: 'linea', d: puntiValore.map((p, i) => (i ? 'L' : 'M') + x(p.data) + ',' + y(p.centesimi)).join(''), stroke: c1 }));
      if (puntiValore.length <= 24) for (const p of puntiValore) g.append(svg('circle', { class: 'punto', cx: x(p.data), cy: y(p.centesimi), r: 4, fill: c1 }));
    }
    // Nomi alla fine delle linee, distanziati se si toccano.
    const fine = [];
    if (puntiValore.length) { const p = puntiValore[puntiValore.length - 1]; fine.push({ x: x(p.data), y: y(p.centesimi), testo: etichettaValore }); }
    if (puntiVersato.length) { const p = puntiVersato[puntiVersato.length - 1]; fine.push({ x: x(p.data), y: y(p.centesimi), testo: etichettaVersato }); }
    if (fine.length === 2 && Math.abs(fine[0].y - fine[1].y) < 15) {
      const m = (fine[0].y + fine[1].y) / 2, sopra = fine[0].y <= fine[1].y ? 0 : 1;
      fine[sopra].y = m - 8; fine[1 - sopra].y = m + 8;
    }
    for (const f of fine) g.append(svg('text', { class: 'etichetta-fine', x: f.x + 9, y: f.y + 4 }, f.testo));
    // Suggerimento: la data più vicina al mouse, con valore e versato.
    const croce = svg('line', { class: 'croce', x1: 0, x2: 0, y1: su, y2: su + alt, visibility: 'hidden' });
    g.append(croce);
    const date = [...new Set(puntiValore.concat(puntiVersato).map((p) => p.data))].sort();
    const versatoAl = (d) => { let v = null; for (const p of puntiVersato) if (p.data <= d) v = p.centesimi; return v; };
    const area = svg('rect', { x: sx, y: su, width: larg + 20, height: alt, fill: 'transparent' });
    const tip = $('#suggerimento-grafico');
    area.addEventListener('mousemove', (ev) => {
      const b = g.getBoundingClientRect();
      const t = t0 + ((ev.clientX - b.left) * W / b.width - sx) / larg * (t1 - t0);
      let d = date[0];
      for (const k of date) if (Math.abs(tempo(k) - t) < Math.abs(tempo(d) - t)) d = k;
      croce.setAttribute('x1', x(d)); croce.setAttribute('x2', x(d)); croce.setAttribute('visibility', 'visible');
      const val = puntiValore.find((p) => p.data === d), vers = versatoAl(d);
      tip.replaceChildren(...[el('b', null, dataEstesa(d)),
        val ? el('div', { class: 't-riga' }, el('span', null, el('i', { style: 'background:' + c1 }), etichettaValore), el('span', null, soldi(val.centesimi))) : null,
        vers !== null ? el('div', { class: 't-riga' }, el('span', null, el('i', { style: 'background:' + c3 }), etichettaVersato), el('span', null, soldi(vers))) : null].filter(Boolean));
      tip.hidden = false;
      tip.style.left = Math.min(window.innerWidth - tip.offsetWidth - 8, ev.clientX + 14) + 'px';
      tip.style.top = (ev.clientY + 14) + 'px';
    });
    area.addEventListener('mouseleave', () => { tip.hidden = true; croce.setAttribute('visibility', 'hidden'); });
    g.append(area);
    return el('div', { class: 'grafico' },
      el('div', { class: 'legenda' },
        el('span', null, el('i', { class: 'linea-l', style: 'background:' + c1 }), etichettaValore),
        el('span', null, el('i', { class: 'linea-l', style: 'background:' + c3 }), etichettaVersato)),
      g);
  }

  // ---------- azioni: titoli, prezzi, acquisti e vendite ----------
  const SIGLA_VALIDA = /^[A-Za-z0-9.\-=^]{1,20}$/;
  /** Quantità di azioni: nascosta con l'occhio, come gli importi. */
  // Fino a 8 decimali: alcune app vendono frazioni di azioni, come 0,12345678.
  function quante(n) { return nascosti ? '••••' : F.numero(n, 8); }
  /** Dopo un titolo nuovo il programma chiede il prezzo a internet: la pagina si rinfresca da sola poco dopo. */
  function rinfrescaAzioniTra(ms) {
    setTimeout(() => { if (location.hash === '#azioni' && !document.querySelector('dialog[open]')) mostra(); }, ms);
  }

  async function vistaAzioni() {
    const r = await api('GET', '/api/azioni');
    const aggiorna = el('button', { type: 'button', class: 'secondario' }, 'Aggiorna prezzi');
    aggiorna.onclick = async () => {
      aggiorna.disabled = true;
      try {
        const esito = await api('POST', '/api/quotazioni/aggiorna');
        avviso(esito.aggiornati > 0 ? 'Prezzi aggiornati' : 'Il servizio dei prezzi non risponde: restano gli ultimi prezzi');
        mostra();
      } catch (e) { avviso(e.message); aggiorna.disabled = false; }
    };
    const testa = titolo('Azioni', el('span', { class: 'spazio' }),
      r.righe.length ? aggiorna : null,
      el('button', { type: 'button', class: 'principale', onclick: () => apriTitolo(r.righe) }, 'Aggiungi azione'));
    if (!r.righe.length) {
      return {
        testa,
        corpo: el('section', { class: 'scheda vuota-grande' },
          el('h2', null, 'Segui le tue azioni'),
          el('p', null, 'Aggiungi i titoli che hai, con quanto li hai pagati: il prezzo si aggiorna da solo da internet e vedi quanto valgono e quanto hai guadagnato. ' +
            'Su internet va solo la sigla del titolo, mai le tue quantità o i tuoi importi.'),
          el('div', { class: 'azioni' }, el('button', { type: 'button', class: 'principale', onclick: () => apriTitolo(r.righe) }, 'Aggiungi azione')))
      };
    }

    const senzaPrezzo = r.righe.filter((t) => t.quantita > 0 && t.valore === null);
    const eroe = el('section', { class: 'scheda eroe' },
      el('div', { class: 'riga-alta' }, el('span', { class: 'etichetta' }, 'Valore delle azioni')),
      el('div', { class: 'grande' }, r.valore === null ? '—' : soldi(r.valore)),
      el('div', { class: 'dettaglio' }, 'Pagato ', el('b', null, soldi(r.pagatoNetto)),
        r.guadagno === null ? null : [' · guadagno ', el('b', { class: 'cifra ' + classeGuadagno(r.guadagno) }, segnato(r.guadagno)),
          percento(r.percento) ? ' (' + percento(r.percento) + ')' : '']),
      senzaPrezzo.length ? el('p', { class: 'avviso-date' }, icona('i-attenzione'),
        'Manca il prezzo di ' + senzaPrezzo.map((t) => '«' + t.nome + '»').join(', ') + ': il totale si vede quando arriva, oppure scrivilo a mano.') : null);

    const cellaPrezzo = (t) => {
      if (t.prezzo === null) return el('td', { class: 'prezzo' }, el('span', { class: 'nota-prezzo attenzione' }, 'prezzo mancante'));
      const note = [dataBreve(t.dataPrezzo), t.prezzoManuale ? 'a mano' : null].filter(Boolean).join(' · ');
      return el('td', { class: 'prezzo' }, F.numero(t.prezzo, 4) + ' ' + (t.valuta || ''),
        el('span', { class: 'nota-prezzo' }, note),
        t.nonAggiornato ? el('span', { class: 'nota-prezzo attenzione' }, 'non aggiornato') : null);
    };
    const tabella = el('table', { class: 'tabella tabella-risparmi tabella-azioni' },
      el('thead', null, el('tr', null, ['Titolo', 'Quantità', 'Prezzo', 'Valore', 'Pagato', 'Guadagno', '%'].map((t) => el('th', { scope: 'col' }, t)))),
      el('tbody', null, r.righe.map((t) => el('tr', { 'data-sigla': t.sigla },
        el('td', null, el('b', null, t.nome), el('span', { class: 'tipo-voce' }, t.sigla),
          el('div', { class: 'azioni-riga' },
            el('button', { type: 'button', class: 'link', onclick: () => apriOperazione(t, 'acquisto') }, 'Acquisto'),
            t.quantita > 0 ? el('button', { type: 'button', class: 'link', onclick: () => apriOperazione(t, 'vendita') }, 'Vendita') : null,
            el('button', { type: 'button', class: 'link', onclick: () => apriPrezzo(t) }, 'Prezzo a mano'),
            el('button', { type: 'button', class: 'link elimina', onclick: () => eliminaTitolo(t).catch((e) => avviso(e.message)) }, 'Elimina'))),
        el('td', { class: 'quantita' }, quante(t.quantita)),
        cellaPrezzo(t),
        el('td', { class: 'valore' }, t.valore === null ? '—' : soldi(t.valore)),
        el('td', null, soldi(t.pagatoNetto)),
        el('td', { class: 'guadagno' + (t.guadagno === null ? '' : ' cifra ' + classeGuadagno(t.guadagno)) }, t.guadagno === null ? '—' : segnato(t.guadagno)),
        el('td', null, percento(t.percento))))),
      r.righe.length > 1 ? el('tfoot', null, el('tr', null,
        el('th', { scope: 'row' }, 'Totale'), el('th', null, ''), el('th', null, ''),
        el('th', null, r.valore === null ? '—' : soldi(r.valore)), el('th', null, soldi(r.pagatoNetto)),
        el('th', { class: r.guadagno === null ? null : 'cifra ' + classeGuadagno(r.guadagno) }, r.guadagno === null ? '—' : segnato(r.guadagno)),
        el('th', null, percento(r.percento)))) : null);

    const date = new Set(r.puntiValore.concat(r.puntiPagato).map((p) => p.data));
    const schedaGrafico = el('section', { class: 'scheda' },
      el('div', { class: 'testa-scheda' }, el('h2', null, 'Valore e pagato nel tempo'), el('span', { class: 'sotto' }, 'a fine mese, con il prezzo e il cambio di allora')),
      date.size > 1 ? graficoRisparmio(r.puntiValore, r.puntiPagato, 'Pagato')
        : el('p', { class: 'vuoto' }, 'Il grafico si riempie mese per mese, quando arrivano i prezzi da internet.'));

    const perId = {};
    for (const t of r.righe) perId[t.id] = t;
    const operazioni = r.operazioni.filter((o) => perId[o.titolo]);
    let tutte = false;
    const boxOperazioni = el('div', { class: 'elenco-valori elenco-operazioni' });
    const disegnaOperazioni = () => {
      const riga = (o) => {
        const t = perId[o.titolo], acquisto = o.quantita > 0;
        return el('div', { class: 'riga', 'data-sigla': t.sigla, 'data-tipo': acquisto ? 'acquisto' : 'vendita' },
          el('span', { class: 'data' }, dataBreve(o.data)),
          el('span', { class: 'desc' }, el('b', null, (acquisto ? 'Acquisto' : 'Vendita') + ' · ' + t.nome),
            el('span', { class: 'versato' }, quante(Math.abs(o.quantita)) + (Math.abs(o.quantita) === 1 ? ' azione' : ' azioni') + ' · ' +
              (acquisto ? 'pagate ' : 'incassate ') + soldi(Math.abs(o.centesimi)))),
          el('button', {
            type: 'button', class: 'link elimina', 'aria-label': 'Elimina l\'operazione del ' + dataEstesa(o.data),
            onclick: () => eliminaOperazione(o, t).catch((e) => avviso(e.message))
          }, 'Elimina'));
      };
      boxOperazioni.replaceChildren(...(tutte ? operazioni : operazioni.slice(0, 12)).map(riga));
      if (!tutte && operazioni.length > 12) {
        boxOperazioni.append(el('button', { type: 'button', class: 'link', onclick: () => { tutte = true; disegnaOperazioni(); } }, 'Mostra tutte (' + operazioni.length + ')'));
      }
    };
    disegnaOperazioni();

    return {
      testa,
      corpo: el('div', { class: 'colonna' }, eroe,
        el('section', { class: 'scheda' },
          el('div', { class: 'testa-scheda' }, el('h2', null, 'I tuoi titoli'), el('span', { class: 'sotto' }, 'valori in euro, al cambio del giorno del prezzo')),
          tabella),
        schedaGrafico,
        el('section', { class: 'scheda' },
          el('div', { class: 'testa-scheda' }, el('h2', null, 'Acquisti e vendite'), el('span', { class: 'sotto' }, 'importi in euro, con le commissioni')),
          operazioni.length ? boxOperazioni : el('p', { class: 'vuoto' }, 'Nessuna operazione.')))
    };
  }

  async function eliminaTitolo(t) {
    await api('DELETE', '/api/titoli/' + encodeURIComponent(t.id));
    avviso('«' + t.nome + '» eliminato', async () => {
      try { await api('POST', '/api/titoli/' + encodeURIComponent(t.id) + '/ripristina'); } catch (e) { avviso(e.message); }
      mostra();
    });
    mostra();
  }

  async function eliminaOperazione(o, t) {
    // Togliere un acquisto non può lasciare più vendite che azioni: lo dice subito, senza chiedere al programma.
    if (o.quantita > 0 && t.quantita - o.quantita < -1e-9) { avviso('Prima elimina le vendite'); return; }
    await api('DELETE', '/api/operazioni/' + encodeURIComponent(o.id));
    avviso('Operazione eliminata', async () => {
      try { await api('POST', '/api/operazioni/' + encodeURIComponent(o.id) + '/ripristina'); } catch (e) { avviso(e.message); }
      mostra();
    });
    mostra();
  }

  /** "Aggiungi azione": cerca il titolo su internet (o lo scrivi a mano) e il primo acquisto. */
  function apriTitolo(esistenti) {
    let scelto = null, timer = null, giroRicerca = 0;
    const cerca = el('input', { type: 'search', name: 'cerca', autofocus: true, autocomplete: 'off', placeholder: 'Nome o sigla, es. Apple o AAPL' });
    const esito = el('p', { class: 'esito-ricerca sotto', 'aria-live': 'polite' });
    const risultati = el('div', { class: 'risultati-ricerca' });
    const boxScelto = el('div', { class: 'titolo-scelto', hidden: true });
    const sigla = el('input', { type: 'text', name: 'sigla', maxlength: '20', autocomplete: 'off', placeholder: 'Es. AAPL, ENI.MI' });
    const nome = el('input', { type: 'text', name: 'nome', maxlength: '80', placeholder: 'Facoltativo' });
    const manuale = el('div', { class: 'manuale', hidden: true },
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Sigla di borsa'), sigla), el('div', null, el('label', null, 'Nome'), nome)),
      el('p', { class: 'sotto' }, 'Per la Borsa di Milano la sigla finisce con .MI (es. ENI.MI).'));
    const aMano = el('button', { type: 'button', class: 'link' }, 'Scrivi la sigla a mano');
    const mostraManuale = () => { manuale.hidden = false; aMano.hidden = true; };
    aMano.onclick = () => { mostraManuale(); sigla.focus(); };
    const data = el('input', { type: 'date', name: 'data', value: oggi() });
    const quantita = el('input', { type: 'text', name: 'quantita', inputmode: 'decimal', placeholder: 'Es. 10' });
    const importo = el('input', { type: 'text', name: 'importo', inputmode: 'decimal', placeholder: '0,00' });

    const scegli = (x) => {
      scelto = x;
      boxScelto.replaceChildren(el('span', null, el('b', null, x.nome), el('span', { class: 'sotto' }, [x.sigla, x.borsa].filter(Boolean).join(' · '))),
        el('button', { type: 'button', class: 'link', onclick: () => { scelto = null; boxScelto.hidden = true; cerca.hidden = false; cerca.focus(); } }, 'Cambia'));
      boxScelto.hidden = false; cerca.hidden = true;
      risultati.replaceChildren(); esito.textContent = '';
      quantita.focus();
    };
    const cercaOra = async () => {
      const t = cerca.value.trim();
      const mio = ++giroRicerca;
      esito.textContent = 'Cerco…';
      try {
        const l = await api('GET', '/api/titoli/cerca?q=' + encodeURIComponent(t));
        if (mio !== giroRicerca) return;
        esito.textContent = l.length ? '' : 'Nessun titolo trovato: prova con il nome della società o con la sigla.';
        risultati.replaceChildren(...l.map((x) => el('button', { type: 'button', class: 'risultato', onclick: () => scegli(x) },
          el('b', null, x.nome), el('span', null, [x.sigla, x.borsa, x.tipo === 'ETF' ? 'ETF' : 'Azione'].filter(Boolean).join(' · ')))));
      } catch (e) {
        if (mio !== giroRicerca) return;
        esito.textContent = e.message + '. Puoi scrivere la sigla a mano.';
        risultati.replaceChildren();
        mostraManuale();
      }
    };
    cerca.addEventListener('input', () => {
      clearTimeout(timer);
      giroRicerca++;
      if (cerca.value.trim().length < 2) { esito.textContent = ''; risultati.replaceChildren(); return; }
      timer = setTimeout(cercaOra, 400);
    });
    cerca.addEventListener('keydown', (ev) => {
      if (ev.key !== 'Enter') return;
      ev.preventDefault();
      clearTimeout(timer);
      if (cerca.value.trim().length >= 2) cercaOra();
    });

    const contenuto = el('div', null,
      el('label', null, 'Cerca il titolo'), cerca, boxScelto, esito, risultati, aMano, manuale,
      el('h3', null, 'Primo acquisto'),
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Data'), data), el('div', null, el('label', null, 'Quantità'), quantita)),
      el('label', null, 'Quanto hai pagato in tutto (€, con le commissioni)'), importo,
      el('p', { class: 'sotto' }, 'Gli altri acquisti e le vendite si aggiungono dalla riga del titolo.'));
    finestra('Aggiungi azione', contenuto, {
      salva: async (errore) => {
        let s = null, n = null;
        if (scelto) { s = scelto.sigla; n = scelto.nome; }
        else if (!manuale.hidden && sigla.value.trim()) { s = sigla.value.trim(); n = nome.value.trim(); }
        if (!s) { errore.textContent = 'Cerca il titolo e sceglilo dall\'elenco, oppure scrivi la sigla a mano'; return false; }
        if (!SIGLA_VALIDA.test(s)) { errore.textContent = 'Sigla non valida: solo lettere, numeri e . - = ^'; return false; }
        if (esistenti.some((t) => t.sigla === s.toUpperCase())) { errore.textContent = 'Questo titolo c\'è già'; return false; }
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const q = F.leggiNumero(quantita.value);
        if (q === null) { errore.textContent = 'Quantità non valida'; return false; }
        const i = F.leggiEuro(importo.value);
        if (i === null) { errore.textContent = 'Importo non valido'; return false; }
        await api('POST', '/api/titoli', { sigla: s, nome: n || s, primoAcquisto: { data: data.value, quantita: q, importo: i } });
        avviso('Aggiunta: il prezzo arriva tra poco da internet');
        vaiA('#azioni');
        rinfrescaAzioniTra(5000);
        return true;
      }
    });
  }

  /** Un altro acquisto o una vendita di un titolo che hai già. */
  function apriOperazione(t, tipo) {
    const acquisto = tipo === 'acquisto';
    const data = el('input', { type: 'date', name: 'data', value: oggi() });
    const quantita = el('input', { type: 'text', name: 'quantita', inputmode: 'decimal', autofocus: true, placeholder: 'Es. 10' });
    const importo = el('input', { type: 'text', name: 'importo', inputmode: 'decimal', placeholder: '0,00' });
    const contenuto = el('div', null,
      el('div', { class: 'due' }, el('div', null, el('label', null, 'Data'), data), el('div', null, el('label', null, 'Quantità'), quantita)),
      el('label', null, acquisto ? 'Quanto hai pagato in tutto (€, con le commissioni)' : 'Quanto hai incassato (€, tolte le commissioni)'), importo,
      acquisto ? null : el('p', { class: 'sotto' }, 'Ne hai ' + quante(t.quantita) + '.'));
    finestra((acquisto ? 'Acquisto di «' : 'Vendita di «') + t.nome + '»', contenuto, {
      salva: async (errore) => {
        if (!data.value) { errore.textContent = 'Scegli la data'; return false; }
        const q = F.leggiNumero(quantita.value);
        if (q === null) { errore.textContent = 'Quantità non valida'; return false; }
        if (!acquisto && q > t.quantita + 1e-9) { errore.textContent = 'Non ne hai così tante'; return false; }
        const i = F.leggiEuro(importo.value);
        if (i === null) { errore.textContent = 'Importo non valido'; return false; }
        await api('POST', '/api/operazioni', { titolo: t.id, tipo, data: data.value, quantita: q, importo: i });
        avviso(acquisto ? 'Acquisto aggiunto' : 'Vendita aggiunta');
        mostra();
        return true;
      }
    });
  }

  /** Prezzo scritto a mano, nella valuta del titolo: serve quando da internet non arriva. */
  function apriPrezzo(t) {
    const valuta = t.valuta || 'EUR';
    const prezzo = el('input', { type: 'text', name: 'prezzo', inputmode: 'decimal', autofocus: true, placeholder: 'Es. 123,45' });
    const contenuto = el('div', null,
      el('label', null, 'Prezzo di un\'azione (' + valuta + ')'), prezzo,
      el('p', { class: 'sotto' }, 'Vale da oggi. Quando il prezzo arriva di nuovo da internet, prende il posto di questo.'));
    finestra('Prezzo a mano di «' + t.nome + '»', contenuto, {
      salva: async (errore) => {
        const p = F.leggiNumero(prezzo.value);
        if (p === null) { errore.textContent = 'Prezzo non valido'; return false; }
        await api('POST', '/api/titoli/' + encodeURIComponent(t.id) + '/prezzo', { prezzo: p });
        avviso('Prezzo salvato');
        mostra();
        return true;
      }
    });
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
      el('p', { class: 'info' }, 'La copia è cifrata: si apre solo con il codice o con il codice di riserva.'),
      el('p', { class: 'info' }, stato.ultimoBackup ? 'Ultima copia: ' + stato.ultimoBackup : 'Nessuna copia ancora fatta.'),
      el('div', { class: 'azioni' }, el('button', { type: 'button', class: 'secondario', onclick: ripristinaCopia }, 'Ripristina una copia')));
    const sezCodice = el('section', { class: 'scheda' },
      el('p', { class: 'info' }, 'Il codice apre Quanto Resta e serve di nuovo prima di cambiare saldi, risparmi, spese fisse e impostazioni, o di eliminare qualcosa. La finestra si blocca da sola dopo 5 minuti che non la usi e quando blocchi Windows.'),
      el('div', { class: 'azioni' },
        el('button', { type: 'button', class: 'secondario', onclick: cambiaCodice }, 'Cambia il codice'),
        el('button', { type: 'button', class: 'secondario', onclick: nuovaRiserva }, 'Nuovo codice di riserva')));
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
        c.sistema ? el('span', { class: 'spunta-fissa' }) : el('label', { class: 'spunta-fissa', title: 'Le spese di questa categoria contano tra le spese fisse' },
          el('input', { type: 'checkbox', checked: !!c.fissa, onchange: async (ev) => {
            erroreCat.textContent = '';
            try {
              await api('POST', '/api/categorie', Object.assign({}, c, { fissa: ev.target.checked }));
              c.fissa = ev.target.checked; // la riga resta a schermo: "Rinomina" deve mandare la spunta nuova
              avviso(ev.target.checked ? c.nome + ': spesa fissa' : c.nome + ': spesa di tutti i giorni');
              await caricaCategorie();
            } catch (e) { ev.target.checked = !ev.target.checked; erroreCat.textContent = e.message; }
          } }), 'fissa'),
        el('button', { type: 'button', class: 'link', onclick: async () => { erroreCat.textContent = ''; try { await api('POST', '/api/categorie', Object.assign({}, c, { nome: nome.value })); avviso('Categoria rinominata'); await caricaCategorie(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Rinomina'),
        c.sistema ? null : el('button', { type: 'button', class: 'link', onclick: async () => { erroreCat.textContent = ''; try { await api('DELETE', '/api/categorie/' + encodeURIComponent(c.id)); avviso('Categoria eliminata'); await caricaCategorie(); mostra(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Elimina'));
    });
    const sezCat = el('section', { class: 'scheda elenco-imp' },
      el('p', { class: 'sotto' }, 'Spunta "fissa" per le spese che tornano uguali ogni mese, come bollette e abbonamenti: nella Home le vedi separate da quelle di tutti i giorni. Le spese legate a un pagamento fisso contano sempre tra le fisse.'),
      righeCat,
      el('div', { class: 'azioni' }, nuovaCat, el('button', { type: 'button', class: 'secondario', onclick: async () => { erroreCat.textContent = ''; try { await api('POST', '/api/categorie', { nome: nuovaCat.value }); avviso('Categoria aggiunta'); await caricaCategorie(); mostra(); } catch (e) { erroreCat.textContent = e.message; } } }, 'Aggiungi')),
      erroreCat);

    // regole
    const erroreReg = el('div', { class: 'campo-errore' });
    const sezReg = el('section', { class: 'scheda elenco-imp' },
      regole.length ? regole.map((g) => el('div', { class: 'riga' },
        el('span', { class: 'nome' }, g.testo),
        el('select', { 'aria-label': 'Categoria per ' + g.testo, onchange: async (ev) => { erroreReg.textContent = ''; try { await api('POST', '/api/regole', Object.assign({}, g, { categoria: ev.target.value })); avviso('Regola aggiornata'); } catch (e) { erroreReg.textContent = e.message; } } },
          categorieScelte().map((c) => el('option', { value: c.id, selected: c.id === g.categoria }, c.nome))),
        el('button', { type: 'button', class: 'link', onclick: async () => { await api('DELETE', '/api/regole/' + encodeURIComponent(g.id)); avviso('Regola eliminata'); mostra(); } }, 'Elimina'))) : el('p', { class: 'vuoto' }, 'Nessuna regola.'),
      erroreReg);

    const sezIphone = await sezioneIphone();
    const programma = el('section', { class: 'scheda' }, el('p', { class: 'info' }, 'Versione del ' + (stato.versione || '—')), el('p', { class: 'info' }, 'Dati: ', stato.fileDati || '—'));
    const conTitolo = (testo, sezione, ...sopra) => { sezione.prepend(el('h2', null, testo), ...sopra); return sezione; };
    return {
      testa: titolo('Impostazioni'),
      corpo: el('div', { class: 'griglia-imp' },
        el('div', { class: 'colonna' },
          conTitolo('Quanto mettere da parte ogni mese', quota),
          conTitolo('Categorie', sezCat)),
        el('div', { class: 'colonna' },
          conTitolo('iPhone', sezIphone),
          conTitolo('Codice di sblocco', sezCodice),
          conTitolo('Copia di sicurezza', copia),
          conTitolo('Buste paga', buste),
          conTitolo('Regole delle categorie', sezReg, el('p', { class: 'sotto' }, 'Quando la descrizione di un movimento contiene il testo, la categoria viene messa da sola.')),
          conTitolo('Programma', programma)))
    };
  }

  // ---------- Impostazioni → iPhone: collegamento con l'app per iPhone ----------
  /** Millisecondi → "oggi alle 21:04", "ieri alle 9:30", "il 3 gennaio alle 18:12". */
  function quandoContatto(ms) {
    const d = new Date(ms), adesso = new Date();
    const ora = d.getHours() + ':' + String(d.getMinutes()).padStart(2, '0');
    const stessoGiorno = (a, b) => a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
    const ieri = new Date(adesso.getFullYear(), adesso.getMonth(), adesso.getDate() - 1);
    if (stessoGiorno(d, adesso)) return 'oggi alle ' + ora;
    if (stessoGiorno(d, ieri)) return 'ieri alle ' + ora;
    const iso = d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
    return 'il ' + F.giorno(iso).replace(/^\S+ /, '') + ' alle ' + ora;
  }

  async function sezioneIphone() {
    // Il titolo lo aggiunge vistaImpostazioni: qui si ridisegna solo il contenuto sotto.
    const sez = el('section', { class: 'scheda scheda-iphone', id: 'iphone' });
    const contenuto = el('div', { class: 'contenuto-iphone' });
    sez.append(contenuto);
    const errore = el('div', { class: 'campo-errore' });
    const disegna = (stato, qr) => {
      contenuto.replaceChildren();
      if (qr) {
        const q = qrcode(0, 'M');
        q.addData(qr);
        q.make();
        const riquadro = el('div', { class: 'qr', 'data-qr': qr, role: 'img', 'aria-label': 'Codice QR per collegare l\'iPhone' });
        riquadro.innerHTML = q.createSvgTag({ cellSize: 4, margin: 16, scalable: true });
        contenuto.append(
          el('div', { class: 'qr-e-passi' }, riquadro,
            el('ol', { class: 'passi' },
              el('li', null, 'Apri Quanto Resta sull\'iPhone'),
              el('li', null, 'Tocca «Collega il PC»'),
              el('li', null, 'Inquadra il codice'))),
          el('p', { class: 'info' }, 'Il codice contiene la chiave del collegamento: non mostrarlo ad altri. Vale finché non ne crei uno nuovo o scolleghi.'));
      } else if (stato.collegato) {
        contenuto.append(el('p', null, 'iPhone collegato.'));
      } else {
        contenuto.append(el('p', null, 'Nessun iPhone collegato.'),
          el('p', { class: 'info' }, 'Con l\'app Quanto Resta sull\'iPhone le spese segnate fuori casa e quelle degli SMS delle carte arrivano qui appena sei sul Wi-Fi di casa, cifrate. Nessun server in mezzo.'));
      }
      if (stato.collegato) {
        contenuto.append(el('p', { class: 'info ultimo-contatto' }, stato.ultimoContatto
          ? 'Ultimo collegamento: ' + quandoContatto(stato.ultimoContatto)
          : 'L\'iPhone non si è ancora collegato.'));
      }
      contenuto.append(el('div', { class: 'azioni' },
        el('button', { type: 'button', class: stato.collegato ? 'secondario' : 'principale', onclick: collega },
          stato.collegato ? 'Mostra un codice nuovo' : 'Collega iPhone'),
        stato.collegato ? el('button', { type: 'button', class: 'secondario', onclick: scollega }, 'Scollega') : null),
        errore);
    };
    const collega = async () => {
      errore.textContent = '';
      try {
        const r = await api('POST', '/api/iphone/collega');
        disegna({ collegato: true, ultimoContatto: null }, r.qr);
      } catch (e) { errore.textContent = e.message; }
    };
    const scollega = async () => {
      errore.textContent = '';
      try {
        await api('POST', '/api/iphone/scollega');
        avviso('iPhone scollegato');
        disegna(await api('GET', '/api/iphone'), null);
      } catch (e) { errore.textContent = e.message; }
    };
    disegna(await api('GET', '/api/iphone'), null);
    return sez;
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
    $('#nuova-spesa').addEventListener('click', () => apriSpesa().catch((e) => avviso(e.message)));
    // Ricerca in tutti i mesi: i risultati compaiono nella vista Spese.
    let attesa = null;
    $('#cerca').addEventListener('input', () => {
      clearTimeout(attesa);
      attesa = setTimeout(() => {
        cercato = $('#cerca').value.trim();
        if (cercato && location.hash !== '#movimenti') location.hash = '#movimenti';
        else mostra();
      }, 350);
    });
    window.addEventListener('hashchange', () => { if (sbloccato) mostra(); });
    $('#blocca').addEventListener('click', async () => {
      try { await api('POST', '/api/codice/blocca'); } catch (e) { /* si blocca comunque */ }
      blocca();
    });
    for (const ev of ['pointerdown', 'pointermove', 'keydown', 'wheel']) document.addEventListener(ev, segnaAttivita, { passive: true });
    document.addEventListener('visibilitychange', () => { if (!document.hidden) controllaBlocco(); });
    setInterval(controllaBlocco, 10000);
    let stato = null;
    try { stato = await api('GET', '/api/codice'); } catch (e) { /* programma chiuso: la barra d'errore */ }
    if (stato && stato.sbloccato) await entra();
    else schermata(stato && !stato.impostato ? 'scegli' : 'sblocca');
  }
  /** Quello che una volta faceva l'avvio: ora parte la prima volta che si entra con il codice. */
  async function partenza() {
    try { await caricaCategorie(); } catch (e) { /* riprova la barra d'errore */ }
    aggiornaMenuRisparmi();
    await mostra();
    controllaVersione();
    setInterval(controllaVersione, 60000);
  }
  avvia();
})();
