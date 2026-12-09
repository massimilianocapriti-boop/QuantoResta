# Quanto Resta — Piano 1: il programma per il PC

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `QuantoResta.exe` per Windows. Legge le buste paga e calcola "ti restano X €" del mese. Gestisce spese a mano (contanti e carta provvisoria), categorie che imparano, rate e contratti, la vista Anno e la copia di sicurezza giornaliera. Nessuna importazione bancaria e nessun iPhone: arrivano nei piani 2–4.

**Architecture:** La logica sta in `pc/logica/`, classi C# 5 senza interfaccia grafica, testate da un eseguibile di test. Il programma (`pc/app/`) ha l'icona vicino all'orologio, un mini server HTTP solo su `127.0.0.1` e una finestra Edge `--app`, con lo stesso schema del programma Calendario ferie (`CalendarioFerie\sorgente\Program.cs`). L'interfaccia (`pc/web/`) è HTML/JS e parla con `/api/*`. Il calcolo del mese è verificato anche da casi JSON comuni (`fixtures/calcolo/`), che il piano 3 farà girare in Swift.

**Tech Stack:** C# 5 con `csc.exe` di .NET Framework 4 (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), `System.Web.Extensions` (JavaScriptSerializer), WinForms (NotifyIcon), Edge `--app`, Node 26 solo per i test di `formato.js`, `pdftotext` di Git.

**Spec:** `docs/superpowers/specs/2026-12-08-quanto-resta-design.md`

## Global Constraints

- Tutto ciò che vede l'utente è in **italiano**: interfaccia, messaggi d'errore, notifiche.
- **C# 5 soltanto**, perché `csc` di .NET Framework 4 non conosce le versioni successive. Quindi niente `$"..."`, `?.`, `nameof`, membri `=>`, inizializzatori di proprietà automatiche, `out var`, tuple. Niente pacchetti NuGet e nessun SDK da installare.
- Importi sempre in **centesimi interi (`long`)**. Nei movimenti il segno è negativo per i soldi che escono e positivo per quelli che entrano.
- Date sempre come stringhe `"AAAA-MM-GG"`, mesi come `"AAAA-MM"`. `modificato` è in millisecondi UTC.
- Dati: `%LOCALAPPDATA%\QuantoResta\dati.json` con copia `dati.json.bak`. **Mai** sovrascrivere un file che non si riesce a leggere.
- Il server ascolta **solo su `127.0.0.1:47816`**, la porta dopo quella del calendario ferie (47815). Accetta solo richieste con Host `127.0.0.1:47816` o `localhost:47816`.
- Nei valori mostrati nell'HTML il testo va sempre messo con `textContent` o con l'escape di `& < > " '`.
- **Nel repository mai dati veri.** Niente buste paga, IBAN, percorsi `C:\Users\…` o email; i casi di prova sono inventati.
- Identità git del repository: `massimilianocapriti-boop <357575397+massimilianocapriti-boop@users.noreply.github.com>`. Ogni commit finisce con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- I file `.cmd` vanno lanciati da **PowerShell**: da Git Bash non partono.

## Review Focus

1. **Scadenza il 31 nei mesi corti**: una rata con inizio il 31/01 scade il 28/02 (29 negli anni bisestili), poi il 31/03. Test in Task 3.
2. **Busta con valuta il 31/12** che va a gennaio dell'anno dopo, e valuta esattamente il 25 che va al mese dopo. Test in Task 5.
3. **`dati.json` rovinato** (corrente saltata durante il salvataggio): si riparte dal `.bak`; se anche quello è rovinato, il programma si ferma e lo dice, senza mai ripartire vuoto. Test in Task 1.
4. **PDF della busta non ancora scaricato da OneDrive, o `pdftotext` che manca**: si salta senza bloccarsi e si riprova al giro dopo. Test in Task 5.
5. **Importi scritti all'italiana**: `12,50`, `1.234,56`, `12.5`, ` 7 `. Vanno capiti, e un testo non valido va rifiutato senza salvare. Test in Task 8.

## Struttura dei file

```
QuantoResta/
  .gitignore                      pc/bin/  pc/test/bin/  *.tmp  /file-prova/
  fixtures/calcolo/NN-nome.json   casi comuni del calcolo del mese (C# ora, Swift nel piano 3)
  pc/
    compila.cmd                   compila l'EXE in pc\bin\aggiornamento\ e lo copia in pc\bin\ se è chiuso
    logica/                       niente WinForms: tutto testabile
      Modello.cs                  tipi salvati (Record, Movimento, Categoria, Regola, Ricorrente, Impostazioni, Dati)
      Json.cs                     JavaScriptSerializer configurato, liste null → vuote
      Giorni.cs                   date e mesi
      Archivio.cs                 carica/salva dati.json, .bak, seq, lapidi
      Categorie.cs                categorie iniziali, normalizzazione, regole, apprendimento
      Ricorrenti.cs               scadenze, pagate, riconoscimento, suggerimenti
      Portafogli.cs               contanti e Satispay "da dividere" (FIFO)
      Calcolo.cs                  voci di spesa, mese, anno, confronto categorie
      BustePaga.cs                lettura busta, mese assegnato, scansione cartella
      Backup.cs                   copia giornaliera con rotazione
      Api.cs                      instradamento /api/* puro: (metodo, percorso, corpo) → (codice, json)
    app/
      Program.cs                  istanza unica, avvio automatico, timer 10 minuti
      Server.cs                   HTTP su 127.0.0.1:47816, file web incorporati, /api → Api
      Vassoio.cs                  icona vicino all'orologio: Apri, Esci
      Aggiornamento.cs            "Aggiorna ora", copiato da CalendarioFerie
      Versione.cs                 generato da compila.cmd
      icona.ico
    web/
      pagina.html  stile.css  formato.js  app.js
    test/
      compila-test.cmd            compila logica\*.cs + test\*.cs in test\bin\Test.exe e lo esegue
      MiniTest.cs  Esegui.cs  Test*.cs
      js/formato.test.js
```

---

### Task 1: Repository, modello dei dati e archivio

**Files:**
- Create: `.gitignore`, `pc/logica/Modello.cs`, `pc/logica/Json.cs`, `pc/logica/Giorni.cs`, `pc/logica/Archivio.cs`
- Create: `pc/test/MiniTest.cs`, `pc/test/Esegui.cs`, `pc/test/compila-test.cmd`, `pc/test/TestArchivio.cs`, `pc/test/TestGiorni.cs`

