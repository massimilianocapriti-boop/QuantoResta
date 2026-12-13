# Interesse annuo dei conti deposito e libretti — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** un conto deposito o libretto con l'interesse annuo ha il saldo che cresce da solo ogni giorno.

**Architecture:** `Risparmio.tasso` (percentuale lorda); `Risparmi.Calcola` stima il saldo di oggi
dall'ultimo saldo copiato, dai movimenti successivi e dagli interessi netti giornalieri; la finestra
mostra la casella nel modulo, la stima e il riquadro "Interesse annuo".

**Tech Stack:** C# 5 (.NET Framework 4, csc), pagina HTML/JS dentro l'EXE, prove con `esegui-prova.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-12-interesse-conto-design.md`

## Global Constraints
- Testi in italiano semplice. Casella: "Interesse annuo lordo, % (facoltativo)". Riquadro: "Interesse annuo".
- Tasse sugli interessi: 26% (fattore netto 0,74). Anno di 365 giorni. Arrotondamento al centesimo solo alla fine.
- Tasso ammesso da 0 a 20 con al massimo 3 decimali; 0 o vuoto = nessuna crescita; solo per `tipo = conto`.
- Nessun dato vero nel repository; prove della finestra solo con `esegui-prova.ps1`.
- C# 5: niente `$""`, `?.`, `nameof`, membri `=>`.

## Review Focus
1. Un movimento datato dopo oggi non entra nella stima. → Task 1 `TestContoCresceConIMovimenti`.
2. Un saldo che scende sotto zero non dà interessi negativi. → Task 1 `TestContoSottoZeroNonFrutta`.
3. Tasso vuoto, o saldo copiato oggi: niente stima, il saldo resta quello copiato. → Task 1 `TestContoSenzaTassoNonCresce`.
4. Un tasso mandato per un fondo o una polizza viene tolto. → Task 1 `TestTassoDelConto`.
5. Tasso 25, −1 o con 4 decimali rifiutato (400); 0 salvato come vuoto; il totale del riepilogo usa la stima. → Task 1 `TestTassoDelConto`.

---

### Task 1: Il programma stima il saldo

**Files:**
- Modify: `pc/logica/Modello.cs` (`Risparmio.tasso`), `pc/logica/Risparmi.cs` (`RisultatoRisparmio`, `Calcola`), `pc/logica/ApiRisparmi.cs` (`SalvaRisparmio`)
- Test: `pc/test/TestRisparmi.cs`, `pc/test/TestApiRisparmi.cs`

**Interfaces:**
- Produces:
  - `Risparmio.tasso`: `decimal?`.
  - `RisultatoRisparmio`: `decimal? tasso`, `bool stimato`, `long? saldoBanca`, `string dataSaldoBanca`, `long? interesseAnno`.
  - POST `/api/risparmi` con tasso fuori misura → 400 "L'interesse annuo deve essere tra 0 e 20%".

