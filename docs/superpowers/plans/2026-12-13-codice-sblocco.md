# Codice di sblocco e conferma delle modifiche — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** la finestra del PC si apre solo con un codice di 6 cifre, chiede di nuovo il codice prima di
salvare i valori importanti, e la copia di sicurezza in OneDrive è cifrata.

**Architecture:**
- `Codice` custodisce il codice in `codice.json`: verifiche PBKDF2, codice di riserva, tentativi e chiave
  delle copie protetta da DPAPI.
- `CopiaCifrata` cifra e apre le copie.
- `Sicurezza` tiene le sessioni, risponde a `/api/codice/*` e decide cosa è permesso.
- Il server usa un cookie di sessione e chiede a `Sicurezza` prima di ogni `/api/*`.
- La finestra mostra la schermata di blocco e la finestrella di conferma.

**Tech Stack:** C# 5 (.NET Framework 4.8, csc), `System.Security.dll` (DPAPI), pagina HTML/JS dentro l'EXE,
prove con `esegui-prova.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-13-codice-sblocco-design.md`

## Global Constraints
- **C# 5:** niente `$""`, `?.`, `nameof`, membri `=>`. Testi in italiano semplice. Nessun dato vero nel
  repository. Prove della finestra solo con `esegui-prova.ps1`.
- **Codice:** 6 cifre. Rifiutati: tutte uguali; sequenze crescenti o decrescenti di passo 1, anche
  `012345` e `987654`.
- **Codice di riserva:** 12 caratteri da `ACDEFHJKLMNPQRTUVWXY3479`, mostrati come `XXXX-XXXX-XXXX`;
  in ingresso maiuscole, senza spazi e trattini.
- **Derivazione:** `M = PBKDF2-SHA256(segreto, sale 16 byte, iterazioni, 32 byte)`; nel programma 100.000
  iterazioni, nei test 1.000. `verifica = HMAC-SHA256(M, "verifica")`, chiave che chiude `K` =
  `HMAC-SHA256(M, "copie")`. `K` = 32 byte casuali, DPAPI `CurrentUser`.
- **Tempi:** sessione 5 minuti dall'ultima richiesta (`GET /api/stato` e `GET /api/codice` non contano);
  conferma 5 minuti.
- **Tentativi:** dal 5° errore di fila attesa di 60 s, raddoppiata a ogni errore successivo, al massimo
  1800 s. Il codice giusto azzera. Errori e attesa stanno in `codice.json`.
- **Cookie:** `qr-sessione=<token>; Path=/; HttpOnly; SameSite=Strict`. Per cancellarlo: `Max-Age=0`.
- **Testi esatti:**
  - "Il codice deve avere 6 cifre"
  - "Codice troppo facile da indovinare: scegline un altro"
  - "Codice sbagliato"
  - "Codice di riserva sbagliato"
  - "Troppi tentativi: riprova tra N secondi" / "tra 1 minuto" / "tra N minuti" (minuti arrotondati per
    eccesso, dai 60 s in su)
  - "Il codice c'è già" (409)
  - "Il codice non è ancora stato scelto" (409)
  - "Quanto Resta è bloccato" (401, `bloccato: true`)
  - "Per salvare questa modifica serve il codice" (403, `serveCodice: true`)
  - "Codice sbagliato o copia rovinata"
  - "Non è una copia di Quanto Resta"

## Review Focus
1. **Le domande di controllo tengono viva la sessione per sempre** (la finestra chiede lo stato ogni
   10 s). → Task 3 `TestSessioneScadeAncheConLoStato`.
2. **Un altro programma del PC legge le cifre senza cookie** (mese, movimenti, risparmi, prezzi).
   → Task 3 `TestSenzaSessioneTuttoBloccato`.