**Interfaces:**
- Produces (in `Modello.cs`, namespace `QuantoResta`; tutte proprietà `{ get; set; }` con nomi JSON identici):
  - `class Record { string id; long modificato; string dispositivo; bool eliminato; long seq; }`
  - `class Movimento : Record { string data; long centesimi; string descrizione; string esercente; string categoria; string conto; string tipo; string portafoglio; string meseAssegnato; string fonte; string chiave; bool provvisorio; string unitoA; string ricorrente; string scadenza; string nota; }`
    - `tipo` ∈ `spesa | entrata | stipendio | giroconto | spostamento | carico | portafoglio`
    - `conto` ∈ `bper | nexi | paypal | satispay | contanti`
    - `portafoglio` ∈ `contanti | satispay`, solo per `carico` e `portafoglio`
    - `fonte` ∈ `manuale | busta | bper | nexi | paypal | satispay`
  - `class Categoria : Record { string nome; int ordine; bool sistema; }`
  - `class Regola : Record { string testo; string categoria; }`
  - `class Ricorrente : Record { string nome; string categoria; long centesimi; bool variabile; int frequenzaMesi; string inizio; string fine; int rate; string testo; string conto; int tolleranzaPercento; }`
    - `centesimi` > 0 è l'importo previsto; `rate` = 0 vuol dire senza limite
  - `class Impostazioni : Record { string quotaTipo; long quotaCentesimi; int quotaPercento; string cartellaBuste; bool backup; }`
    - `quotaTipo` ∈ `euro | percento`; `id` è sempre `"impostazioni"`
  - `class Dati { int versione; string dispositivo; long seq; List<Movimento> movimenti; List<Categoria> categorie; List<Regola> regole; List<Ricorrente> ricorrenti; Impostazioni impostazioni; }`
- Produces (`Giorni.cs`, `static class Giorni`):
  - `DateTime Leggi(string aaaaMmGg)` (lancia `FormatException`)
  - `string Data(DateTime d)`
  - `string Mese(string data)`
  - `string MeseDopo(string mese, int n)` (n può essere negativo)
  - `int GiorniNelMese(string mese)`
  - `string AggiungiMesi(string data, int n)`: il giorno viene ridotto alla fine del mese
  - `bool DataValida(string s)`
- Produces (`Json.cs`, `static class Json`): `string Scrivi(object o)`, `T Leggi<T>(string s)`. `MaxJsonLength = int.MaxValue`.
- Produces (`Archivio.cs`):
  - `class ArchivioIllegibile : Exception`
  - `class Archivio`, con:
    - `Archivio(string percorsoFile)`
    - `Dati Dati { get; }`
    - `void Carica()`
    - `void Salva(Record r, long adessoMs)`: aggiunge o sostituisce nella lista giusta per tipo, mette `modificato` e `dispositivo`, fa `seq = ++Dati.seq`, scrive su disco
    - `void Elimina(string collezione, string id, long adessoMs)`: lapide, `collezione` ∈ `movimenti | categorie | regole | ricorrenti`
    - `void Ripristina(string collezione, string id, long adessoMs)`
    - `string JsonCompleto()`
  - `Carica` su file mancante crea `Dati` con `versione = 1`, `dispositivo = "pc-" + Guid`, le categorie e le regole di `Categorie.Iniziali()` / `Categorie.RegoleIniziali()` (Task 2: fino ad allora liste vuote) e `Impostazioni { id="impostazioni", quotaTipo="euro", backup=true, cartellaBuste=%OneDrive%\Documenti\Buste paga }`.

- [ ] **Step 1: Prepara il repository.** In `%USERPROFILE%\QuantoResta`, cioè la cartella che contiene `docs/`: `git init -b main`, identità git del repository (Global Constraints), `.gitignore` come nella struttura.

- [ ] **Step 2: Scrivi la mini-libreria di test.**
  - `MiniTest.cs`: `static class T` con `Uguale(object atteso, object reale, string cosa)`, `Vero(bool c, string cosa)` e `Lancia<E>(Action a, string cosa)`.
  - `Esegui.cs`: con la riflessione trova i metodi `public static void Test*()` delle classi il cui nome finisce in `Test` e li esegue. Stampa `OK: N test` oppure `FALLITO: Classe.Metodo — messaggio` per ognuno. Esce con 1 se qualcosa fallisce.
  - `compila-test.cmd` compila `..\logica\*.cs` e `*.cs` (con `/r:System.Web.Extensions.dll`) in `bin\Test.exe`, poi lo esegue passando come primo argomento il percorso di `..\..\fixtures\calcolo`.

- [ ] **Step 3: Scrivi i test che falliscono.**
  - `TestGiorni`:
    - `AggiungiMesi("2027-01-31", 1) == "2027-02-28"`
    - `AggiungiMesi("2028-01-31", 1) == "2028-02-29"`
    - `AggiungiMesi("2027-01-31", 2) == "2027-03-31"`
    - `MeseDopo("2026-12", 1) == "2027-01"`
    - `MeseDopo("2027-01", -1) == "2026-12"`
    - `GiorniNelMese("2026-12") == 31`
    - `DataValida("2026-02-30") == false`
  - `TestArchivio` (cartella temporanea nuova per ogni test):
    - `TestFileMancanteCreaDatiNuovi`: `versione == 1`, `dispositivo` inizia con `"pc-"`, `impostazioni.id == "impostazioni"`
    - `TestSalvaERicarica`: un movimento salvato si ritrova uguale dopo un nuovo `Carica()`
    - `TestSeqCresce`: due salvataggi danno seq 1 e 2, e `Dati.seq == 2`
    - `TestEliminaLasciaLapide`: dopo `Elimina` il record c'è ancora con `eliminato == true` e seq nuovo
    - `TestBakDopoSecondoSalvataggio`: dopo 2 salvataggi esiste `dati.json.bak`
    - `TestFileRovinatoUsaBak`: si scrive spazzatura in `dati.json`; `Carica()` legge il `.bak` e `dati.json` resta com'era
    - `TestEntrambiRovinatiLancia`: `Lancia<ArchivioIllegibile>`; nessuno dei due file viene modificato

- [ ] **Step 4: Esegui i test e verifica che falliscano.** Da PowerShell: `& .\pc\test\compila-test.cmd`. Atteso: errore di compilazione, perché i tipi non esistono ancora.

- [ ] **Step 5: Implementa** `Modello.cs`, `Json.cs`, `Giorni.cs`, `Archivio.cs` con le firme sopra.
  - Scrittura atomica: si scrive in `dati.json.tmp`, poi `File.Replace(tmp, dati.json, dati.json.bak)`. Se `dati.json` non esiste ancora, `File.Move`.
  - Dopo la lettura le liste `null` diventano vuote.

