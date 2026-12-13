# Saldi dei conti Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Il riquadro "Nei tuoi conti" nella Home: saldi di partenza, saldi aggiornati dai movimenti, Allinea e Sposta soldi.

**Architecture:** Il saldo è la somma degli effetti dei movimenti dal giorno di partenza del conto (`Saldi.cs`). Saldo di partenza e allineamenti sono movimenti `allineamento` con la differenza, creati da `ApiSaldi.cs`. La finestra (`app.js`) mostra il riquadro e le tre finestre. Il calcolo del mese non cambia: ignora `allineamento` e conta le "Spese non segnate" come spese normali.

**Tech Stack:** C# 5 (csc .NET Framework 4), JavaScript nella pagina dentro l'EXE, MiniTest, node per le prove della finestra.

**Spec:** `docs/superpowers/specs/2026-12-13-saldi-conti-design.md`

## Global Constraints

- C# 5: niente `$""`, `?.`, `nameof`, membri `=>`.
- Importi in centesimi, negativi = soldi che escono dal conto. Le carte hanno saldo negativo = da pagare.
- Conti, in quest'ordine, con nome e tipo: `bper` "Conto BPER" conto; `nexi` "Carta Nexi" carta; `bpercredito` "Carta di credito BPER" carta; `paypal` "PayPal" conto; `satispay` "Satispay" portafoglio; `contanti` "Contanti" portafoglio.
- Categoria di sistema: id `spese-non-segnate`, nome "Spese non segnate".
- Descrizioni dei movimenti creati: "Saldo di partenza", "Allineamento del saldo", "Spese non segnate".
- Testi della finestra: titolo riquadro "Nei tuoi conti"; totale "Soldi tuoi oggi"; pulsanti "Imposta i saldi di partenza", "Sposta soldi", "Allinea", "Imposta"; scelta "Sono spese che non ho segnato" / "È un'altra cosa (un pagamento della carta, soldi spostati…): cambia solo il saldo"; "Il saldo torna già".
- Errori dell'API: 400 "Data non valida", 400 "La data non può essere nel futuro", 400 "Conto non valido", 400 "Scrivi almeno un saldo", 409 "«<nome>» ha già il saldo di partenza: usa Allinea", 400 "La data è prima del saldo di partenza di «<nome>»", 400 "Scegli due conti diversi".
- Mai dati veri nel repository (fixture e test inventati).

## Review Focus

1. **Un movimento corretto o eliminato prima della partenza sposta il saldo.** → Task 1 `TestSaldoIgnoraIMovimentiPrimaDellaPartenza`.
2. **Le "Spese non segnate" sui contanti contano due volte i soldi del prelievo.** → Task 2 `TestAllineaContantiNonContaDueVolte`.
3. **L'addebito della carta sul conto diventa una spesa.** → Task 2 `TestGirocontoNonESpesa` (giroconto: saldi sì, spese del mese no).
4. **Una spesa segnata nello stesso giorno della partenza, dopo, non abbassa il saldo.** → Task 1 `TestSpesaDopoLaPartenzaNelloStessoGiorno` e Task 2 `TestPartenzaTieneContoDelloStessoGiorno`.
5. **I dati veri esistenti non hanno la categoria nuova.** → Task 2 `TestCategoriaSpeseNonSegnateNeiDatiVecchi`.

---

### Task 1: Calcolo dei saldi

**Files:**
- Modify: `pc/logica/Modello.cs` (campo `Movimento.altroConto`; `Elenchi.Tipi` + "allineamento"; `Elenchi.Conti` = bper, nexi, bpercredito, paypal, satispay, contanti)
- Create: `pc/logica/Saldi.cs`
- Create: `pc/test/TestSaldi.cs`
- Modify: `pc/test/TestFixture.cs` (chiave speciale `saldi`), `fixtures/calcolo/LEGGIMI.md`
- Create: `fixtures/calcolo/14-saldi.json`

