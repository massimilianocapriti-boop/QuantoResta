# Spostamenti fissi — piano di lavoro

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** "Ripeti" in Sposta soldi: uno spostamento che il programma PC segna da solo ogni 1/2/3/6/12 mesi, conta in "Ti restano" come messo da parte e si gestisce da Pagamenti.

**Architecture:** Una raccolta nuova `spostamentiFissi` (record `SpostamentoFisso` con un movimento modello e il calendario). `SpostamentiFissi.Genera` crea i movimenti dovuti (all'avvio, ogni 10 minuti, dopo ogni salvataggio), segnando solo le date dei mesi dopo quello dell'ultima già segnata. `Calcolo` aggiunge i versamenti non ancora segnati del mese ai "messi da parte". La finestra aggiunge "Ripeti" in Sposta soldi e il gruppo "Spostamenti fissi" in Pagamenti.

**Tech Stack:** C# 5 con il csc di .NET 4 (niente `$""`, `?.`, `nameof`), JavaScript della finestra in Edge, test C# con MiniTest (`pc/test`), test JS con `node --test`, prova della finestra con `esegui-prova.ps1` della skill quanto-resta.

**Spec:** `docs/superpowers/specs/2026-12-18-spostamenti-fissi-design.md`

## Global Constraints

- Mai dati veri nel repository (test, commenti, messaggi di commit): nomi e cifre inventati.
- Solo programma PC: niente file in `ios/`, niente build TestFlight.
- Testi della finestra in italiano semplice, come quelli esistenti.
- Salvare e fermare uno spostamento fisso chiedono il codice di sblocco (403 `serveCodice` come gli altri POST protetti).
- Frequenze ammesse: 1, 2, 3, 6, 12 mesi (`Api.Frequenze`).
- Fonte dei movimenti creati: `fisso`.
- Si segnano solo le date dei **mesi dopo quello dell'ultima già segnata**, contando anche i movimenti eliminati (così spostare il giorno non rifà il mese già segnato).
- messi da parte = max(quota, spostati + daSpostare) − rientrati.
- Prova della finestra solo con `esegui-prova.ps1`, dopo aver chiesto all'utente di chiudere il programma.

## Review Focus

- Un movimento creato e poi modificato a mano (importo, nota) non deve far ricreare quella data → test in Task 3.
- Un movimento creato e poi eliminato non torna, nemmeno dopo un altro giro di `Genera` → test in Task 1.
- Cambiare inizio o frequenza dopo qualche mese non crea doppioni nel passato → test in Task 1.
- Inizio il 31: nei mesi corti cade nell'ultimo giorno (come i Pagamenti) → test in Task 1.
- Uno spostamento fisso con fine passata o fermato non crea niente e non conta in "Ti restano" → test in Task 1 e Task 2.

---

### Task 1: Modello e motore degli spostamenti fissi

**Files:**
- Modify: `pc/logica/Modello.cs` (classe `SpostamentoFisso`, `Dati.spostamentiFissi` + `Completa`, campi `Movimento.spostamentoFisso` e `Movimento.dataPrevista`, `Elenchi.Fonti` + `"fisso"`)
- Modify: `pc/logica/Archivio.cs` (`Salva` e `Collezione("spostamenti-fissi")`)
- Create: `pc/logica/SpostamentiFissi.cs`
- Test: `pc/test/TestSpostamentiFissi.cs` (classe `SpostamentiFissiTest`)

**Interfaces:**
- Produces:
  - `class SpostamentoFisso : Record { Movimento modello; int frequenzaMesi; string inizio; string fine; }` (`modello` usa solo tipo, conto, centesimi, risparmio, altroConto, portafoglio, descrizione, nota)
  - `Movimento.spostamentoFisso` (id del fisso) e `Movimento.dataPrevista` (data del calendario)
  - `static List<string> SpostamentiFissi.Date(SpostamentoFisso f, string mese)`
  - `static string SpostamentiFissi.UltimaSegnata(SpostamentoFisso f, List<Movimento> movimenti)` (null se nessuna)
  - `static string SpostamentiFissi.Prossima(SpostamentoFisso f, List<Movimento> movimenti)` (null = finito)
  - `static int SpostamentiFissi.Genera(Archivio a, string oggi, long ms)` (numero di movimenti creati)
  - `static long SpostamentiFissi.DaSpostare(Dati d, string mese)` (centesimi positivi)

- [ ] **Step 1: Scrivi i test che falliscono** in `pc/test/TestSpostamentiFissi.cs`, con un fisso inventato "Fondo di prova" (`modello`: tipo `spostamento`, conto `bper`, centesimi −12345, risparmio `r-prova`, descrizione "Messo da parte · Fondo di prova"), mensile dal 2027-01-05:
  - `TestDateDel31NeiMesiCorti`: inizio 2027-01-31 → `Date(f,"2027-02")` = ["2027-02-28"].
  - `TestGeneraSegnaLeDateFinoAOggi`: oggi 2027-03-10 → crea 3 movimenti (01-05, 02-05, 03-05) con `fonte "fisso"`, `spostamentoFisso` = id, `dataPrevista` = data, `data` = data, centesimi −12345, risparmio `r-prova`; secondo `Genera` lo stesso giorno → 0.
  - `TestEliminatoNonTorna`: dopo `Genera` elimina il movimento di 02-05 con `a.Elimina("movimenti", …)`; `Genera` di nuovo → 0 e il 02-05 resta eliminato.
  - `TestCambioDiCalendarioSenzaDoppioni`: generati 01-05 e 02-05 (oggi 2027-02-20), poi `inizio` = 2027-01-10 e salvato; `Genera` con oggi 2027-03-15 → crea solo 2027-03-10, non 2027-02-10 (totale 3 movimenti validi).
  - `TestFineEFermato`: con `fine` 2027-02-01 e oggi 2027-06-01 → 1 movimento, `Prossima` null; con `eliminato` = true → 0 movimenti.
  - `TestDaSpostare`: con oggi 2027-01-10 dopo `Genera` → `DaSpostare(d,"2027-01")` = 0, `DaSpostare(d,"2027-02")` = 12345; un fisso giroconto bper→revolut non conta (0); un fisso eliminato non conta.

- [ ] **Step 2: Lancia i test e guarda che falliscono**
  Run: `cmd /c "pc\test\compila-test.cmd"`
  Expected: compilazione non riuscita (`SpostamentoFisso` non esiste).

- [ ] **Step 3: Implementa** modello, archivio e `SpostamentiFissi.cs`.
  Le date: `Giorni.AggiungiMesi(inizio, k * frequenzaMesi)` per k = 0,1,… fino a `fine` (inclusa), come `Ricorrenti.TutteLeScadenze`. `UltimaSegnata`: la `dataPrevista` più alta tra i movimenti con quel `spostamentoFisso`, **eliminati compresi**. `Genera`: per ogni fisso non eliminato, le date con mese dopo il mese dell'ultima segnata e ≤ oggi diventano movimenti nuovi (id `"m-" + Guid`, campi copiati dal modello, `provvisorio` false), salvati con `a.Salva`. `DaSpostare`: solo modelli `spostamento` con `risparmio` e centesimi < 0, date del mese con mese dopo quello dell'ultima segnata.

- [ ] **Step 4: Lancia i test e guarda che passano**
  Run: `cmd /c "pc\test\compila-test.cmd"`
  Expected: `OK: <N> test` (234 + i nuovi), nessun fallimento.

- [ ] **Step 5: Commit** — `git add pc/logica/Modello.cs pc/logica/Archivio.cs pc/logica/SpostamentiFissi.cs pc/test/TestSpostamentiFissi.cs` e `git commit -m "Spostamenti fissi: modello e motore che li segna da solo"`.

### Task 2: "Ti restano" con i versamenti fissi

**Files:**
- Modify: `pc/logica/Calcolo.cs` (`RisultatoMese.daSpostare`, formula dei messi da parte)
- Test: `pc/test/TestSpostamentiFissi.cs`

**Interfaces:**
- Consumes: `SpostamentiFissi.DaSpostare(Dati, string)` (Task 1)
- Produces: `RisultatoMese.daSpostare` (long, centesimi)

- [ ] **Step 1: Scrivi i test che falliscono:**
  - `TestTiRestanoContaIlVersamentoDalPrimoDelMese`: entrate 200000 nel mese 2027-02, fisso da 12345 il 2027-02-05, oggi 2027-02-01, nessun movimento generato → `messiDaParte` 12345, `daSpostare` 12345, `tiRestano` 187655.
  - `TestNessunDoppioDopoLoSpostamento`: stesso caso con oggi 2027-02-06 dopo `Genera` → `messiDaParte` 12345, `daSpostare` 0.
  - `TestQuotaENonSomma`: quota euro 30000 con il fisso da 12345 non ancora segnato → `messiDaParte` 30000 (max, non 42345).
- [ ] **Step 2: Lancia** `cmd /c "pc\test\compila-test.cmd"` — Expected: i 3 test falliscono (`daSpostare` manca o messi da parte 0).
- [ ] **Step 3: Implementa** in `Calcolo.Mese`: `r.daSpostare = SpostamentiFissi.DaSpostare(d, mese)`; `r.messiDaParte = Math.Max(r.quota, r.spostati + r.daSpostare) - r.rientrati`.
- [ ] **Step 4: Lancia** `cmd /c "pc\test\compila-test.cmd"` — Expected: `OK`, anche i casi di `fixtures/calcolo` invariati.
- [ ] **Step 5: Commit** — `git commit -m "Ti restano: i versamenti fissi contano dal primo del mese"` con i due file.

### Task 3: API, codice di sblocco e lavoro ogni 10 minuti

**Files:**
- Modify: `pc/logica/Api.cs` (rotte `spostamenti-fissi`, `SalvaMovimento`)
- Modify: `pc/logica/Sicurezza.cs` (`case "spostamenti-fissi":` tra i POST protetti)
- Modify: `pc/app/Program.cs` (`LavoriPeriodici`)
- Test: `pc/test/TestApi.cs`, `pc/test/TestSicurezza.cs`

**Interfaces:**
- Consumes: Task 1
- Produces (usate dalla finestra, Task 4):
  - `GET /api/spostamenti-fissi` → lista dei fissi non eliminati, ognuno con i suoi campi più `prossima` (string|null)
  - `POST /api/spostamenti-fissi` corpo `{ id?, modello, frequenzaMesi, inizio, fine? }` → il fisso salvato più `prossima` e `segnati` (int); dopo il salvataggio chiama `Genera(a, oggi, ms)`
  - `DELETE /api/spostamenti-fissi/<id>`

- [ ] **Step 1: Scrivi i test che falliscono** (oggi del test = 2026-12-08):
  - `TestSpostamentoFissoSalvaESegnaSubito`: POST con inizio 2026-12-05, mensile, modello spostamento verso un risparmio creato nel test → 200, `segnati` 1, `prossima` "2027-01-05"; GET `/api/movimenti?m=2026-12` contiene un movimento con `fonte "fisso"`.
  - `TestSpostamentoFissoRifiutaDatiSbagliati`: 400 per frequenza 5, inizio non valido, `fine` prima di `inizio`, tipo `spesa`, centesimi 0, risparmio sconosciuto, giroconto con `altroConto` uguale a `conto`.
  - `TestModificaAManoNonRicrea`: POST di nuovo (stesso corpo + nota "cambiata", senza `spostamentoFisso` né `dataPrevista`) del movimento creato → il server tiene `spostamentoFisso` e `dataPrevista`; un altro POST del fisso dà `segnati` 0.
  - `TestMovimentoNuovoNonPuoFingersiFisso`: POST `/api/movimenti` nuovo con `spostamentoFisso` = "x" → salvato con `spostamentoFisso` null.
  - `TestFermareUnoSpostamentoFisso`: DELETE → GET non lo elenca più, i movimenti già creati restano.
  - In `TestSicurezza.cs`: `RichiedeConferma("POST","/api/spostamenti-fissi",…)` e `("DELETE","/api/spostamenti-fissi/sf-1",…)` sono veri.
- [ ] **Step 2: Lancia** `cmd /c "pc\test\compila-test.cmd"` — Expected: i nuovi test falliscono (404 `Pagina sconosciuta` / conferma falsa).
- [ ] **Step 3: Implementa.** Validazione come `SalvaRicorrente` più: tipo modello in {spostamento, giroconto, carico}; conto in `Elenchi.Conti`; centesimi ≠ 0; spostamento con `risparmio` esistente; giroconto con `altroConto` valido e diverso; carico con `portafoglio` in `Elenchi.Portafogli`; `fine` vuota → null, altrimenti valida e ≥ `inizio`; id nuovo `"sf-" + Guid`. In `SalvaMovimento`: se esiste già un movimento con quell'id, `spostamentoFisso` e `dataPrevista` si prendono da quello salvato; per un movimento nuovo si azzerano. In `LavoriPeriodici`, dopo le buste: `Genera` con la data di oggi e `Registra("Spostamenti fissi segnati: " + n)` se n > 0.
- [ ] **Step 4: Lancia** `cmd /c "pc\test\compila-test.cmd"` — Expected: `OK`.
- [ ] **Step 5: Commit** — `git commit -m "Spostamenti fissi: pagine dell'API, codice di sblocco e lavoro ogni 10 minuti"` con i file del task.

### Task 4: La finestra: "Ripeti" in Sposta soldi e il gruppo in Pagamenti

**Files:**
- Modify: `pc/web/formato.js` (`spostamentoFisso`, esportata in `Formato`)
- Modify: `pc/web/app.js` (`apriSposta`, `vistaPagamenti`, nuova `apriSpostamentoFisso(f)`)
- Test: `pc/test/js/formato.test.js`; prova della finestra `%USERPROFILE%\.claude\skills\quanto-resta\scripts\prova-finestra.mjs` (blocco nuovo 11, fuori dal repository)

**Interfaces:**
- Consumes: le tre rotte del Task 3; `F.movimentoSposta` (esistente)
- Produces: `F.spostamentoFisso(movimento, frequenzaMesi, fine)` → `{ modello: {tipo, conto, centesimi, risparmio, altroConto, portafoglio, descrizione, nota}, frequenzaMesi, inizio: movimento.data, fine: fine || null }` (i campi mancanti del movimento restano fuori o null; niente `data`, `fonte`, `id` nel modello)

- [ ] **Step 1: Scrivi il test JS che fallisce** `'spostamentoFisso: dal movimento di Sposta soldi al corpo per l\'API (18/12/2026)'`: da `F.movimentoSposta({tipo:'conto',id:'bper',nome:'Conto BPER'}, {tipo:'risparmio',id:'r-prova',nome:'Fondo di prova'}, 12345, '2027-01-05', null)` con frequenza 1 e fine '' → `inizio` '2027-01-05', `fine` null, `modello.centesimi` −12345, `modello.risparmio` 'r-prova', `modello.descrizione` 'Messo da parte · Fondo di prova', e `modello` senza `data` e `fonte`.
- [ ] **Step 2: Lancia** `node --test pc/test/js/` — Expected: FAIL "F.spostamentoFisso is not a function".
- [ ] **Step 3: Implementa** `spostamentoFisso` in `formato.js`; poi in `app.js`:
  - Sposta soldi: casella "Ripeti"; quando è spuntata compaiono "Quanto spesso" (le voci di `FREQUENZE`) e "Fino al" (data facoltativa) e la riga sotto dice "Si ripete da solo: il programma lo segna nel giorno previsto. Se quel giorno il PC è spento, lo segna appena lo accendi." Con "Ripeti" il salvataggio fa POST `/api/spostamenti-fissi` con `F.spostamentoFisso(...)` e l'avviso "Spostamento fisso salvato" più " · prossimo il <F.breve(prossima)>" se c'è.
  - Pagamenti: se ci sono fissi, una scheda "Spostamenti fissi" con la riga sotto "Si segnano da soli nel giorno previsto."; ogni riga: `modello.descrizione` in grassetto, sotto `FREQUENZE[frequenzaMesi]` · "prossimo il <breve>" (o "Finito"), a destra l'importo (valore assoluto, con l'occhio come le altre cifre).
  - `apriSpostamentoFisso(f)`: finestra "Spostamento fisso" con Importo, Quanto spesso, Fino al; Salva rimanda il fisso con l'importo nuovo e lo stesso segno del modello; il pulsante "Non ripetere più" chiede conferma ("Gli spostamenti già segnati restano.") e fa DELETE, avviso "Non si ripete più".