- [ ] **Step 6: Esegui i test.** Atteso: `OK: N test`, nessun `FALLITO`.

- [ ] **Step 7: Commit.** `git add -A && git commit -m "Programma PC: modello dei dati e archivio"`

---

### Task 2: Categorie e regole che imparano

**Files:**
- Create: `pc/logica/Categorie.cs`, `pc/test/TestCategorie.cs`
- Modify: `pc/logica/Archivio.cs`, perché `Carica` su file mancante usi le categorie e le regole iniziali

**Interfaces:**
- Consumes: `Categoria`, `Regola`, `Movimento`.
- Produces (`static class Categorie`):
  - `List<Categoria> Iniziali()`: id fissi, in quest'ordine:
    - `spesa-alimentare` Spesa alimentare
    - `ristoranti` Ristoranti e bar
    - `bollette` Bollette
    - `casa` Casa
    - `auto` Auto e carburante
    - `trasporti` Trasporti
    - `salute` Salute
    - `abbigliamento` Abbigliamento
    - `tecnologia` Tecnologia
    - `abbonamenti` Abbonamenti
    - `svago` Svago e viaggi
    - `regali` Regali
    - `tasse` Tasse e commissioni
    - `altro` Altro

    Poi quelle di sistema (`sistema = true`): `senza-categoria` Da sistemare, `contanti-da-dividere` Contanti (da dividere), `satispay-da-dividere` Satispay (da dividere).
  - `List<Regola> RegoleIniziali()`: almeno 30 regole per i negozi italiani più comuni (supermercati, carburanti, luce, gas, telefono, streaming, farmacia, fast food, treni, autostrade). La scelta dei testi spetta a chi costruisce.
  - `string Normalizza(string descrizione)`:
    - maiuscolo, senza accenti;
    - i caratteri che non sono lettere, cifre, `*` o spazio diventano spazio;
    - si tolgono le parole fatte solo di cifre e le parole `PAGAMENTO POS PAG ACQUISTO CARTA OPERAZIONE ADDEBITO SDD PRESSO`;
    - spazi compressi e tolti agli estremi.
  - `string Suggerisci(string descrizione, List<Regola> regole)`: restituisce l'id della categoria della regola non eliminata il cui `testo` normalizzato è contenuto nella descrizione normalizzata. Se sono più d'una vince il testo più lungo; se nessuna, `null`.
  - `Regola Impara(string testo, string categoriaId, List<Regola> regole)`: restituisce la regola da salvare. È quella esistente con lo stesso testo normalizzato, aggiornata, oppure una nuova con id nuovo. Il chiamante la salva.

- [ ] **Step 1: Scrivi i test che falliscono** (`TestCategorie`):
  - `Normalizza("PAGAMENTO POS 05/12 ESSELUNGA SPA MILANO carta 1234")` == `"ESSELUNGA SPA MILANO"`
  - `Normalizza("Caffè   Città")` == `"CAFFE CITTA"`
  - `Suggerisci("PAG. POS ESSELUNGA 123", RegoleIniziali())` == `"spesa-alimentare"`
  - due regole `"AMAZON"`→`altro` e `"AMAZON PRIME"`→`abbonamenti`: `Suggerisci("AMAZON PRIME*AB12")` == `"abbonamenti"`
  - `Suggerisci("NEGOZIO SCONOSCIUTO", RegoleIniziali())` == `null`
  - `Impara("Bar Sport", "ristoranti", regole)` due volte restituisce la stessa regola (stesso id)
  - `Iniziali()` contiene 17 categorie e 3 hanno `sistema == true`
  - una regola eliminata (`eliminato = true`) non viene usata
- [ ] **Step 2: Esegui i test e verifica che falliscano.** `& .\pc\test\compila-test.cmd`. Atteso: errore di compilazione su `Categorie`.
- [ ] **Step 3: Implementa** `Categorie.cs` e collegalo ad `Archivio.Carica`. Per togliere gli accenti: `Normalize(NormalizationForm.FormD)` e poi si scartano i caratteri `NonSpacingMark`.
- [ ] **Step 4: Esegui i test.** Atteso: `OK: N test`, nessun `FALLITO`.
- [ ] **Step 5: Commit.** `git commit -am "Programma PC: categorie e regole"` (più `git add` dei file nuovi)

---

### Task 3: Rate e contratti

**Files:**
- Create: `pc/logica/Ricorrenti.cs`, `pc/test/TestRicorrenti.cs`

**Interfaces:**
- Consumes: `Ricorrente`, `Movimento`, `Dati`, `Giorni`, `Categorie.Normalizza`.
- Produces (`static class Ricorrenti`, più `class Abbinamento { string ricorrente; string scadenza; }`):
  - `List<string> Scadenze(Ricorrente r, string mese)`:
    - le date sono `AggiungiMesi(r.inizio, k * r.frequenzaMesi)` per k = 0, 1, …;
    - si ferma quando `r.rate > 0 && k >= r.rate` oppure quando la data supera `r.fine`;
    - restituisce solo le date del mese.
  - `bool Pagata(Ricorrente r, string scadenza, List<Movimento> movimenti)`: c'è un movimento non eliminato, senza `unitoA`, con `ricorrente == r.id` e `scadenza == scadenza`.
  - `long ImportoPrevisto(Ricorrente r, List<Movimento> movimenti)`: se `variabile` e c'è almeno un pagamento collegato, la media arrotondata dei valori assoluti degli ultimi 3 pagamenti per data; altrimenti `r.centesimi`.
  - `Abbinamento Riconosci(Movimento m, Dati d)`. Vale solo per `tipo == "spesa"`, `centesimi < 0`, `ricorrente == null`. Una ricorrente candidata deve avere:
    - `testo` non vuoto, contenuto nella descrizione normalizzata;
    - `conto` vuoto oppure uguale a quello del movimento;
    - `|abs(m.centesimi) − previsto| ≤ previsto × tolleranzaPercento / 100`;
    - una scadenza non pagata a ±10 giorni da `m.data`.

    Vince la scadenza più vicina; a parità, la più vecchia. Se non c'è niente, `null`.
  - `string ProssimaScadenza(Ricorrente r, List<Movimento> movimenti, string oggi)`: la prima scadenza non pagata con data ≥ `oggi` meno 10 giorni. `null` se il ricorrente è finito.
  - `List<Ricorrente> Suggerimenti(Dati d)`. Le spese non collegate e non unite si raggruppano per `Categorie.Normalizza(descrizione)`. Un gruppo diventa un suggerimento se:
    - ha almeno 3 movimenti;
    - tutti gli intervalli tra date consecutive sono tra 25 e 35 giorni;
    - nessun ricorrente esistente ha un `testo` contenuto nel nome del gruppo.

    Il suggerimento (non salvato) ha `frequenzaMesi = 1`, `inizio` uguale all'ultima data, `centesimi` uguale all'ultimo importo assoluto, `testo` e `nome` uguali al nome del gruppo, `tolleranzaPercento = 20`, `variabile = true`.

