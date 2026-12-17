# Revolut come conto e "Sposta soldi" verso e dai risparmi — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Revolut come conto per le spese (PC e iPhone) e "Sposta soldi" che va verso un risparmio e torna da un risparmio.

**Architecture:** C#: un conto in più in `Elenchi.Conti` e nel nome dei saldi. Finestra: una funzione pura `F.movimentoSposta` in `pc/web/formato.js` costruisce il movimento (giroconto, carico o spostamento); `apriSposta` in `pc/web/app.js` elenca conti e risparmi. iPhone: Revolut nella scelta della carta.

**Tech Stack:** C# 5 (.NET 4, `pc/test/compila-test.cmd`), JavaScript (`node --test pc/test/js/`), Swift (GitHub Actions "Compila iPhone"), prova della finestra con `esegui-prova.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-18-revolut-e-sposta-risparmi-design.md`

## Global Constraints

- Id del conto `revolut`, nome `Revolut`, tipo `conto`, nell'elenco subito dopo `bper`.
- Nella spesa con la carta l'etichetta è `Revolut`, dopo `Nexi`.
- Movimento verso un risparmio: `{ tipo: 'spostamento', conto: <da>, risparmio: <id>, centesimi: -c, descrizione: 'Messo da parte · <nome risparmio>' }`.
- Movimento da un risparmio: `{ tipo: 'spostamento', conto: <a>, risparmio: <id>, centesimi: +c, descrizione: 'Ripreso da <nome risparmio>' }`.
- Errori: stessi conti → `Scegli due conti diversi`; due risparmi → `Scegli almeno un conto`.
- Mai dati veri nel repository: nei test solo nomi e cifre inventati.

## Review Focus

- Un saldo di partenza già impostato senza Revolut: Revolut compare come "non ancora impostato" e "Soldi tuoi oggi" non cambia.
- Sposta da un risparmio verso contanti o Satispay: è uno spostamento, non una ricarica ("carico").
- Sposta verso un risparmio da Satispay o contanti: il portafoglio scende, nessuna spesa "da dividere".
- Un risparmio eliminato dopo aver aperto la finestra: il programma risponde "Risparmio sconosciuto" e la finestra lo mostra.
- L'iPhone con una spesa Revolut arrivata a un PC vecchio: il PC risponde "Conto non valido" (si aggiorna prima il PC).

---

### Task 1: Revolut tra i conti (PC)

**Files:** Modify `pc/logica/Modello.cs`, `pc/logica/Saldi.cs`, `pc/web/app.js` (CONTI, `suggerimentoSaldo`, carte di `apriSpesa`); Test `pc/test/TestSaldi.cs`.

- [ ] **Step 1:** in `TestSaldi.TestContoSenzaPartenzaNonESeguito` aspettarsi `7` conti ("sette conti") e una riga `revolut` con nome `Revolut`, tipo `conto`, non seguita, in posizione 1 (dopo `bper`).
- [ ] **Step 2:** `cmd //c "pc\\test\\compila-test.cmd"` → FAIL su "sette conti".
- [ ] **Step 3:** aggiungere `revolut` a `Elenchi.Conti` dopo `bper` e `case "revolut": return "Revolut";` in `Saldi.Nome`; in `app.js` `CONTI.revolut = 'Revolut'`, suggerimento `'Il saldo del conto principale nell\'app Revolut, senza il conto deposito'`, carta `['revolut', 'Revolut']` dopo Nexi.
- [ ] **Step 4:** test C# → `OK: 234 test`; `node --test pc/test/js/` → `fail 0`.
- [ ] **Step 5:** commit "Revolut tra i conti".

### Task 2: Sposta soldi verso e dai risparmi (PC)

**Files:** Modify `pc/web/formato.js` (`movimentoSposta`), `pc/web/app.js` (`apriSposta`); Test `pc/test/js/formato.test.js`; prova della finestra (skill) blocco 9.

**Interfaces:** Produces `F.movimentoSposta(da, a, centesimi, data, nota)` dove `da`/`a` sono `{ tipo: 'conto' | 'risparmio', id, nome, portafoglio: bool, carta: bool }`; restituisce il movimento da mandare a `POST /api/movimenti` (con `fonte: 'manuale'`) oppure lancia `Error` con i testi dei Global Constraints.

- [ ] **Step 1: test che falliscono** — conto → conto (giroconto, descrizione "A → B", e "Pagamento Carta X" verso una carta), conto → portafoglio (carico "Prelievo"/"Ricarica Satispay"), conto → risparmio e risparmio → conto (forme dei Global Constraints), risparmio → contanti (spostamento, non carico), stessi conti e due risparmi (errori).
- [ ] **Step 2:** `node --test pc/test/js/` → FAIL "F.movimentoSposta is not a function".
- [ ] **Step 3:** scrivere `movimentoSposta`; in `apriSposta` le select hanno due gruppi (`Conti`, `Risparmi` da `risparmiMenu`, valori `r:<id>`), la spiegazione cambia con la scelta, il salvataggio usa `F.movimentoSposta`.
- [ ] **Step 4:** test JS → `fail 0`; nella prova della finestra, blocco 9 dopo "Sposta soldi BPER → Nexi": la spesa con la carta mostra `Revolut`; "Revolut" in "Nei tuoi conti" con "Imposta"; Sposta BPER → "Libretto di prova" 100 € (BPER −100, "Messi da parte" +100) e ritorno 40 € (BPER +40, "Messi da parte" −40).
- [ ] **Step 5:** compilare, prova della finestra (programma chiuso con il sì dell'utente) → tutti OK, impronta `True`; commit "Sposta soldi verso e dai risparmi"; push su `app-iphone` dopo la scansione dei dati veri.

### Task 3: Revolut nell'app iPhone

**Files:** Modify `ios/QuantoResta/NuovaSpesaView.swift` (caso `revolut`, nome "Revolut"), `ios/QuantoResta/Negozio.swift` (`nomiConti["revolut"] = "Revolut"`).

- [ ] **Step 1:** aggiungere il caso e il nome; nessuna logica nuova in QuantoRestaCore.
- [ ] **Step 2:** commit "App iPhone: Revolut tra le carte", push su `app-iphone`; "Test logica iPhone" e "Compila iPhone" verdi.
- [ ] **Step 3:** chiedere all'utente il sì, poi `gh workflow run "TestFlight iPhone" --ref app-iphone`; attendere la build e dare il link.