- [ ] **Step 1: test che falliscono** (helper in `TestRisparmi`: `Conto(d, tasso)` = risparmio `ris-1`, `tipo = conto`, `modo = valore`)
  - `TestContoCresceOgniGiorno`: tasso 3, `Valore("2026-01-01", 1000000, 1000000)`, oggi `2027-01-01` →
    `valore == 1022200`, `dataValore == "2027-01-01"`, `stimato`, `saldoBanca == 1000000`, `dataSaldoBanca == "2026-01-01"`,
    `versatoAllaData == 1000000`, `guadagno == 22200`, `interesseAnno == 22693`, ultimo punto del grafico `{2027-01-01, 1022200}`.
  - `TestContoCresceConIMovimenti`: tasso 2, `Valore("2026-01-01", 1000000, 1000000)`, spostamento `2026-07-02` di −500000
    e uno `2027-02-01` di −100000, oggi `2027-01-01` → `valore == 1518510`, `versatoAllaData == 1500000`, `guadagno == 18510`.
  - `TestContoSottoZeroNonFrutta`: tasso 3, `Valore("2026-01-01", 100000, 100000)`, spostamento `2026-07-02` di +150000
    (tolto dal conto), oggi `2027-01-01` → `valore == -48893`.
  - `TestContoSenzaTassoNonCresce`: tasso null, saldo `2026-01-01` → `valore == 1000000`, `dataValore == "2026-01-01"`,
    `!stimato`, `interesseAnno == null`; con tasso 3 e un saldo 1010000 del giorno di oggi → `valore == 1010000`, `!stimato`.
  - `TestTassoDelConto` (API, oggi 2026-12-12): conto con `"tasso":3` e partenza `2026-01-31` 1000000 → salvato `3`;
    riepilogo `totale == 1019159`; dettaglio `risultato.stimato == true`, `risultato.tasso == 3`. Fondo con `"tasso":3` → salvato null.
    Conto con tasso 25, −1, 1.2345 → 400 con il messaggio; conto con tasso 0 → salvato null.
- [ ] **Step 2:** `cmd //c "pc\\test\\compila-test.cmd"` → non compila o FALLITI i test nuovi.
- [ ] **Step 3:** `Risparmio.tasso`; in `SalvaRisparmio` controllo e pulizia del tasso; in `Calcola` la stima (per ogni tratto
  tra l'ultimo saldo, i movimenti fino a oggi e oggi: saldo del tratto, se positivo, × tasso/100 × 0,74 × giorni/365)
  e `interesseAnno`; il punto di oggi aggiunto a `puntiValore`.
- [ ] **Step 4:** stessi test → `OK: N test`.
- [ ] **Step 5:** commit `Risparmi: il saldo dei conti cresce con l'interesse annuo`.

### Task 2: La finestra mostra l'interesse e la stima

**Files:**
- Modify: `pc/web/app.js` (`apriRisparmio`, `vistaRisparmio`, `vistaRisparmi`), `pc/LEGGIMI.md`
- Test: `%USERPROFILE%\.claude\skills\quanto-resta\scripts\prova-finestra.mjs` (fuori dal repo), `crea-dati-finti.py` (il libretto inventato con tasso 2,5)

**Interfaces:**
- Consumes: Task 1 (`tasso`, `stimato`, `saldoBanca`, `dataSaldoBanca`, `interesseAnno`).

- [ ] **Step 1: controlli nuovi** nel blocco Risparmi di `prova-finestra.mjs`:
  - nel modulo la casella `tasso` si vede con "Conto deposito o libretto" e non con "Fondo pensione";
  - tasso "25" e Salva → errore "L'interesse annuo deve essere tra 0 e 20%", il modulo resta aperto;
  - un conto "Libretto vecchio" con data di 365 giorni fa, versato e saldo 10.000, tasso "3" → riquadro "Saldo" `10.222,00 €`
    con la nota che contiene "stimato"; riquadro "Interesse annuo" `3%` con la nota che contiene "circa 226,93 €";
    nel riepilogo il tipo è "Conto deposito o libretto · 3% l'anno".
- [ ] **Step 2:** compila, `esegui-prova.ps1` → i controlli nuovi falliscono, gli altri passano.
- [ ] **Step 3:** casella, controllo e invio del tasso nel modulo; nella pagina la nota del saldo stimato, il riquadro
  "Interesse annuo" e la nota sulla crescita; nel riepilogo il tipo con la percentuale e "stima" accanto alla data.
  `LEGGIMI.md`: una riga sull'interesse annuo nel punto dei conti deposito.
- [ ] **Step 4:** compila, test C# e JS, `esegui-prova.ps1` → tutti i controlli passano, dati veri rimessi identici.
- [ ] **Step 5:** fotografie con i dati inventati (pagina del libretto e riepilogo, chiaro e scuro) e commit
  `Risparmi: interesse annuo e saldo stimato nella finestra`.