- [ ] **Step 1: Scrivi i test che falliscono** (`TestRicorrenti`):
  - inizio `2027-01-31`, mensile: `Scadenze(r,"2027-02") == ["2027-02-28"]`, `Scadenze(r,"2027-03") == ["2027-03-31"]`
  - bimestrale, inizio `2026-11-15`: `Scadenze(r,"2026-12")` vuota, `Scadenze(r,"2027-01") == ["2027-01-15"]`
  - `rate = 3`, inizio `2026-12-05` (rate di dicembre, gennaio e febbraio): `Scadenze(r,"2027-02") == ["2027-02-05"]`, `Scadenze(r,"2027-03")` vuota
  - `ImportoPrevisto` variabile con pagamenti −9000, −11000, −10000, −30000 (dal più vecchio al più recente): le ultime 3 danno `17000`
  - `Riconosci`: luce, `testo` "ENEL", previsto 10000, tolleranza 20, scadenza `2026-12-20`. Un movimento "SDD ENEL ENERGIA" −11500 del `2026-12-18` dà l'abbinamento `{luce, 2026-12-20}`. Lo stesso con −13000 dà `null`, perché è fuori tolleranza
  - `Riconosci` non abbina una scadenza già pagata
  - `Suggerimenti`: "NETFLIX" il 03/09, 03/10, 04/11 crea un suggerimento; il 03/09, 20/09, 03/10 no
- [ ] **Step 2: Esegui i test e verifica che falliscano.** Atteso: errore di compilazione su `Ricorrenti`.
- [ ] **Step 3: Implementa** `Ricorrenti.cs`.
- [ ] **Step 4: Esegui i test.** Atteso: tutti OK.
- [ ] **Step 5: Commit.** `"Programma PC: rate e contratti"`

---

### Task 4: Calcolo del mese, contanti e confronto per categoria

**Files:**
- Create: `pc/logica/Portafogli.cs`, `pc/logica/Calcolo.cs`, `pc/test/TestCalcolo.cs`, `pc/test/TestFixture.cs`
- Create: `fixtures/calcolo/01-base.json` … `fixtures/calcolo/10-mese-passato.json`, più `fixtures/calcolo/LEGGIMI.md`, che descrive il formato

**Interfaces:**
- Consumes: Task 1–3.
- Produces:
  - `class VoceSpesa { string data; string categoria; long importo; bool inTotale; bool inCategorie; }`: `importo` > 0 è uscita, < 0 è rimborso.
  - `static class Portafogli { List<VoceSpesa> Voci(List<Movimento> movimenti, string portafoglio); }`
  - `static class Calcolo`, con:
    - `List<VoceSpesa> VociSpesa(Dati d)`
    - `RisultatoMese Mese(Dati d, string mese, string oggi)`
    - `List<RiepilogoMese> Anno(Dati d, int anno, string oggi)`
  - `class RisultatoMese` con questi campi:
    - `mese, oggi`
    - `entrate`, `entrateStimate` (bool)
    - `quota, spostati, rientrati, messiDaParte, spese, daPagare`
    - `daPagareVoci` (List<VoceDaPagare>)
    - `tiRestano`, `giorniRimasti` (int), `alGiorno`
    - `speseImportateFino` (string, `null` in questo piano), `importazioneVecchia` (bool, `false` in questo piano)
    - `categorie` (List<VoceCategoria>)
  - `class VoceDaPagare { string ricorrente; string nome; string scadenza; long centesimi; bool inRitardo; }`
  - `class VoceCategoria { string categoria; string nome; long speso; long? solito; int? variazionePercento; bool evidenzia; }`
  - `class RiepilogoMese { string mese; long entrate; long spese; long quota; long messiDaParte; long risparmioVero; }`

**Regole** (dalla spec §9.1–9.2, valori esatti):
- Movimenti validi: non eliminati e con `unitoA == null`.
- `VociSpesa`:
  - **spesa**: una voce con `importo = −centesimi`, categoria del movimento o `senza-categoria`, `inTotale` e `inCategorie` veri.
  - **carico** e **portafoglio**: le voci le produce `Portafogli.Voci`.
  - Gli altri tipi non producono voci.
- `Portafogli.Voci(mov, p)`: i carichi (`tipo carico`, `portafoglio p`) e gli acquisti (`tipo portafoglio`, `portafoglio p`) si scorrono in ordine di data. Gli acquisti consumano i carichi residui dal più vecchio:
  ```
  per ogni carico c: voce {c.data, categoria "<p>-da-dividere", importo = −c.centesimi, inTotale=true,  inCategorie=false}
  per ogni acquisto a: voce {a.data, a.categoria,            importo = −a.centesimi, inTotale=false, inCategorie=true}
                       consuma min(importo, residui) dai carichi più vecchi; extra = importo − consumato
                       se extra > 0: voce {a.data, a.categoria, importo = extra, inTotale=true, inCategorie=false}
  per ogni carico c con residuo r > 0 alla fine: voce {c.data, "<p>-da-dividere", importo = r, inTotale=false, inCategorie=true}
  ```
- `entrate(M)` = Σ `stipendio` con `meseAssegnato == M` + Σ `entrata` con data in M.
  - Se non c'è nessuno `stipendio` assegnato a M: si usa Σ `stipendio` con `meseAssegnato == M−1` e `chiave` che non contiene `"tredicesima"` (maiuscole e minuscole uguali), più le `entrata` di M, e `entrateStimate = true`.
- `quota`: in euro è `quotaCentesimi`; in percento è `entrate × quotaPercento / 100`, arrotondato per difetto.
- `spostati` = Σ −centesimi degli `spostamento` negativi in M; `rientrati` = Σ centesimi degli `spostamento` positivi in M.
- `messiDaParte = max(quota, spostati) − rientrati`.
- `spese` = Σ importo delle voci `inTotale` con data in M.
- `daPagare` = Σ `ImportoPrevisto` delle scadenze in M non pagate di ricorrenti non eliminati; `inRitardo = scadenza < oggi`.
- `tiRestano = entrate − messiDaParte − spese − daPagare`.
- `giorniRimasti`:
  - M è il mese di `oggi`: giorni da `oggi` alla fine del mese, oggi compreso;
  - M è passato: 0;
  - M è futuro: tutti i giorni del mese.