3. **Cambiare il codice rende illeggibili le copie vecchie.** → Task 2 `TestCambiaCodiceTieneLeCopie`.
4. **Riavviare il programma azzera l'attesa dopo i tentativi.** → Task 1 `TestAttesaRestaDopoIlRiavvio`.
5. **Un file rovinato o estraneo sovrascrive i dati nel ripristino.** → Task 2
   `TestRipristinoRifiutaCopiaRovinata`: dati uguali, nessun file "prima del ripristino".

---

### Task 1: Il codice custodito

**Files:**
- Create: `pc/logica/Codice.cs`
- Modify: `pc/compila.cmd`, `pc/test/compila-test.cmd` (`/r:System.Security.dll`)
- Test: `pc/test/TestCodice.cs`

**Interfaces:**
- Produces:
  - `enum EsitoCodice { Giusto, Sbagliato, Attendi }`
  - `class ProvaCodice { EsitoCodice esito; int secondi; }`
  - `class ChiaveAvvolta { string chi /* "codice" | "riserva" */; string sale, iv, avvolta /* base64 */; int iterazioni; }`
  - `class Codice`:
    - `const int IterazioniNormali = 100000`
    - `Codice(string percorsoFile, int iterazioni)`
    - `bool Impostato`
    - `static string Controlla(string codice)`: `null` se va bene, altrimenti il messaggio
    - `string Imposta(string codice)`: restituisce la riserva formattata
    - `ProvaCodice Prova(string codice, DateTime adesso)`
    - `ProvaCodice ProvaRiserva(string riserva, DateTime adesso)`
    - `void Cambia(string nuovo)`
    - `string NuovaRiserva()`
    - `byte[] ChiaveCopie()`
    - `List<ChiaveAvvolta> Avvolte()`
    - `static string NormalizzaRiserva(string)`
    - `static byte[] Deriva(string segreto, byte[] sale, int iterazioni)`
    - `static string TestoAttesa(int secondi)`
  - `Imposta`, `Cambia`: codice non valido → `ErroreApi(400, messaggio di Controlla)`. `Imposta` con
    codice già presente → `ErroreApi(409, "Il codice c'è già")`.

- [ ] **Step 1: test che falliscono** (`Nuovo()` = `new Codice(Path.Combine(T.CartellaTemporanea(), "codice.json"), 1000)`)
  - `TestCodiciTroppoFacili`:
    - `Controlla` dà "Il codice deve avere 6 cifre" per `"12345"`, `"1234567"`, `"12a456"`, `""`, `null`;
    - dà "Codice troppo facile…" per `000000`, `999999`, `123456`, `012345`, `654321`, `987654`;
    - dà `null` per `246810`, `135790`, `112233`.
  - `TestImpostaEVerifica`:
    - `Imposta("246810")`: la riserva corrisponde a `^[ACDEFHJKLMNPQRTUVWXY3479]{4}-[…]{4}-[…]{4}$`;
    - il file esiste e non contiene `246810` né la riserva senza trattini;
    - `Prova("246810")` → Giusto, `Prova("246811")` → Sbagliato;
    - un `new Codice(stesso file, 1000)` dà Giusto con `246810` ed è `Impostato`;
    - un secondo `Imposta` → `ErroreApi` 409.
  - `TestTentativi` (adesso t0):
    - 5 `Prova` sbagliate: la quinta → Sbagliato; poi `Prova` giusta a t0+10s → Attendi con
      `secondi == 50`;
    - a t0+61s giusta → Giusto;
    - poi 5 sbagliate a t1 → attesa 60; a t1+61s sbagliata → Sbagliato e attesa 120 (`Prova` a t1+62s →
      Attendi, `secondi == 119`);
    - attesa massima: 12 errori di fila → `secondi <= 1800`.
  - `TestAttesaRestaDopoIlRiavvio`: 5 sbagliate, poi `new Codice(stesso file)` → `Prova` giusta a t0+10s
    → Attendi.
  - `TestRiserva`:
    - `ProvaRiserva` con la riserva in minuscolo, senza trattini e con spazi → Giusto; un'altra →
      Sbagliato (conta come un tentativo);
    - `Cambia("135790")` → `Prova("135790")` Giusto, `Prova("246810")` Sbagliato; la riserva vecchia
      resta Giusto;
    - `NuovaRiserva()` → la vecchia Sbagliato, la nuova Giusto.
  - `TestChiaveCopie`:
    - `ChiaveCopie()` ha 32 byte, uguale prima e dopo `Cambia` e `NuovaRiserva`, e uguale con una nuova
      istanza;
    - `Avvolte()` ha 2 voci, `chi` = `codice` e `riserva`;
    - dopo `Cambia` cambia il `sale` della voce `codice`.
  - `TestTestoAttesa`: 30 → "30 secondi", 60 → "1 minuto", 61 → "2 minuti", 1800 → "30 minuti".
