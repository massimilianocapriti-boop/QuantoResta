# I risparmi nella Home — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** un riquadro "I tuoi risparmi" nella Home, sotto "Nei tuoi conti", con una riga per tipo e il totale dei risparmi.

**Architecture:** solo finestra (JS). Una funzione pura `riassuntoRisparmi` in `pc/web/formato.js` raggruppa la risposta di `/api/risparmi`; `vistaMese` in `pc/web/app.js` la chiede insieme agli altri dati e disegna il riquadro. Nessuna modifica al C#.

**Tech Stack:** JavaScript nel browser (Edge), test con `node --test`; prova della finestra con lo script `esegui-prova.ps1` della skill quanto-resta.

**Spec:** `docs/superpowers/specs/2026-12-16-risparmi-in-home-design.md`

## Global Constraints

- Nomi dei gruppi, in quest'ordine: `Fondi pensione` (fondo), `Conti deposito e libretti` (conto), `Polizze e investimenti` (polizza), `Azioni` (azioni).
- Titolo `I tuoi risparmi`, link `Vedi tutti` → `#risparmi`, riga finale `Totale dei risparmi` = `totale` di `/api/risparmi`.
- Solo nel mese in corso (`stato === 'corrente'`).
- Tutte le cifre passano da `cifra()`/`soldi()`, così l'occhio le nasconde.
- Mai dati veri nel repository: nei test solo nomi e cifre inventati.

## Review Focus

- `/api/risparmi` dà errore → la Home si apre lo stesso, senza riquadro (`.catch(() => null)`).
- Mese passato o futuro → niente riquadro.
- Occhio attivo → nessuna cifra visibile nel riquadro.
- Voce senza valore → fuori dalla somma del suo gruppo, nominata sotto; gruppo con sole voci senza valore → cifra "—".
- Azioni tutte vendute (quantità 0) → nessuna riga Azioni, coerente con il totale del C#.

---

### Task 1: `riassuntoRisparmi` (funzione pura)

**Files:**
- Modify: `pc/web/formato.js` (aggiungere la funzione ed esportarla in `Formato`)
- Test: `pc/test/js/formato.test.js`

**Interfaces:**
- Produces: `F.riassuntoRisparmi(r)` dove `r` è la risposta di `/api/risparmi` (`{ voci: [{nome, tipo, valore}], azioni: { righe: [{quantita}], valore }, totale }`). Restituisce `null` se non ci sono voci né azioni possedute (quantità ≠ 0); altrimenti `{ gruppi: [{ tipo, nome, quante, valore }], totale, senzaValore: [nome] }`. `valore` di un gruppo = somma delle voci con valore, `null` se nessuna ne ha; `quante` conta tutte le voci del tipo (per le azioni: i titoli posseduti). `totale` è copiato da `r.totale`.

- [ ] **Step 1: test che fallisce** — `test('riassuntoRisparmi raggruppa per tipo nell\'ordine fisso', …)`: voci `Fondo A` fondo 100000, `Polizza B` polizza 30000, `Fondo C` fondo 50000, `Libretto D` conto 20000; azioni `{ righe: [{quantita: 3}, {quantita: 0}], valore: 9000 }`; totale 209000 → `gruppi` deepStrictEqual `[{tipo:'fondo',nome:'Fondi pensione',quante:2,valore:150000},{tipo:'conto',nome:'Conti deposito e libretti',quante:1,valore:20000},{tipo:'polizza',nome:'Polizze e investimenti',quante:1,valore:30000},{tipo:'azioni',nome:'Azioni',quante:1,valore:9000}]`, `totale` 209000, `senzaValore` `[]`.
  `test('riassuntoRisparmi: voci senza valore e niente risparmi', …)`: voci `Fondo A` fondo 1000, `Fondo nuovo` fondo null, `Conto nuovo` conto null; azioni `{ righe: [], valore: null }`; totale 1000 → fondo `{quante:2, valore:1000}`, conto `{quante:1, valore:null}`, nessun gruppo azioni, `senzaValore` `['Fondo nuovo','Conto nuovo']`. Poi `riassuntoRisparmi({ voci: [], azioni: { righe: [{quantita: 0}], valore: null }, totale: null })` → `null`.
- [ ] **Step 2:** `node --test pc/test/js/` → FAIL con "F.riassuntoRisparmi is not a function".
- [ ] **Step 3:** scrivere `riassuntoRisparmi(r)` in `pc/web/formato.js` e aggiungerla a `const Formato = { … }`.
- [ ] **Step 4:** `node --test pc/test/js/` → `pass 13`, `fail 0`.
- [ ] **Step 5:** commit `pc/web/formato.js pc/test/js/formato.test.js` — "Home: riassunto dei risparmi per tipo".

### Task 2: il riquadro nella Home

**Files:**
- Modify: `pc/web/app.js` (`vistaMese`, nuova `riquadroRisparmi(rs)` vicino a `riquadroConti`)
- Modify: `pc/web/stile.css` (solo se serve, riusando `.scheda`, `.elenco`, `.mov`, `.totale`)
- Test (fuori dal repo): `~/.claude/skills/quanto-resta/scripts/prova-finestra.mjs`

**Interfaces:**
- Consumes: `F.riassuntoRisparmi(r)` dal Task 1.
- Produces: `section.scheda.scheda-risparmi` con `h2` "I tuoi risparmi", `a.link[href="#risparmi"]` "Vedi tutti", una `.mov` per gruppo (`b` = `nome (quante)`, cifra con `cifra(valore)` o "—"), `.totale` "Totale dei risparmi", `p.sotto` per le voci senza valore.

- [ ] **Step 1: controllo della finestra che fallisce** — in `prova-finestra.mjs`, alla fine del blocco 6 (Risparmi), prima del `catch`: leggere il testo di `.eroe .grande` in `#risparmi`, poi `vai('#mese')` e controllare: `.scheda-risparmi h2` = "I tuoi risparmi"; i nomi delle righe contengono "Conti deposito e libretti"; il testo della cifra in `.scheda-risparmi .totale` è uguale a quello di `.eroe .grande`; `a[href="#risparmi"]` dentro il riquadro dice "Vedi tutti"; con l'occhio nessuna `.scheda-risparmi .cifra` contiene cifre. Foto `12b-risparmi-home`.
- [ ] **Step 2:** `vistaMese`: aggiungere `api('GET', '/api/risparmi').catch(() => null)` al `Promise.all`; inserire `stato === 'corrente' && rs ? riquadroRisparmi(F.riassuntoRisparmi(rs)) : null` subito dopo `riquadroConti`; `riquadroRisparmi(null)` restituisce `null`.
- [ ] **Step 3:** compilare (programma chiuso, con il permesso dell'utente): `cmd //c "pc\\compila.cmd"` → nessun errore. Test: `node --test pc/test/js/` → `fail 0`; `cmd //c "pc\\test\\compila-test.cmd"` → `OK: 234 test`.
- [ ] **Step 4:** avvisare l'utente, poi `& "$env:USERPROFILE\.claude\skills\quanto-resta\scripts\esegui-prova.ps1"` → tutti `OK`, impronta dei dati `True`. Guardare le foto `12b-risparmi-home` e `10-mese-scuro`.
- [ ] **Step 5:** controllo dei dati veri sul diff (anche le cifre viste in chat), commit `pc/web/app.js` (e `stile.css` se cambiato) — "Home: riquadro I tuoi risparmi", push su `app-iphone`.