- `alGiorno` = `tiRestano / giorniRimasti` arrotondato per difetto verso −∞; 0 se `giorniRimasti == 0`.
- Confronto (§9.2):
  - `g` = giorno di `oggi` se M è il mese corrente, altrimenti l'ultimo giorno di M.
  - `speso` = Σ voci `inCategorie` della categoria con data in M e giorno ≤ g.
  - Mesi di storia: i 6 mesi prima di M che hanno almeno una voce di spesa. Se sono meno di 2, `solito = null`.
  - Altrimenti `solito` = media arrotondata, su quei mesi, delle voci della categoria con giorno ≤ min(g, giorni di quel mese).
  - `variazionePercento` = `round((speso − solito) × 100 / solito)` se `solito > 0`.
  - `evidenzia` = `|speso − solito| ≥ 2000` e `|variazionePercento| ≥ 25`.
  - Si mostrano le categorie con `speso > 0` o `solito > 0`, ordinate per `speso` decrescente.
- `Anno`: per ognuno dei 12 mesi:
  - `entrate`, `spese`, `quota`, `messiDaParte` come sopra;
  - `risparmioVero = entrate − spese`.

- [ ] **Step 1: Scrivi i casi comuni.** Formato: `{ "nome", "oggi", "mese", "dati": {movimenti, categorie, regole, ricorrenti, impostazioni}, "atteso": {…solo i campi da controllare…} }`. Valori:
  - `01-base` (oggi `2026-12-08`, M `2026-12`):
    - stipendio 260000 con `meseAssegnato 2026-12`;
    - quota euro 40000;
    - spese 121000;
    - luce prevista 38000, scadenza `2026-12-20`, non pagata.

    → `tiRestano 61000`, `giorniRimasti 24`, `alGiorno 2541`
  - `02-spostati`: quota 40000, spostamenti −50000 e +10000 → `spostati 50000`, `rientrati 10000`, `messiDaParte 40000`
  - `03-percento`: entrate 260000, quota 10% → `quota 26000`
  - `04-contanti`:
    - prelievo (carico contanti) −10000 il `2026-11-20`;
    - acquisto contanti spesa-alimentare −6000 il `2026-12-03`;
    - acquisto −7000 il `2026-12-05`.

    → per M `2026-12`: `spese 3000`, categoria spesa-alimentare `speso 13000`. Per M `2026-11`: `spese 10000`, e `contanti-da-dividere` non compare tra le categorie, perché il prelievo è stato tutto assegnato.
  - `05-stima`: nessuno stipendio per `2026-12`. Per `2026-11` uno stipendio 255000 (chiave `2026-10 Ottobre.pdf`) e la tredicesima 198700 (chiave `… - tredicesima.pdf`) → `entrate 255000`, `entrateStimate true`
  - `06-rimborso`: spesa −5000 e +2000 in `abbigliamento` → `spese 3000`, abbigliamento `speso 3000`
  - `07-confronto`:
    - oggi `2026-12-10`;
    - nei 6 mesi prima, `ristoranti` 10000 ogni mese entro il giorno 10, più 5000 dopo il 20;
    - questo mese 18000 entro il 10.

    → `solito 10000`, `variazionePercento 80`, `evidenzia true`
  - `08-pagato`: luce con un movimento collegato (`ricorrente`, `scadenza 2026-12-20`) → `daPagare 0`
  - `09-ultimo-giorno`: oggi `2026-12-31`, `tiRestano −4500` → `giorniRimasti 1`, `alGiorno −4500`
  - `10-mese-passato`: M `2026-11`, oggi `2026-12-08` → `giorniRimasti 0`, `alGiorno 0`
- [ ] **Step 2: Scrivi i test che falliscono.**
  - `TestFixture.TestTuttiICasi`: legge ogni `*.json` della cartella passata a `Test.exe` e confronta solo i campi di `atteso`. Per `categorie` si confronta per id categoria.
  - `TestCalcolo`: un test per ogni regola non coperta dai casi:
    - movimento con `unitoA` escluso;
    - movimento eliminato escluso;
    - ricorrente eliminato escluso da `daPagare`;
    - categorie con meno di 2 mesi di storia → `solito null`.
- [ ] **Step 3: Esegui i test e verifica che falliscano.** Atteso: errore di compilazione su `Calcolo`.
- [ ] **Step 4: Implementa** `Portafogli.cs` e `Calcolo.cs`.
- [ ] **Step 5: Esegui i test.** Atteso: tutti OK, compresi i 10 casi.
- [ ] **Step 6: Commit.** `"Programma PC: calcolo del mese e casi comuni"`

---

### Task 5: Buste paga

**Files:**
- Create: `pc/logica/BustePaga.cs`, `pc/test/TestBustePaga.cs`, `pc/test/dati/busta-finta.txt` (testo inventato nello stesso schema di `pdftotext -table`)

**Interfaces:**
- Consumes: `Archivio`, `Movimento`, `Giorni`.
- Produces:
  - `class Busta { long centesimi; string valuta; }`
  - `static class BustePaga`, con:
    - `Busta Leggi(string testo)`
    - `string MeseAssegnato(string valuta)`
    - `List<string> FileDaLeggere(string cartella)`
    - `string Pdftotext(string percorsoPdf)`
    - `int Aggiorna(Archivio a, string cartella, long adessoMs, Func<string, string> leggiPdf)`