- [ ] **Step 2:** `cmd //c "pc\\test\\compila-test.cmd"`. Atteso: non compila (manca `Codice`).
- [ ] **Step 3:** `Codice.cs` e `/r:System.Security.dll` in tutti e due i `.cmd`.
  - File JSON (`Json.Scrivi`) scritto con `.tmp` + sostituzione. Campi: `versione`, `iterazioni`,
    `sale`, `verifica`, `saleRiserva`, `verificaRiserva`, `chiave` (DPAPI, base64), `avvolte`,
    `sbagliati`, `attesaFino` (ms).
  - `K` chiusa con AES-256-CBC (PKCS7, IV 16 byte casuali). `RNGCryptoServiceProvider` per sali, chiavi
    e riserva.
  - Confronto delle verifiche a tempo costante.
- [ ] **Step 4:** stessi test. Atteso: `OK: N test`, con N = 155 + i nuovi.
- [ ] **Step 5:** commit "Codice di sblocco: il codice custodito nel PC".

### Task 2: Copie cifrate e ripristino

**Files:**
- Create: `pc/logica/CopiaCifrata.cs`, `pc/logica/ApiCopie.cs` (partial `Api`)
- Modify: `pc/logica/Archivio.cs`, `pc/logica/Api.cs` (una riga nello `switch`)
- Test: `pc/test/TestCopiaCifrata.cs`

**Interfaces:**
- Consumes: `Codice.ChiaveCopie()`, `Codice.Avvolte()`, `Codice.Deriva`, `Codice.NormalizzaRiserva` (Task 1).
- Produces:
  - `static class CopiaCifrata`:
    - `string Cifra(string json, Codice codice)`: busta JSON
      `{formato:"quanto-resta-copia-cifrata", versione:1, chiavi, iv, dati, firma}`;
    - `bool ECifrata(string contenuto)`;
    - `string Apri(string contenuto, string codiceORiserva)`.
  - Errori di `Apri`: `ErroreApi(400, "Codice sbagliato o copia rovinata")` e
    `ErroreApi(400, "Non è una copia di Quanto Resta")`.
  - `Archivio`:
    - `static Dati Leggi(string json)`: `null` se non sono dati validi; `Prova` la usa;
    - `string SostituisciTutto(Dati d, DateTime adesso)`: restituisce il percorso del file
      `dati.prima-del-ripristino-yyyyMMdd-HHmmss.json`.
  - `POST /api/copie/ripristina`:
    - corpo `{contenuto, codice}`, risposta `{primaDelRipristino}`;
    - una copia in chiaro (dati validi) si accetta senza aprirla;
    - un contenuto che non è né busta né dati validi → 400 "Non è una copia di Quanto Resta".

