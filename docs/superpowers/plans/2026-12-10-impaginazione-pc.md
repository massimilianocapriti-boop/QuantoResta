# Nuova impaginazione PC — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rifare l'impaginazione della finestra PC (menu a sinistra, barra in alto, Home a colonne) senza toccare calcoli e dati.

**Architecture:** Cambiano solo i quattro file serviti dal programma (`pc/web/pagina.html`, `stile.css`, `formato.js`, `app.js`). Le API restano quelle di oggi (`/api/mese` dà già `daPagareVoci` con `ricorrente`, `scadenza`, `centesimi` e `inRitardo`, oltre a `giorniRimasti` e `alGiorno`). Le funzioni pure nuove vanno in `formato.js`, testato con Node.

**Tech Stack:** HTML/CSS/JS senza librerie; Node 26 (`node --test`); prova dell'interfaccia con Edge headless via CDP.

**Spec:** `docs/superpowers/specs/2026-12-10-impaginazione-pc-design.md` (e il progetto generale `2026-12-08-quanto-resta-design.md`).

## Global Constraints
- Ogni testo che viene dai dati entra nella pagina con `textContent` (funzione `el`), mai come HTML.
- Ogni importo passa da `soldi()` / `cifra()`, così "Nascondi importi" vale ovunque.
- Colori dei grafici: `--serie-2` per le spese (come nel grafico dell'anno), `--serie-3` (#00b894 chiaro / #00a888 scuro) per i messi da parte, "ancora da pagare" con `--serie-2` a righe a 45°. Tavolozza verificata con `validate_palette.js`.
- Niente aspetto di FineMese: verde petrolio `--primario` e moneta d'oro.
- Repository pubblico: nelle prove e nei test solo dati inventati.
- Ogni prova sull'interfaccia vera: prima copia di `dati.json` e `dati.json.bak`, alla fine ripristino con controllo dell'impronta.

## Review Focus
- Mese passato o futuro nella Home: "Ti sono rimasti", niente "giorni a fine mese" né "al giorno", la barra resta giusta.
- "Ti restano" negativo: la barra non deve andare oltre il 100%; la cifra è rossa e c'è la frase "Hai già superato le entrate".
- Entrate a zero (busta non ancora letta e nessuna stima): niente divisione per zero, la barra è sostituita da una frase.
- Ricerca dalla barra in alto: porta in Spese con i risultati; cancellandola si torna al mese.
- "Nascondi importi": vale anche per i riquadri nuovi, i numeri nel menu restano visibili (sono conteggi, non soldi).

---

### Task 1: scadenze in chiaro

**Files:** Modify `pc/web/formato.js`; Test `pc/test/js/formato.test.js`

**Interfaces:** Produces `Formato.quando(scadenza: 'AAAA-MM-GG', oggi: 'AAAA-MM-GG') -> { testo: string, stato: 'ritardo'|'oggi'|'presto'|'' }`.

- [ ] Test `quando: oggi, domani, tra N giorni e in ritardo`:
  - `quando('2026-12-10','2026-12-10')` → `{testo:'Oggi', stato:'oggi'}`;
  - `('2026-12-11','2026-12-10')` → `{'Domani','presto'}`;
  - `('2026-12-13','2026-12-10')` → `{'Tra 3 giorni','presto'}`;
  - `('2026-12-22','2026-12-10')` → `{'Tra 12 giorni · 22 dic',''}`;
  - `('2026-12-09','2026-12-10')` → `{'In ritardo di 1 giorno','ritardo'}`;
  - `('2026-12-05','2026-12-10')` → `{'In ritardo di 5 giorni','ritardo'}`;
  - `('2027-01-02','2026-12-30')` → `{'Tra 3 giorni','presto'}` (a cavallo d'anno).
- [ ] Eseguire `node --test pc/test/js/`. Atteso: FAIL (`quando` non esiste).
- [ ] Implementare con differenza di giorni in UTC; "presto" fino a 3 giorni compresi; oltre i 3 giorni si aggiunge `· ` + `breve(scadenza)`.
- [ ] Eseguire `node --test pc/test/js/`. Atteso: tutti OK.
- [ ] Commit.

### Task 2: struttura della finestra

**Files:** Modify `pc/web/pagina.html`, `pc/web/stile.css`, `pc/web/app.js`, `pc/app/Program.cs` (finestra 1440×960)

**Interfaces:** Produces in `app.js`:
- `testata(...figli)`, che riempie `#testa-vista`;
- `barraMese()`, cioè le frecce, il titolo e i 12 mesi, legata a `meseScelto`;
- `aggiornaConteggi()`, che aggiorna i numerini `#conta-sistemare` e `#conta-ritardo`;
- la ricerca `#cerca` in alto, che imposta `cercato` e va a `#movimenti`.

Gli hash delle viste restano `mese`, `movimenti`, `pagamenti`, `anno`, `impostazioni`.

- [ ] `pagina.html`: `aside.lato` con marchio, `nav` (link `data-vista`), Impostazioni e `#occhio` in fondo; `div.corpo` con `header.barra-alta` (`#testa-vista`, ricerca `#cerca`, `#nuova-spesa`), le due barre di avviso che ci sono già e `main#vista`.
- [ ] `stile.css`:
  - layout a griglia `228px 1fr`;
  - stile del menu, della barra in alto, dei riquadri `.scheda` e delle colonne `.colonne` (due colonne sopra 1100px di contenuto);
  - tutto in chiaro e in scuro.
- [ ] `app.js`:
  - `mostra()` segna la voce attiva del menu, svuota `#testa-vista` e chiama `aggiornaConteggi()`;
  - `navMese` viene sostituito da `barraMese` e da `testata`;
  - la ricerca della vista Spese passa nella barra in alto.
- [ ] Compilare (`& .\pc\compila.cmd`) e aprire la finestra: nessun errore nella console, tutte le viste si aprono.
- [ ] Commit.

### Task 3: Home

**Files:** Modify `pc/web/app.js`, `pc/web/stile.css`

**Interfaces:**
- Consumes `/api/mese`, `/api/da-sistemare`, `/api/movimenti?m=`, `/api/ricorrenti` e `Formato.quando`.
- Produces `apriSpesa(opz)`, con `opz = { modo?: 'contanti'|'carta'|'entrata', ricorrente?: id }`. Con `ricorrente` la finestra parte già compilata: pagamento scelto, importo, categoria e descrizione.

- [ ] Riquadro "Ti restano":
  - "Ti sono rimasti" per i mesi passati, "Previsione" per quelli futuri;
  - la pillola "N giorni a fine mese" e la riga "X al giorno" solo per il mese in corso;
  - cifra rossa e frase "Hai già superato le entrate" quando è negativo.
- [ ] Barra delle entrate: segmenti proporzionali con il totale `max(entrate, spesi+messi+daPagare)`; il segmento "ti restano" solo se è positivo. Se le entrate sono a zero, al posto della barra la frase "La busta di questo mese non è ancora arrivata". Passando il mouse compare il dettaglio (nome, cifra, % delle entrate). Quattro riquadri come legenda, con la stima della busta segnata quando `entrateStimate`.
- [ ] Avviso "N spese da sistemare" con il pulsante "Sistema ora" (va a `#movimenti`), solo se N > 0.
- [ ] Tre pulsanti rapidi: `apriSpesa({modo:'contanti'})`, `apriSpesa({modo:'carta'})` e `apriSpesa({modo:'entrata'})`.
- [ ] "Dove vanno i soldi":
  - per ogni categoria una barra di quanto è stato speso e una tacca per "di solito";
  - la variazione con ▲/▼ quando `evidenzia`;
  - il dettaglio passando il mouse;
  - con meno di due mesi di storia, la frase di oggi.
- [ ] Colonna destra, "Da pagare questo mese": dalle `daPagareVoci`, con il cerchietto che apre `apriSpesa({modo:'carta', ricorrente})`, la scadenza scritta con `quando` e il totale.
- [ ] Colonna destra, "Ultime spese": i 6 movimenti più recenti del mese, che si aprono con `apriMovimento`.
- [ ] Commit.

### Task 4: Spese

**Files:** Modify `pc/web/app.js`, `pc/web/stile.css`

- [ ] Barra in alto: `barraMese()`.
- [ ] Contenuto in due colonne:
  - a sinistra, "Da sistemare" (se ce ne sono) e i movimenti del mese raggruppati per giorno, come righe di tabella: descrizione, categoria e conto, importo;
  - a destra, il riquadro "Per categoria", con barre e percentuali delle spese del mese; un clic su una categoria filtra l'elenco e un secondo clic toglie il filtro.
- [ ] Con la ricerca attiva: i risultati e il pulsante "Torna al mese", che svuota la ricerca.
- [ ] Commit.

### Task 5: Pagamenti, Anno, Impostazioni

**Files:** Modify `pc/web/app.js`, `pc/web/stile.css`

- [ ] **Pagamenti:**
  - in alto il titolo "Rate e contratti" e il pulsante "+ Aggiungi pagamento";
  - a sinistra l'elenco: nome, frequenza e categoria, stato (Finito / In ritardo / Pagato questo mese / Da pagare) con la scadenza scritta con `quando`, importo;
  - a destra il riquadro "Questo mese" (da pagare, già pagati, in ritardo) e i "Suggeriti".
- [ ] **Anno:**
  - l'anno con le frecce nella barra in alto;
  - il grafico a tutta larghezza;
  - sotto, la tabella e le categorie dell'anno in due colonne.
- [ ] **Impostazioni:** i riquadri su due colonne.
- [ ] Commit.

### Task 6: prova sulla finestra vera

**Files:** Modify la prova CDP nello scratchpad, `pc/LEGGIMI.md` se descrive la finestra

- [ ] Copia di `dati.json` e `dati.json.bak`; compilazione; Edge headless sulla porta 9333.
- [ ] Aggiornare `prova.mjs` ai selettori nuovi, mantenendo gli stessi controlli di oggi e aggiungendo:
  - i numerini del menu;
  - "Da pagare questo mese" con Luce e la scadenza in chiaro;
  - il cerchietto che apre la spesa già compilata con 80,00;
  - la ricerca dalla barra in alto.
- [ ] Eseguire la prova. Atteso: tutto OK, nessun errore nella console. Guardare le fotografie in chiaro e in scuro, a 1440 e a 1200 di larghezza.
- [ ] Ripristinare i dati con il controllo dell'impronta; `& .\pc\test\compila-test.cmd` (83 OK) e `node --test pc/test/js/`.
- [ ] Commit.