- Regole:
  - `Leggi`: per ogni riga che contiene `Netto a pagare`, cerca nelle 3 righe dopo la prima riga con un importo `\d{1,3}(\.\d{3})*,\d{2}` e prende l'ultimo importo della riga. Poi cerca nelle 5 righe dopo `Valuta\s+(\d{2})-(\d{2})-(\d{4})`. Usa la prima occorrenza che ha sia l'importo sia la valuta. Nelle buste vere la prima pagina ha "Netto a pagare" senza importo.
  - `MeseAssegnato`: se il giorno della valuta è ≥ 25, il mese dopo; altrimenti lo stesso mese.
  - `FileDaLeggere`: i file `<cartella>\<4 cifre>\*.pdf` il cui nome inizia con `\d{4}-\d{2} ` e non con `CUD`.
  - `Pdftotext`:
    - prova `C:\Program Files\Git\ucrt64\bin\pdftotext.exe`, poi `…\mingw64\bin\pdftotext.exe`, poi `pdftotext` nel PATH;
    - lo esegue con `-table "<pdf>" -`;
    - restituisce `null` se l'eseguibile non c'è, se esce con un codice diverso da 0, oppure se il file ha l'attributo `0x400000` (RECALL_ON_DATA_ACCESS, cioè non ancora scaricato da OneDrive).
  - `Aggiorna`: per ogni file, se `leggiPdf` dà testo e `Leggi` trova la busta, salva un movimento con:
    - `id = "busta-" + nome senza .pdf`, con gli spazi sostituiti da `-`;
    - `tipo "stipendio"`, `fonte "busta"`, `conto "bper"`;
    - `data = valuta`, `meseAssegnato`, `centesimi`;
    - `chiave` = nome del file;
    - `descrizione = "Busta paga " + resto del nome + " " + anno`.

    Salva solo se non esiste già o se l'importo o la valuta sono cambiati. Restituisce quanti movimenti ha salvato.

- [ ] **Step 1: Scrivi i test che falliscono:**
  - `Leggi(busta-finta.txt)` → `centesimi 246800`, `valuta "2026-11-27"`. Il file finto ha due blocchi "Netto a pagare": il primo senza importo, il secondo con `IBAN-FINTO  BANCA FINTA  2.468,00` e `Valuta  27-11-2026`.
  - `MeseAssegnato("2026-11-30") == "2026-12"`
  - `MeseAssegnato("2026-12-31") == "2027-01"`
  - `MeseAssegnato("2026-12-25") == "2027-01"`
  - `MeseAssegnato("2025-12-18") == "2025-12"`
  - `FileDaLeggere` su una cartella temporanea con `2026\2026-11 Novembre.pdf`, `2025\CUD 2026 (redditi 2025).pdf` e `2026\appunti.pdf` restituisce solo il primo.
  - `Aggiorna` con un `leggiPdf` finto:
    - prima esecuzione: 1;
    - seconda: 0;
    - con un importo diverso: 1, e il movimento viene aggiornato, non duplicato.
  - `Aggiorna` con `leggiPdf` che dà `null` restituisce 0 e non lancia eccezioni.
- [ ] **Step 2: Esegui i test e verifica che falliscano.**
- [ ] **Step 3: Implementa** `BustePaga.cs`.
- [ ] **Step 4: Esegui i test.** Atteso: tutti OK.
- [ ] **Step 5: Prova sulle buste vere, senza salvare niente nel repository.** Da PowerShell, scrivi un piccolo script nella cartella scratchpad che chiama `BustePaga.Leggi(BustePaga.Pdftotext(...))` sulle buste di set–nov 2026 e sulla tredicesima 2025. Atteso:

  Atteso: per ogni busta il netto e la valuta che si leggono sul PDF (i valori veri non si scrivono nel repository).
- [ ] **Step 6: Commit.** `"Programma PC: lettura delle buste paga"`

---

### Task 6: API

**Files:**
- Create: `pc/logica/Api.cs`, `pc/logica/Backup.cs`, `pc/test/TestApi.cs`, `pc/test/TestBackup.cs`

**Interfaces:**
- Consumes: Task 1–5.
- Produces:
  - `class Risposta { int codice; string json; }`
  - `static class Api { Risposta Gestisci(Archivio a, string metodo, string percorso, string corpo, DateTime adesso); }`
  - `static class Backup { bool Esegui(string json, string cartella, DateTime oggi, int tieni); }`: scrive `AAAA-MM-GG.json` solo se manca, poi cancella i più vecchi oltre `tieni`. Restituisce `true` se ha scritto.
- Percorsi (la data di oggi è `adesso`; gli errori sono JSON `{"errore":"…in italiano…"}`):

  | Metodo e percorso | Risultato |
  |---|---|
  | `GET /api/mese?m=AAAA-MM` | `RisultatoMese` |
  | `GET /api/anno?a=AAAA` | `List<RiepilogoMese>` più `categorie`, cioè il totale dell'anno per categoria |
  | `GET /api/movimenti?m=AAAA-MM` | movimenti validi del mese, dal più recente |
  | `GET /api/movimenti?q=testo` | tutti i movimenti validi con `Normalizza(q)` contenuto in `Normalizza(descrizione + " " + nota)`, al massimo 200 |
  | `GET /api/da-sistemare` | spese valide con `categoria == null` |
  | `POST /api/movimenti` | vedi sotto |
  | `DELETE /api/movimenti/{id}` | lapide |
  | `POST /api/movimenti/{id}/ripristina` | toglie la lapide |
  | `GET/POST /api/categorie`, `DELETE /api/categorie/{id}` | vedi sotto |
  | `GET/POST /api/regole`, `DELETE /api/regole/{id}` | |
  | `GET /api/ricorrenti` | ognuno con in più `prossimaScadenza` e `importoPrevisto` |
  | `POST /api/ricorrenti`, `DELETE /api/ricorrenti/{id}` | |
  | `GET /api/ricorrenti/suggerimenti` | |
  | `GET/POST /api/impostazioni` | |

  `POST /api/movimenti`:
  - Il corpo è un `Movimento` con il campo facoltativo `imparaRegola`.
  - Se `id` è vuoto se ne crea uno nuovo.
  - Si rifiuta con 400 se: data non valida; `centesimi == 0`; `tipo`, `conto` o `portafoglio` fuori dagli elenchi del Task 1.
  - Se `categoria` è null si usa `Suggerisci`.
  - Se è una spesa senza `ricorrente` si usa `Riconosci`.
  - Se c'è `imparaRegola`, si salva anche `Impara(imparaRegola, categoria)`.
  - Restituisce il movimento salvato.

  `DELETE /api/categorie/{id}` risponde 409 se la categoria è di sistema o se un movimento valido la usa.

  Percorsi sconosciuti: 404. JSON non valido: 400.

- [ ] **Step 1: Scrivi i test che falliscono:**
  - `TestApi`, su un `Archivio` in una cartella temporanea:
    - POST di una spesa senza categoria "ESSELUNGA" → la risposta ha `categoria "spesa-alimentare"`;
    - POST con `data "2026-02-30"` → 400;
    - DELETE e poi `GET /api/movimenti?m=` → il movimento non c'è; dopo `ripristina` → c'è;
    - DELETE della categoria `senza-categoria` → 409;
    - `GET /api/mese?m=2026-12` su dati vuoti → 200 con `tiRestano 0`;
    - `GET /api/niente` → 404;
    - POST con `imparaRegola "BAR SPORT"` e `categoria "ristoranti"` → la spesa dopo, "BAR SPORT CENTRO", ha categoria `ristoranti`.
  - `TestBackup`: 32 giorni di esecuzioni in una cartella temporanea → restano 30 file, i più recenti; una seconda esecuzione nello stesso giorno → `false`.