- [ ] **Step 4: Lancia** `node --test pc/test/js/` — Expected: tutti pass (19). Poi `cmd /c "pc\compila.cmd"` — Expected: "Versione 1.2026.…" senza errori.
- [ ] **Step 5: Blocco 11 della prova della finestra** (in `prova-finestra.mjs`, con il "Libretto vecchio" che la prova crea già nel blocco 9): Sposta soldi Conto BPER → Libretto vecchio, 50,00, data di oggi, Ripeti ogni mese → avviso "Spostamento fisso salvato"; in Pagamenti c'è "Spostamenti fissi" con "Messo da parte · Libretto vecchio"; `/api/movimenti` del mese ha un movimento `fonte "fisso"`; `/api/mese` del mese dopo ha `daSpostare` 5000; modifica a 60,00 → riga con 60,00; "Non ripetere più" → la scheda sparisce e il movimento di oggi resta.
- [ ] **Step 6: Prova della finestra** — chiedi all'utente di chiudere il programma, poi `& "$env:USERPROFILE\.claude\skills\quanto-resta\scripts\esegui-prova.ps1" *> <log>` — Expected: tutti i controlli passano, impronta dei dati veri True. Guarda le fotografie di Sposta soldi con Ripeti e di Pagamenti, in chiaro e in scuro, con i dati inventati.
- [ ] **Step 7: Commit** — `git commit -m "Finestra: Ripeti in Sposta soldi e Spostamenti fissi in Pagamenti"` con `formato.js`, `app.js`, `formato.test.js`.

### Chiusura

- [ ] Aggiorna la skill quanto-resta (`references/progetto.md`: modello `SpostamentoFisso`, regola "solo dopo l'ultima segnata", formula dei messi da parte; `references/prove.md`: blocco 11) e la memoria `quanto-resta-app`.
- [ ] Tutti i test: `cmd /c "pc\test\compila-test.cmd"` → `OK`; `node --test pc/test/js/` → tutti pass.
- [ ] Controllo dei dati veri sul diff e sui messaggi di commit prima di proporre il caricamento su GitHub (serve il sì dell'utente).
