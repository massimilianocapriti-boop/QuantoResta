# Conti deposito e libretti — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** un terzo tipo di risparmio, "Conto deposito o libretto", con le scritte del saldo.

**Architecture:** stesso calcolo e stesse API dei risparmi; il programma ammette `tipo = conto` (sempre `modo = valore`), la finestra cambia segmenti e scritte in base al tipo.

**Tech Stack:** C# 5 (.NET Framework 4, csc), pagina HTML/JS dentro l'EXE, prove con `esegui-prova.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-12-conto-deposito-design.md`

## Global Constraints
- Testi in italiano semplice, rivolti all'utente. Tipo mostrato: "Conto deposito o libretto".
- Un conto ha sempre `modo = valore` e mai il testo in busta.
- Nessun dato vero nel repository; le prove della finestra solo con `esegui-prova.ps1`.
- C# 5: niente `$""`, `?.`, `nameof`, membri `=>`.

## Review Focus
1. Conto mandato con `modo = quote` (finestra vecchia o chiamata a mano): rifiutato con 400, niente salvato. → Task 1 `TestContoSenzaQuote`.
2. Conto mandato con un testo in busta: salvato senza testo, nessun contributo letto. → Task 1 `TestContoDeposito`.
3. Modifica di un conto esistente: resta conto e il modo resta valore. → Task 1 `TestContoDeposito` (lo rimanda con il suo `id`).
4. Il riepilogo e il totale contano il conto come gli altri. → Task 1 `TestContoDeposito` (totale).
5. Un tipo sconosciuto resta rifiutato. → Task 1, `TestRisparmioSenzaPartenza` usa ora `"azione"` come tipo sbagliato.

---

### Task 1: Il programma ammette i conti

**Files:**
- Modify: `pc/logica/Modello.cs` (`Elenchi.TipiRisparmio`, commento di `Risparmio.tipo`), `pc/logica/ApiRisparmi.cs` (`SalvaRisparmio`)
- Test: `pc/test/TestApiRisparmi.cs`

**Interfaces:**
- Produces: `Risparmio.tipo` ∈ { `fondo`, `polizza`, `conto` }; POST `/api/risparmi` con `tipo: "conto"` e `modo: "quote"` → 400 "Un conto deposito o un libretto non ha quote".

- [ ] **Step 1: test che falliscono**
  - In `TestRisparmioSenzaPartenza` il tipo sbagliato diventa `"azione"` (oggi usa `"conto"`).
  - `TestContoDeposito`: POST `Fondo` con `"tipo":"conto"` e `"testoBusta":"FONDO PROVA"` → 200; il risparmio salvato ha `tipo == "conto"`, `modo == "valore"`, `testoBusta == null`; il riepilogo ha `totale == 1000000`. Rimandato con il suo `id` e il nome cambiato → 200 e resta `conto`.
  - `TestContoSenzaQuote`: POST con `"tipo":"conto","modo":"quote","paginaQuota":"https://esempio.invalid/q/"` e partenza con `quote` → 400, nessun risparmio salvato.
- [ ] **Step 2:** `cmd //c "pc\\test\\compila-test.cmd"` → FALLITI i due test nuovi.
- [ ] **Step 3:** `TipiRisparmio = { "fondo", "polizza", "conto" }`; in `SalvaRisparmio`, dopo il controllo del modo: `conto` con `quote` → `ErroreApi(400, "Un conto deposito o un libretto non ha quote")`.
- [ ] **Step 4:** stessi test → `OK: N test`.
- [ ] **Step 5:** commit `Risparmi: il tipo conto deposito o libretto`.

### Task 2: La finestra parla di saldo

**Files:**
- Modify: `pc/web/app.js` (`apriRisparmio`, `apriValore`, `vistaRisparmio`, `vistaRisparmi`, `graficoRisparmio`, `apriMovimento`)
- Test: `%USERPROFILE%\.claude\skills\quanto-resta\scripts\prova-finestra.mjs` (fuori dal repo), `crea-dati-finti.py` (un libretto inventato)

**Interfaces:**
- Consumes: Task 1.
- Produces: `graficoRisparmio(puntiValore, puntiVersato, etichettaVersato, etichettaValore = 'Valore')`.

- [ ] **Step 1: controlli nuovi** nel blocco Risparmi di `prova-finestra.mjs`:
  - "+ Aggiungi" → segmento "Conto deposito o libretto": il segmento "Lo scrivo io" e la casella della busta non si vedono, l'etichetta del valore è "Saldo";
  - nome "Libretto di prova", versato 5.000, saldo 5.050 → nella pagina riquadro "Saldo" `5.050,00 €`, riquadro "Interessi" `+50,00 €`, pulsante "Aggiorna il saldo";
  - nel riepilogo la riga "Libretto di prova" ha il tipo "Conto deposito o libretto".
- [ ] **Step 2:** compila, `esegui-prova.ps1` → i controlli nuovi falliscono, gli altri passano.
- [ ] **Step 3:** scritte per `tipo === 'conto'`:
  - modulo: segmenti `[['fondo','Fondo pensione'],['polizza','Polizza o investimento'],['conto','Conto deposito o libretto']]`; con conto: nascosti busta, "Come conosco il valore" e pagina della quota, `modo = 'valore'`; "Quanto vale" → "Saldo"; spiegazione della partenza "Dall'app della banca: la data, quanto ci hai messo in tutto e il saldo.";
  - pagina: riquadri "Saldo" e "Interessi", titolo "Saldo e versato nel tempo", pulsante e finestra "Aggiorna il saldo", aggiornamenti "saldi copiati dalla banca", legenda e nome di fine linea "Saldo";
  - riepilogo: tipo "Conto deposito o libretto"; testo della pagina vuota con i conti deposito;
  - scheda del movimento: "Il fondo, la polizza o il conto a cui va (o da cui torna): conta nel versato.".
- [ ] **Step 4:** compila, test C# e JS, `esegui-prova.ps1` → tutto superato, dati veri rimessi; fotografie (dati finti con un libretto) in chiaro e scuro del modulo e della pagina del conto.
- [ ] **Step 5:** commit `Risparmi: conti deposito e libretti nella finestra`; LEGGIMI (riga sui conti deposito nella sezione Risparmi) nello stesso commit.