- [ ] **Step 1: test che falliscono** (`Codice` con 1000 iterazioni, `246810`)
  - `TestCopiaSiApreConCodiceERiserva`:
    - `Cifra` di un json con `"PROVA-SEGRETA"`: il contenuto non contiene `PROVA-SEGRETA` ed
      `ECifrata` è vero;
    - `Apri` col codice e con la riserva (minuscola, senza trattini) restituisce il json identico;
    - `Apri` con `"111222"` → 400 "Codice sbagliato o copia rovinata";
    - `ECifrata("{\"versione\":1}")` è falso.
  - `TestCopiaToccataNonSiApre`: cambiare un carattere di `dati` nella busta → 400 "Codice sbagliato o
    copia rovinata"; `Apri("ciao", …)` → 400 "Non è una copia di Quanto Resta".
  - `TestCambiaCodiceTieneLeCopie`:
    - copia A fatta prima di `Cambia("135790")`: si apre con `246810` e con la riserva;
    - copia B fatta dopo: si apre con `135790` e non con `246810`.
  - `TestRipristinoSostituisceIDati`:
    - archivio con una spesa "ADESSO"; copia cifrata di dati con una spesa "VECCHIA";
    - `POST /api/copie/ripristina` → 200;
    - `a.Dati.movimenti` contiene "VECCHIA" e non "ADESSO";
    - `dati.json` su disco contiene "VECCHIA";
    - il file `primaDelRipristino` esiste e contiene "ADESSO".
    - Stessa cosa con la copia in chiaro (il json dei dati vecchi) e `codice` vuoto.
  - `TestRipristinoRifiutaCopiaRovinata`: busta toccata e `contenuto: "ciao"` → 400. `dati.json` è
    identico a prima e nella cartella non c'è nessun file `dati.prima-del-ripristino-*`. Con codice
    sbagliato → 400.
- [ ] **Step 2:** test. Atteso: non compila.
- [ ] **Step 3:** il codice.
  - `dati` = AES-256-CBC dei byte UTF-8 del json con chiave `HMAC(K, "cifra")`.
  - `firma` = `HMAC-SHA256(HMAC(K, "firma"), iv ‖ dati)`.
  - `Apri` prova la voce `codice` con il testo così com'è e la voce `riserva` con `NormalizzaRiserva`.
    Una `K` aperta vale solo se la firma torna.
  - `SostituisciTutto` copia il file attuale nel file "prima", poi `Dati = d` e `Scrivi()`.
- [ ] **Step 4:** test. Atteso: `OK`.
- [ ] **Step 5:** commit "Codice di sblocco: copie cifrate e ripristino".

### Task 3: Sessioni e conferme

**Files:**
- Create: `pc/logica/Sicurezza.cs`
- Test: `pc/test/TestSicurezza.cs`

**Interfaces:**
- Consumes: `Codice` (Task 1), `Risposta`, `ErroreApi`, `Json`.
- Produces: `class Sicurezza`:
  - `Sicurezza(Codice codice)`, `Codice Codice`;
  - `static bool RichiedeConferma(string metodo, string percorso, string corpo)`;
  - `bool Sbloccato(string token, DateTime adesso)`: non rinnova la sessione;
  - `Risposta Controlla(string metodo, string percorso, string corpo, string token, DateTime adesso)`:
    `null` = avanti;
  - `Risposta GestisciCodice(string metodo, string percorso, string corpo, string token, DateTime adesso, out string nuovoToken)`:
    per `/api/codice` e `/api/codice/*`. `nuovoToken` vale `""` quando il cookie va cancellato
    (`blocca`);
  - `void BloccaTutto()`.
  - Thread-safe con un blocco interno.
- Percorsi di `GestisciCodice`:
  - `GET /api/codice` → `{impostato, sbloccato, attesa}`;
  - `POST imposta {codice}` → `{riserva}` e apre la sessione;
  - `POST sblocca {codice}`;
  - `POST riserva {riserva, nuovo}`: con la riserva giusta cambia il codice e apre la sessione;
  - `POST blocca`.
  - Con la sessione:
    - `POST conferma {codice}`;
    - `POST cambia {attuale, nuovo}`;
    - `POST nuova-riserva {codice}` → `{riserva}`;
    - `POST attivo` → `{}`.
  - Errori:
    - Sbagliato → 400 con "Codice sbagliato" o "Codice di riserva sbagliato";
    - Attendi → 429 "Troppi tentativi: riprova tra …";
    - `sblocca` o `riserva` senza codice impostato → 409 "Il codice non è ancora stato scelto".