- [ ] **Step 2: Esegui i test e verifica che falliscano.**
- [ ] **Step 3: Implementa** `Api.cs` e `Backup.cs`.
- [ ] **Step 4: Esegui i test.** Atteso: tutti OK.
- [ ] **Step 5: Commit.** `"Programma PC: API e copia di sicurezza"`

---

### Task 7: Il programma

**Files:**
- Create: `pc/app/Program.cs`, `pc/app/Server.cs`, `pc/app/Vassoio.cs`, `pc/app/Aggiornamento.cs`, `pc/app/icona.ico`, `pc/compila.cmd`
- Create (temporaneo, sostituito nel Task 8): `pc/web/pagina.html` con scritto solo "Quanto Resta"

**Interfaces:**
- Consumes: `Api.Gestisci`, `Archivio`, `BustePaga.Aggiorna`, `BustePaga.Pdftotext`, `Backup.Esegui`.
- Produces: `QuantoResta.exe`. Gli argomenti sono `--sfondo` (solo l'icona, senza aprire la finestra) oppure nessuno (apre la finestra).

**Comportamento:**
- **Istanza unica:** `Mutex` `Local\QuantoResta-unico`. Se il programma è già aperto, la seconda istanza chiama `GET http://127.0.0.1:47816/api/apri` (la prima apre la finestra) e si chiude.
- **Avvio automatico:** a ogni avvio scrive `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\QuantoResta = "<percorso exe>" --sfondo`.
- **Server:**
  - stesso schema `TcpListener` di CalendarioFerie (`ReadRequest`, `Send`, `NoInherit`), su `IPAddress.Loopback`, porta 47816;
  - Host diverso da quelli ammessi → 403;
  - `POST` e `DELETE` con `Origin` presente e diverso da `http://127.0.0.1:47816` → 403;
  - serve `pagina.html`, `stile.css`, `formato.js` e `app.js` come risorse incorporate;
  - `/api/*` → `Api.Gestisci`, con un lock perché un solo thread alla volta tocchi l'archivio;
  - `/api/apri` → apre la finestra.
- **Finestra:** Edge `--app=http://127.0.0.1:47816/`, con `--user-data-dir=%LOCALAPPDATA%\QuantoResta\edge`, così le preferenze della pagina restano tra un avvio e l'altro. Si copia `FindBrowser` e `OpenWindow` di CalendarioFerie.
- **Icona vicino all'orologio** (`NotifyIcon`): doppio clic = Apri; menu Apri / Esci.
- **Timer ogni 10 minuti, e subito all'avvio:**
  - `BustePaga.Aggiorna(archivio, impostazioni.cartellaBuste, …, BustePaga.Pdftotext)`;
  - se `impostazioni.backup`: `Backup.Esegui(archivio.JsonCompleto(), %OneDrive%\Documenti\Quanto Resta\Backup, oggi, 30)`.

  Ogni errore finisce in `%LOCALAPPDATA%\QuantoResta\registro.txt` e non ferma il programma.
- **`ArchivioIllegibile` all'avvio:** finestra di messaggio in italiano con il percorso del file, poi il programma si chiude senza toccare i file.
- **Aggiornamento:** si copia il meccanismo di CalendarioFerie (`CandidatePath`, `CandidateVersion`, `Install`, la barra "Aggiorna ora"). `compila.cmd` è uguale a quello del calendario:
  - genera `Versione.cs`;
  - compila `app\*.cs logica\*.cs` con `/target:winexe /win32icon:app\icona.ico /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll` e le risorse `web\*`;
  - scrive in `bin\aggiornamento\QuantoResta.exe` e lo copia in `bin\QuantoResta.exe` se il programma è chiuso.
- **Icona:** un salvadanaio o una moneta semplice, generata con uno script Python nella scratchpad come `crea-icona.py` del calendario. Nel repository va solo `icona.ico`.

- [ ] **Step 1: Implementa** i file sopra.
- [ ] **Step 2: Compila.** `& .\pc\compila.cmd`. Atteso: `Versione 1.AAAA.MMGG.N` e nessun errore.
- [ ] **Step 3: Prova a mano:**
  - avvia `pc\bin\QuantoResta.exe`: si apre la finestra con "Quanto Resta" e c'è l'icona vicino all'orologio;
  - `Invoke-WebRequest http://127.0.0.1:47816/api/mese?m=2026-12` → JSON con `entrate` uguale al netto della busta di novembre, che viene letta all'avvio;
  - un secondo avvio dell'EXE non apre un secondo programma;
  - `Invoke-WebRequest -Headers @{Host='evil.test'} http://127.0.0.1:47816/api/mese` → 403;
  - esiste `%OneDrive%\Documenti\Quanto Resta\Backup\<oggi>.json`;
  - il valore Run c'è nel registro.
- [ ] **Step 4: Esegui di nuovo tutti i test.** `& .\pc\test\compila-test.cmd`. Atteso: tutti OK.
- [ ] **Step 5: Commit.** `"Programma PC: icona, server locale, avvio automatico"`

---

### Task 8: Interfaccia

**Files:**
- Create: `pc/web/formato.js`, `pc/test/js/formato.test.js`
- Modify: `pc/web/pagina.html`
- Create: `pc/web/stile.css`, `pc/web/app.js`

**Interfaces:**
- Consumes: le API del Task 6.
- Produces (`formato.js`, script normale; espone `window.Formato` e, se `module` esiste, anche `module.exports`):
  - `euro(centesimi) → "1.234,56 €"` (il segno meno davanti, `"−45,00 €"`)
  - `leggiEuro(testo) → centesimi | null`
  - `meseEsteso("2026-12") → "Dicembre 2026"`
  - `giorno("2026-12-08") → "lunedì 8 dicembre"`

- [ ] **Step 1: Scrivi il test che fallisce** (`node --test pc/test/js/`):
  - `leggiEuro("12,50") === 1250`
  - `leggiEuro("1.234,56") === 123456`
  - `leggiEuro("12.5") === 1250`
  - `leggiEuro(" 7 ") === 700`
  - `leggiEuro("1.234") === 123400`
  - `leggiEuro("abc") === null`, `leggiEuro("") === null`, `leggiEuro("0") === null`
  - `euro(123456) === "1.234,56 €"`, `euro(-4500) === "−45,00 €"`
  - `meseEsteso("2026-12") === "Dicembre 2026"`
- [ ] **Step 2: Esegui e verifica che fallisca.** `node --test pc/test/js/`. Atteso: FAIL, il modulo non esiste.
- [ ] **Step 3: Implementa `formato.js`.** Regola del punto: con un solo `.` seguito da 1 o 2 cifre finali è un separatore decimale; altrimenti separa le migliaia.
- [ ] **Step 4: Esegui.** Atteso: PASS.
- [ ] **Step 5: Implementa l'interfaccia** (`pagina.html`, `stile.css`, `app.js`). Prima leggi la skill `dataviz` per i grafici. Viste a schede, con l'indirizzo dopo `#`:
  - **#mese** (predefinita): frecce ‹ › per cambiare mese. Riquadro "Ti restano X €" e sotto "fino al 31 · Y €/giorno", in rosso se negativo; se `entrateStimate`, accanto alle entrate "(stima)". Righe Entrate / Messi da parte ("300 di 400 €" se `spostati` < `quota`) / Già spesi / Ancora da pagare (nomi delle voci). Poi "Questo mese rispetto al solito": categoria, `speso`, variazione, con ◀ se `evidenzia`. In fondo il pulsante **+ Spesa**. La disposizione segue la bozza della spec §11.
  - **+ Spesa** (finestra):
    - importo (`leggiEuro`; se non valido, messaggio "Importo non valido" e non salva);
    - modo:
      - Contanti (`tipo portafoglio`, `portafoglio contanti`, `conto contanti`);
      - Carta, provvisoria (`tipo spesa`, `provvisorio true`, scelta tra BPER e Nexi);
      - Entrata (`tipo entrata`, `conto bper`, importo positivo), per bonifici ricevuti e rimborsi (spec §8.5);
    - categoria: pulsanti, i 6 più usati negli ultimi 90 giorni per primi;
    - data, oggi se non la cambi;
    - descrizione e nota.
  - **#movimenti**:
    - in cima "Da sistemare (N)" se `/api/da-sistemare` non è vuoto;
    - elenco per giorno;
    - ricerca, che usa `q`;
    - clic su un movimento → modifica, con la casella "Usa questa categoria anche per i prossimi «testo»". Il testo parte dalla descrizione, si può accorciare, e va in `imparaRegola` (il server lo normalizza);
    - Elimina con il messaggio "Eliminato — Annulla" per 8 secondi, che chiama `ripristina`.
  - **#pagamenti**:
    - elenco dei ricorrenti con prossima scadenza, importo previsto e stato (pagato / da pagare / in ritardo);
    - modulo per aggiungere o modificare: nome, categoria, importo, variabile, frequenza (mensile, bimestrale, trimestrale, semestrale, annuale = 1/2/3/6/12), primo pagamento, fine o numero di rate, testo per riconoscerlo, conto, tolleranza (20% se variabile, 0 se fisso, modificabile);
    - sezione "Suggeriti", con Aggiungi o Ignora; quelli ignorati si ricordano in `localStorage` `qr-suggerimenti-ignorati`.
  - **#anno**:
    - barre per mese di entrate e spese;
    - riga del risparmio vero contro la quota;
    - totali per categoria dell'anno.
  - **#impostazioni**:
    - quota (euro o %);
    - copia di sicurezza sì/no, con la data dell'ultima;
    - cartella delle buste, in sola lettura, con "ultima busta letta: …";
    - categorie: rinomina, aggiungi, elimina (409 → "Categoria in uso");
    - regole delle categorie: elenco "testo → categoria", con modifica ed eliminazione;
    - versione del programma.
  - **Occhio** in alto: nasconde tutti gli importi in euro (mostra `••••`). La scelta sta in `localStorage` `qr-nascondi-importi`. Ogni importo passa da una sola funzione di visualizzazione.
  - **Barra "Aggiorna ora"**, come nel calendario.
- [ ] **Step 6: Compila e prova a mano** su `pc\bin\QuantoResta.exe`:
  - aggiungi una spesa in contanti "12,50" in Spesa alimentare → "Già spesi" aumenta di 12,50 €, perché senza prelievi la spesa in contanti conta per intero;
  - aggiungi la luce come mensile variabile, 80 € → compare in "Ancora da pagare";
  - occhio → tutti gli importi diventano `••••`; dopo aver riaperto la finestra restano nascosti;
  - elimina la spesa → Annulla la riporta.
- [ ] **Step 7: Commit.** `"Programma PC: interfaccia"`

---

### Task 9: Consegna all'utente

**Files:**
- Create: `pc/LEGGIMI.md`: come si compila, dove stanno i dati, come si ripristina una copia di sicurezza. In italiano semplice.

- [ ] **Step 1: Compila la versione finale e prepara il PC.** Crea il collegamento "Quanto Resta" nel menu Start e sul desktop, con lo script PowerShell `WScript.Shell.CreateShortcut` lanciato una volta.
- [ ] **Step 2: Esegui tutti i test.** `& .\pc\test\compila-test.cmd` e `node --test pc/test/js/`. Atteso: tutti OK.
- [ ] **Step 3: Revisione di tutto il ramo** (superpowers:requesting-code-review).
- [ ] **Step 4: Commit.** `"Programma PC: pronto per la prova"`
- [ ] **Step 5: Spiega all'utente in italiano**, in poche righe:
  - dov'è il programma;
  - cosa vede già: il netto di novembre per dicembre;
  - cosa provare: una spesa in contanti, la quota da mettere da parte, una bolletta tra i pagamenti;
  - che le spese con la carta arrivano con il piano 2.

---

## Dopo questo piano (non in questo piano)

- **Piano 2 — Importare i file**: lettori BPER, Nexi, PayPal (con "Paga in 3 rate") e Satispay sui file di prova veri, doppioni, unioni di §8.3, "i miei altri conti", `speseImportateFino` / `importazioneVecchia`, schermata Importa, promemoria settimanale sul PC. Si scrive quando ci sono i file di prova.
- **Piano 3 — App iPhone**: `QuantoRestaCore` in Swift con gli stessi casi `fixtures/`, schermate SwiftUI, Face ID, promemoria settimanale, GitHub Actions e TestFlight, nuova app nel portale Apple. Il repository va su GitHub, con conferma dell'utente.
- **Piano 4 — Sincronizzazione Wi-Fi**: QR, Bonjour, AES-256-GCM, protocollo con `seq` e lapidi, sui due lati.