**Interfaces:**
- Produces:
  - `public class SaldoConto { string conto; string nome; string tipo; bool seguito; long centesimi; string partenza; string ultimoAllineamento; }`
  - `public class RisultatoSaldi { List<SaldoConto> conti; long totale; bool qualcunoSeguito; }`
  - `Saldi.Elenco(Dati d, string giorno) → RisultatoSaldi` (tutti e 6 i conti nell'ordine; `totale` = somma dei seguiti)
  - `Saldi.Saldo(Dati d, string conto, string giorno) → long?` (null = non seguito a quel giorno)
  - `Saldi.Partenza(Dati d, string conto) → string` (data del primo allineamento valido, o null)
  - `Saldi.Effetto(Movimento m, string conto) → long`
  - `Saldi.SommaDelGiorno(Dati d, string conto, string giorno) → long` (effetti dei movimenti validi di quel giorno)
  - `Saldi.Nome(string conto) → string`, `Saldi.Tipo(string conto) → string`

- [ ] **Step 1: Write the failing tests** in `TestSaldi.cs` (dati inventati costruiti in memoria, partenza `2027-01-01`):
  - `TestContoSenzaPartenzaNonESeguito`: nessun allineamento → `Saldo` null, `seguito` false, `totale` 0, `qualcunoSeguito` false.
  - `TestEffettiDiOgniTipo`: allineamento bper +100000, nexi −20000, contanti +5000 al 1/1; spesa bper −1250; entrata bper +3000; stipendio bper +250000; spostamento bper −10000; carico bper→contanti −5000; portafoglio contanti −1200; giroconto bper −20000 con `altroConto` nexi; spesa nexi −4500 → bper 316750, nexi −4500, contanti 8800, totale 321050.
  - `TestSaldoIgnoraIMovimentiPrimaDellaPartenza`: una spesa bper del 2026-12-28 non cambia il saldo del 2027-01-05.
  - `TestSpesaDopoLaPartenzaNelloStessoGiorno`: allineamento 1/1 +100000 e spesa 1/1 −500 → 99500.
  - `TestMovimentiFuturiEliminatiEUnitiNonContano`: data > giorno, `eliminato`, `unitoA` non contano.
  - `TestGirocontoSenzaAltroConto`: giroconto bper −1000 senza `altroConto` cambia solo bper.
  - `TestPartenzaEUltimoAllineamento`: due allineamenti bper (1/1 e 10/1) → `partenza` "2027-01-01", `ultimoAllineamento` "2027-01-10".
- [ ] **Step 2: Run** `cmd //c "pc\\test\\compila-test.cmd"` — Expected: compilazione non riuscita, "Saldi" non trovato.
- [ ] **Step 3: Implement** `Modello.cs` changes and `Saldi.cs` (regole della tabella del progetto, § Regole del calcolo).
- [ ] **Step 4: Fixture** `14-saldi.json` (stessi movimenti di `TestEffettiDiOgniTipo`, `atteso.saldi` = `{ "bper": 316750, "nexi": -4500, "contanti": 8800, "paypal": null }`, più `spese` del mese per mostrare che allineamenti e giroconti non sono spese). `TestFixture.cs`: per la chiave `saldi` confronta `Saldi.Saldo(dati, conto, oggi)` (null = non seguito). Documentare la chiave nel LEGGIMI.
- [ ] **Step 5: Run** test — Expected: `OK: <176+7> test`.
- [ ] **Step 6: Commit** "Saldi dei conti: il calcolo".

### Task 2: API dei saldi

**Files:**
- Create: `pc/logica/ApiSaldi.cs`
- Modify: `pc/logica/Api.cs` (rotte; `SalvaMovimento`: `altroConto`), `pc/logica/Categorie.cs` (sistema), `pc/logica/Archivio.cs` (categorie di sistema mancanti al caricamento), `pc/logica/Sicurezza.cs`
- Create: `pc/test/TestApiSaldi.cs`; Modify: `pc/test/TestSicurezza.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces (HTTP):
  - `GET /api/saldi[?data=AAAA-MM-GG]` → `RisultatoSaldi` a quella data (default oggi).
  - `POST /api/saldi/partenza` `{data, saldi: {<conto>: centesimi}}` → `{creati}`; un movimento `allineamento` "Saldo di partenza" per conto, con `centesimi = valore − SommaDelGiorno` (anche 0).
  - `POST /api/saldi/allinea` `{conto, data, centesimi, spese}` → `{differenza, movimento}`. Conto non seguito: come la partenza di quel conto. Differenza 0: nessun movimento. Negativa con `spese: true`: `spesa` (o `portafoglio` per contanti e satispay, con `portafoglio` = conto) nella categoria `spese-non-segnate`. Altrimenti `allineamento` "Allineamento del saldo".
  - `POST /api/movimenti` con `tipo: giroconto` accetta `altroConto` (in `Elenchi.Conti`, diverso da `conto`); negli altri tipi `altroConto` diventa null.
  - `Sicurezza.RichiedeConferma`: true per ogni POST sotto `/api/saldi/`, e per POST `/api/movimenti` con `tipo` "allineamento".

- [ ] **Step 1: Write the failing tests** (`TestApiSaldi.cs`, archivio temporaneo, adesso 2027-01-05):
  - `TestPartenzaCreaGliAllineamenti` (bper 150000, nexi −30000 → `creati` 2, GET saldi bper 150000, nexi −30000).
  - `TestPartenzaTieneContoDelloStessoGiorno` (spesa bper −2000 il giorno della partenza già presente → saldo = valore scritto).
  - `TestPartenzaDueVolteRifiutata` (409, testo dei Global Constraints) e `TestPartenzaVuotaODataFutura` (400).
  - `TestAllineaConSpeseNonSegnate` (bper calcolato 150000, banca 142000, spese true → movimento spesa −8000 categoria `spese-non-segnate`; `GET /api/mese?m=2027-01` spese +8000; saldo 142000).
  - `TestAllineaContantiNonContaDueVolte` (prelievo 10000 bper→contanti; allinea contanti a 7000 con spese → `portafoglio`; spese del mese restano 10000).
  - `TestAllineaPositivoCambiaSoloIlSaldo` e `TestAllineaSenzaDifferenza` (`differenza` 0, nessun movimento nuovo).
  - `TestAllineaPrimaDellaPartenzaRifiutato` (400).
  - `TestGirocontoNonESpesa` (giroconto bper −30000 `altroConto` nexi: bper −30000, nexi +30000, spese del mese invariate) e `TestGirocontoStessoConto` (400 "Scegli due conti diversi").
  - `TestCategoriaSpeseNonSegnateNeiDatiVecchi` (un `dati.json` senza la categoria, ricaricato → GET categorie la contiene, `sistema` true).
  - In `TestSicurezza.cs`: `TestSaldiChiedonoIlCodice` (partenza e allinea → true; movimenti allineamento → true; giroconto → false).
- [ ] **Step 2: Run** test — Expected: compilazione non riuscita ("ApiSaldi" non trovato).
- [ ] **Step 3: Implement**.
- [ ] **Step 4: Run** test — Expected: tutti OK.
- [ ] **Step 5: Commit** "Saldi dei conti: saldi di partenza, Allinea e giroconti".

### Task 3: La finestra

**Files:**
- Modify: `pc/web/app.js`, `pc/web/stile.css`, `pc/LEGGIMI.md`
- Modify (skill, fuori dal repo): `scripts/prova-finestra.mjs`, `scripts/crea-dati-finti.py`, `references/progetto.md`, `references/prove.md`

**Interfaces:**
- Consumes: Task 2 (HTTP).
- Produces: `riquadroConti(s)` sotto `riquadroRestano` nella Home del mese in corso; finestre `apriPartenza(s)`, `apriAllinea(c)`, `apriSposta(s)`; nella nuova spesa la carta `[['bper','Bancomat BPER'],['bpercredito','Credito BPER'],['nexi','Nexi']]` e il modo `satispay` (`tipo: portafoglio, portafoglio: satispay, conto: satispay`); `CONTI` con `bpercredito: 'Credito BPER'`; `etichettaTipo`: allineamento → "Saldo allineato"; nella modifica di un allineamento importo e data bloccati.

- [ ] **Step 1: Write the failing window checks** in `prova-finestra.mjs`, nuovo blocco 9 (dopo l'8, con `await conferma()` prima delle scritture che chiedono il codice):
  - riquadro "Nei tuoi conti" presente nella Home;
  - se nessun conto è seguito: "Imposta i saldi di partenza" → BPER 1.000, Nexi 200 da pagare, Contanti 50 → righe con 1.000,00 €, −200,00 €, 50,00 € e totale 850,00 €; altrimenti si usano i saldi che ci sono (solo differenze);
  - spesa con la carta "Bancomat BPER" 12,00 → BPER −12,00;
  - Sposta soldi BPER → Nexi 100,00 → BPER −100, Nexi +100, "Già spesi" invariato;
  - Allinea BPER a (saldo − 30,00) con "Sono spese che non ho segnato" → saldo uguale alla cifra scritta e "Già spesi" +30,00;
  - occhio: nel riquadro nessuna cifra;
  - fotografie `17-conti-chiaro`, `17b-allinea`.
- [ ] **Step 2: Run** `esegui-prova.ps1` — Expected: FAIL sul riquadro mancante; impronta uguale True.
- [ ] **Step 3: Implement** il riquadro, le finestre e la nuova spesa; `crea-dati-finti.py` aggiunge i saldi di partenza al primo giorno del mese (bper, nexi, contanti, satispay) e un giroconto bper → nexi.
- [ ] **Step 4: Compile and run** C#, JS, `esegui-prova.ps1` — Expected: tutti i controlli OK, impronta uguale True. Fotografie con i dati inventati in chiaro e in scuro (`mese`).
- [ ] **Step 5: Docs** LEGGIMI (sezione "I saldi dei conti"), skill `progetto.md` (saldi) e `prove.md` (blocco 9, numero di controlli).
- [ ] **Step 6: Commit** "Saldi dei conti: il riquadro Nei tuoi conti nella Home".