- [ ] **Step 1: test che falliscono** (`Codice` a 1000 iterazioni in una cartella temporanea; adesso t0; token dal parametro `out`)
  - `TestRichiedeConferma`, vero per:
    - `DELETE /api/movimenti/x`, `DELETE /api/categorie/x`;
    - `POST /api/ricorrenti`, `POST /api/impostazioni`;
    - `POST /api/risparmi`, `POST /api/valori-risparmio`;
    - `POST /api/titoli`, `POST /api/titoli/x/prezzo`, `POST /api/operazioni`;
    - `POST /api/copie/ripristina`;
    - `POST /api/movimenti` con `"tipo":"spostamento"`.

    Falso per:
    - `POST /api/movimenti` con `"tipo":"spesa"` e con corpo non JSON;
    - `POST /api/categorie`, `POST /api/regole`;
    - `POST /api/movimenti/x/ripristina`, `POST /api/risparmi/x/ripristina`;
    - `GET /api/mese?m=2026-12`.
  - `TestSenzaSessioneTuttoBloccato`:
    - `Controlla` senza token, e con token inventato, su `GET /api/mese`, `GET /api/movimenti`,
      `GET /api/risparmi`, `GET /api/titoli/cerca`, `POST /api/quotazioni/aggiorna`,
      `POST /api/aggiorna` → 401 con `bloccato` e "Quanto Resta è bloccato";
    - `GET /api/codice` → `impostato` falso.
  - `TestImpostaUnaVoltaSola`:
    - `imposta 246810` → 200 con `riserva` e token non vuoto; poi `Controlla(GET /api/mese, token)` →
      `null`;
    - un secondo `imposta` → 409;
    - `imposta 123456` su un codice nuovo → 400 "Codice troppo facile…".
  - `TestSbloccaETentativi`:
    - `sblocca 111111` → 400 "Codice sbagliato";
    - dopo altri 4 errori → `sblocca 246810` dà 429 con "Troppi tentativi: riprova tra";
    - a t0+61s → 200 e token.
  - `TestSessioneScadeAncheConLoStato`:
    - sessione a t0; `Controlla(GET /api/mese)` a t0+4min → `null`;
    - `Controlla(GET /api/stato)` ogni minuto fino a t0+9min, e `Sbloccato` a t0+8min → vero;
    - a t0+9min01s `Controlla(GET /api/mese)` → 401.
  - `TestConferma`:
    - con sessione appena aperta, `Controlla(DELETE /api/movimenti/x)` → 403 con `serveCodice` e "Per
      salvare questa modifica serve il codice";
    - `conferma 111111` → 400;
    - `conferma 246810` → 200, poi `DELETE` → `null`;
    - `GET` a t+4min (rinnova la sessione), `DELETE` a t+5min30s → 403.
  - `TestBloccaTutto`: dopo `BloccaTutto()` → 401. `blocca` → `nuovoToken == ""` e quel token → 401.
  - `TestRiservaCambiaIlCodice`:
    - `riserva {riserva: <in minuscolo>, nuovo: "135790"}` → 200 e token;
    - `sblocca 135790` → 200, `sblocca 246810` → 400.
  - `TestCambiaEnuovaRiserva`:
    - `cambia` senza sessione → 401;
    - con sessione `cambia {attuale: 111111}` → 400;
    - `cambia {attuale: 246810, nuovo: 135790}` → 200;
    - `nuova-riserva {codice: 135790}` → `{riserva}` diversa dalla prima.
- [ ] **Step 2:** test. Atteso: non compila.
- [ ] **Step 3:** `Sicurezza.cs`.
  - Token: 32 byte casuali in base64url.
  - Sessione `{ultimoUso, confermatoFino}`.
  - `Controlla` toglie le sessioni scadute, rinnova `ultimoUso` (tranne `GET /api/stato`), poi controlla
    la conferma.
  - In `RichiedeConferma` il corpo si legge con `Json.Leggi<Movimento>` dentro un `try`.
