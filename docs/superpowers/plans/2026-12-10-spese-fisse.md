# Spese fisse — piano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Dividere le spese in fisse e di tutti i giorni, nel calcolo e nella finestra.

**Architecture:** La regola sta nel calcolo C#, che restituisce i totali divisi e le categorie con `fissa`. La finestra la usa così com'è; solo per l'elenco dei movimenti la ripete in una riga (`eFissa`), con le categorie già risolte dal programma.

**Tech Stack:** C# 5 (`csc` .NET Framework 4), JS senza librerie, test MiniTest, fixtures JSON, `node --test`, prova CDP.

**Spec:** `docs/superpowers/specs/2026-12-10-spese-fisse-design.md`

## Global Constraints
- Importi in centesimi interi; `speseFisse + speseVariabili = spese` sempre.
- Categorie fisse iniziali: `bollette`, `abbonamenti`. Le categorie di sistema (`senza-categoria`, `contanti-da-dividere`, `satispay-da-dividere`) non sono mai fisse.
- Viola per le fisse: `--serie-fisse` #6a4ce2 (chiaro) / #9887ef (scuro).
- Solo dati inventati in test e fixtures; prova sulla finestra vera con copia e ripristino di `dati.json`.

## Review Focus
- La stessa categoria nei due gruppi (Casa: condominio collegato e ferramenta): due voci separate, ciascuna con il suo "di solito".
- Categoria fissa per l'utente ma spesa senza categoria: resta di tutti i giorni ("Da sistemare").
- Rimborso (importo positivo) di una spesa fissa: abbassa le fisse, non le altre.
- Cambiare la spunta "fissa" di una categoria cambia subito Home e Spese.
- Dati vecchi senza il campo `fissa`: Bollette e Abbonamenti risultano fisse.

---

### Task 1: calcolo

**Files:** `pc/logica/Portafogli.cs`, `pc/logica/Calcolo.cs`, `pc/logica/Categorie.cs`, `pc/logica/Modello.cs`; Test `pc/test/TestCalcolo.cs`, `pc/test/TestFixture.cs`, `fixtures/calcolo/13-fisse.json`, `fixtures/calcolo/LEGGIMI.md`

**Interfaces — Produces:**
- `Categoria.fissa : bool?`.
- `Categorie.Fissa(Dati d, string id) : bool`: vale `c.fissa ?? id in {bollette, abbonamenti}` e falso per le categorie di sistema.
- `Calcolo.EFissa(Dati d, Movimento m) : bool`: vale `(tipo spesa|portafoglio) && (m.ricorrente != null || (m.categoria != null && Categorie.Fissa(d, m.categoria)))`.
- `VoceSpesa.fissa`.
- `RisultatoMese.speseFisse`, `RisultatoMese.speseVariabili`.
- `VoceCategoria.fissa`.
- `RiepilogoMese.speseFisse`.

- [x] Fixture `13-fisse.json`. Dicembre 2026, oggi 2026-12-10:
  - bolletta 80 € in `bollette`;
  - condominio 70 € in `casa` collegato al ricorrente `cond`;
  - ferramenta 30 € in `casa`;
  - spesa 100 € in `spesa-alimentare`;
  - abbonamento 10 € in `abbonamenti`, con la categoria segnata `fissa:false` dall'utente;
  - rimborso +20 € in `bollette`.

  Atteso:
  - `spese` 27000, `speseFisse` 13000, `speseVariabili` 14000;
  - `categorie.bollette {fissa:true, speso:6000}`;
  - `casa` due volte: con `fissa:true` speso 7000 e con `fissa:false` speso 3000 (il runner sceglie la voce con il `fissa` atteso);
  - `abbonamenti {fissa:false, speso:1000}`.
- [x] `TestFissaSenzaCategoriaResta`: una spesa senza categoria, non collegata, è di tutti i giorni.
- [x] `TestContantiFissiOltreIPrelievi`: prelievo 50 €, poi una bolletta in contanti da 80 € nello stesso mese. Atteso: `spese` 8000, `speseFisse` 3000 (la parte oltre il prelievo), voce `bollette` fissa con speso 8000.
- [x] `TestAnnoSpeseFisse`: `RiepilogoMese.speseFisse` del mese uguale a quello di `Mese`.
- [x] Eseguire `& .\pc\test\compila-test.cmd`. Atteso: FAIL (campi mancanti).
- [x] Implementare. `Portafogli.Voci(movimenti, portafoglio, Func<Movimento,bool> eFissa = null)`. In `Categorie()` la chiave del gruppo è `(fissa, categoria)`.
- [x] Test. Atteso: tutti OK.
- [x] Commit.

### Task 2: API

**Files:** `pc/logica/Api.cs`; Test `pc/test/TestApi.cs`

- [x] `TestCategorieFisseIniziali`: `GET /api/categorie` restituisce `bollette.fissa == true`, `casa.fissa == false`, `senza-categoria.fissa == false`.
- [x] `TestSpuntaFissaSiSalva`: `POST /api/categorie` con `{id:'casa', nome:'Casa', fissa:true}`; `GET` dà `casa.fissa == true` e `/api/mese` conta come fissa una spesa in casa.
- [x] `TestAnnoCategorieConFissa`: in `/api/anno` le categorie hanno `fissa`.
- [x] Rosso, poi implementare:
  - `GET` restituisce copie con `fissa` risolto;
  - `SalvaCategoria` salva `fissa`, ma per le categorie di sistema sempre `false`;
  - `Anno` raggruppa per `(fissa, categoria)`.
- [x] Verde. Commit.

### Task 3: finestra

**Files:** `pc/web/app.js`, `pc/web/stile.css`

- [x] **Home:**
  - "Già spesi" mostra il totale e due righe con la pastiglia (viola "fisse", arancio "di tutti i giorni");
  - "Ancora da pagare" con la pastiglia viola a righe;
  - la barra nell'ordine variabili, fisse, fisse da pagare, messi da parte, resta;
  - "Dove vanno i soldi" in due gruppi ("Di tutti i giorni", "Spese fisse"), ciascuno con il suo totale e le barre del suo colore.
- [x] **Spese:**
  - pannello "Per categoria" in due gruppi; un clic sul titolo del gruppo filtra il gruppo, un clic su una categoria filtra la coppia (gruppo, categoria);
  - etichetta "fissa" sui movimenti fissi;
  - `eFissa(m)` in app.js, con la stessa regola del C#.
- [x] **Impostazioni:** spunta "fissa" accanto a ogni categoria non di sistema, che salva subito; una frase spiega la regola.
- [x] **Anno:** categorie dell'anno in due gruppi; nel suggerimento del grafico, "di cui fisse".
- [x] Commit.

### Task 4: prova sulla finestra vera
- [x] Copia dei dati, compilazione, `prova2.mjs` aggiornata ai riquadri nuovi più i controlli nuovi:
  - la spesa della Luce pagata finisce tra le fisse;
  - la spunta "fissa" su Spesa alimentare sposta i 12,50 € tra le fisse.
- [x] Fotografie con i dati inventati in chiaro e in scuro.
- [x] Ripristino dei dati con il controllo dell'impronta; test C# e JS. Commit.