- [ ] **Step 4:** test. Atteso: `OK`.
- [ ] **Step 5:** commit "Codice di sblocco: sessioni e conferme".

### Task 4: Il programma usa il codice

**Files:**
- Modify: `pc/app/Server.cs`, `pc/app/Program.cs`
- Create (fuori dal repo, nella skill): `scripts/prova-codice.mjs` (prova delle API)
- Modify (skill): `scripts/esegui-prova.ps1`

**Interfaces:**
- Consumes: `Sicurezza`, `CopiaCifrata.Cifra`, `Codice.IterazioniNormali`.
- Produces:
  - `Program.Sicurezza`;
  - `Program.Prova` (`QUANTORESTA_PROVA=1`: niente copie di sicurezza);
  - `/api/stato` con `sbloccato`;
  - cookie `qr-sessione`.

- [ ] **Step 1: prova che fallisce.** `prova-codice.mjs` (Node, `fetch` verso `127.0.0.1:47816` con
  `X-QuantoResta: 1`, cookie gestito a mano) controlla:
  - `GET /api/mese?m=…` senza cookie → 401 `bloccato`;
  - `GET /api/codice` → `impostato` falso;
  - `POST /api/codice/imposta {codice:"246810"}` → 200, `Set-Cookie` con `qr-sessione=`, `HttpOnly`,
    `SameSite=Strict`;
  - con il cookie `GET /api/mese` → 200 e `GET /api/stato` → `sbloccato` vero;
  - `DELETE /api/regole/inesistente` → 403 `serveCodice`;
  - `POST /api/codice/conferma` → 200, poi la stessa `DELETE` → 404;
  - `POST /api/codice/blocca` → `Set-Cookie` con `Max-Age=0`, poi `GET /api/mese` → 401.

  `esegui-prova.ps1`:
  - mette da parte anche `codice.json` (se c'è), lo toglie per la prova e lo rimette alla fine, con il
    controllo dell'impronta;
  - avvia con `QUANTORESTA_PROVA=1`.

  Lanciare con `-Script prova-codice.mjs` prima di toccare il programma. Atteso: FAIL.
- [ ] **Step 2:** `Server.cs`.
  - Legge il cookie `qr-sessione`. `/api/codice*` passa a `GestisciCodice`, con `Set-Cookie`.
  - `GET /api/apri` e `GET /api/stato` restano aperti, e lo stato aggiunge `sbloccato`.
  - Prima di `/api/aggiorna`, `/api/titoli/cerca`, `/api/quotazioni/aggiorna` e `Api.Gestisci` c'è
    `Sicurezza.Controlla`.
  - `Invia` accetta intestazioni in più. Codici 401 "Unauthorized" e 429 "Too Many Requests".
- [ ] **Step 3:** `Program.cs`.
  - Crea `Sicurezza` con `codice.json` nella cartella dei dati.
  - `SystemEvents.SessionSwitch` (`SessionLock`) e `PowerModeChanged` (`Suspend`) → `BloccaTutto`.
  - La copia di sicurezza si fa solo se `backup && !Prova && Codice.Impostato`, con contenuto
    `CopiaCifrata.Cifra(...)`.
- [ ] **Step 4:** compila (`Stop-Process -Name QuantoResta …; & .\pc\compila.cmd`), test C#, poi
  `esegui-prova.ps1 -Script prova-codice.mjs` → tutto OK, "impronta uguale: True".
- [ ] **Step 5:** commit "Codice di sblocco: il programma chiede il codice".

### Task 5: La finestra

**Files:**
- Modify: `pc/web/app.js`, `pc/web/pagina.html`, `pc/web/stile.css`, `pc/LEGGIMI.md`
- Modify (skill): `scripts/prova-finestra.mjs`, `scripts/foto.mjs`, `scripts/foto-mese.mjs`,
  `references/prove.md`, `references/progetto.md`

**Interfaces:**
- Consumes: le API di Task 3 e 4.

- [ ] **Step 1: prove che falliscono** in `prova-finestra.mjs`.
  - **All'inizio:**
    - c'è `#blocco` in modo "scegli";
    - due codici diversi → errore "I due codici non sono uguali";
    - `246810` due volte → schermata della riserva (testo `XXXX-XXXX-XXXX`); "Continua" resta
      disattivato finché non si spunta "L'ho scritto su un foglio";
    - poi la Home è visibile.
  - Una `POST /api/codice/conferma` via `fetch` prima di ogni blocco che salva cose protette, così i
    controlli di oggi restano uguali.
  - **Alla fine:**
    - "Blocca" → `#blocco` visibile e `#vista` vuota;
    - `111111` → "Codice sbagliato";
    - `246810` → Home;
    - eliminare un pagamento di prova → compare "Inserisci il codice per salvare"; `111111` dà errore
      dentro la finestrella; `246810` → eliminato;
    - Impostazioni → "Cambia il codice" (246810 → 135790) → Blocca → `135790` sblocca;
    - "Ho dimenticato il codice" con la riserva vista all'inizio e il nuovo `246810` → Home;
    - `fetch` di `/api/mese` con `credentials: 'omit'` → 401.

  `foto.mjs` e `foto-mese.mjs`: prima di fotografare impostano il codice via `fetch`
  (`/api/codice/imposta`, poi ricaricano).

  Lanciare `esegui-prova.ps1`. Atteso: FAIL sui controlli nuovi.
- [ ] **Step 2:** `app.js`.
  - **All'avvio** `GET /api/codice` decide tra "scegli", "sblocca" e la partenza normale (il corpo di
    oggi di `avvia`, una volta sola).
  - **`api()`:**
    - 401 `bloccato` → `blocca()` ed errore "Quanto Resta è bloccato";
    - 403 `serveCodice` → `chiediConferma()` e ripete una volta; con "Annulla" dà l'errore "Modifica non
      salvata: serve il codice".
  - **`blocca()`:** chiude i `dialog[open]`, svuota `#vista`, mostra "sblocca".
  - **Controlli:**
    - `GET /api/stato` ogni 10 s e su `visibilitychange`; `sbloccato === false` → `blocca()`;
    - `pointerdown`, `pointermove`, `keydown`, `wheel` → `POST /api/codice/attivo` al massimo una volta
      ogni 60 s.
  - **Pulsante "Blocca"** sotto "Nascondi importi".
  - **Impostazioni**, scheda "Codice di sblocco":
    - "Cambia il codice" (attuale, nuovo, ripeti);
    - "Nuovo codice di riserva" (codice, poi la riserva nuova con la spunta).
  - **Impostazioni**, scheda "Copia di sicurezza":
    - testo nuovo "cifrata: si apre con il codice o con il codice di riserva";
    - "Ripristina una copia" (file `.json` + codice) → `POST /api/copie/ripristina`, poi ricarica
      categorie, menu e vista, con l'avviso "Copia ripristinata".
  - Codice: `type=password`, `inputmode=numeric`, `maxlength=6`, `autocomplete=off`.
  - `pagina.html`: `<div id="blocco" hidden>` e il pulsante. `stile.css`: la schermata sopra tutto
    (anche sopra `#avviso`), con i colori del tema chiaro e scuro.
- [ ] **Step 3:**
  1. compila;
  2. test C# e JS (`node --test pc/test/js/`);
  3. `esegui-prova.ps1` → tutti OK e "impronta uguale: True";
  4. fotografie con i dati inventati di `#blocco`, riserva, conferma e Impostazioni, in chiaro e in
     scuro: guardarle;
  5. `LEGGIMI.md` (codice, riserva, copie cifrate, ripristino) e `prove.md` / `progetto.md` della skill.
- [ ] **Step 4:** commit "Codice di sblocco: schermata di blocco e conferma nella finestra".
