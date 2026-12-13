# Risparmi: fondi pensione, polizze e azioni — progetto

Data: 2026-12-12 · Stato: da approvare.

È il progetto "Patrimonio" che il progetto principale (§3) rimandava a dopo. Il repository è pubblico:
qui non ci sono nomi dei fondi dell'utente, cifre vere o sigle dei suoi titoli. Negli esempi e nei
test fondi, importi e sigle sono inventati.

## Perché
Una parte dei soldi che l'utente mette da parte va fuori dal conto:
- due fondi pensione: uno negoziale, con i contributi trattenuti in busta paga, e uno individuale, pagato con addebito mensile sul conto;
- una polizza di investimento, pagata dal conto;
- azioni.

Vuole "tenere sotto controllo anche quelli": vedere quanto valgono, quanto ci ha versato e se ci
sta guadagnando, nello stesso programma, con dei tasti nel menu a sinistra.

## Cosa ha deciso l'utente
- Tasti nel menu a sinistra, sotto le voci di oggi.
- "Metti anche gli altri": non solo i due fondi pensione, ma anche la polizza e le azioni, con la possibilità di aggiungerne altri.
- Il prezzo delle azioni lo prende il programma da solo su internet ("fai punto 1"), mandando solo la sigla del titolo.
- Niente password dei siti dei fondi nel programma. Dove il fondo pubblica il valore della quota, il programma lo legge da solo (vedi "Fondi a quote").
- Ogni azione aggiunta funziona allo stesso modo ("se aggiungo altre azioni mi fa la stessa cosa?" → sì).

## Obiettivi
- Per ogni fondo o polizza: valore, data del valore, versato, guadagno in € e in %, versato quest'anno, grafico negli anni, tasto per aprire il sito.
- Per le azioni: una riga per titolo con quantità, prezzo, valore in €, pagato, guadagno, più il totale e il grafico.
- Una pagina di riepilogo con tutti i risparmi e il totale.
- Versamenti calcolati da soli dove si può: contributi del fondo negoziale dalle buste paga, versamenti dal conto dai movimenti.

## Non obiettivi
- Leggere da solo il valore dei fondi e delle polizze: si potrebbe solo entrando nei siti con la password dell'utente.
- Tasse sul guadagno, dividendi, saldi degli altri conti.
- Un riquadro nella Home: si valuta dopo averlo usato.
- L'app iPhone (piano 3) e la sincronizzazione (piano 4): qui si preparano solo i dati.

## Cosa lo farebbe fallire anche se "funziona"
- Chiedere o salvare le password dei siti dei fondi o della banca.
- Mandare su internet qualcosa dell'utente: quantità, importi, nomi dei fondi.
- Cambiare il "ti restano" o contare due volte gli stessi soldi.
- Mostrare un valore vecchio come se fosse di oggi: ogni valore e ogni prezzo ha la sua data accanto.
- Una pagina che si rompe perché il servizio dei prezzi non risponde.

## Strade considerate
**Versato e valore dei fondi**
1. **Versato calcolato dal programma, valore scritto dall'utente (scelta).** Il versato arriva da buste e movimenti; il valore lo copia l'utente dal sito ogni tanto, insieme al versato totale se il sito lo mostra, così il conto si rimette in pari.
2. Tutto scritto a mano: scartata, perché è noioso e prima o poi si smette di farlo.
3. Tutto automatico entrando nei siti: scartata, perché servono le password.

**Fondi che pubblicano il valore della quota**
1. **Numero di quote scritto dall'utente × valore della quota letto dalla pagina pubblica del fondo (scelta).** Il valore si aggiorna da solo ogni mese, senza password.
2. Il programma entra nell'area riservata con la password dell'utente: scartata. Questi siti di solito chiedono un codice via SMS o app e bloccano i programmi; la password resterebbe salvata; le condizioni d'uso di solito lo vietano.

**Prezzo delle azioni**
1. **Dal programma, su internet, una volta ogni qualche ora (scelta dall'utente).**
2. Scritto a mano: resta solo come riserva quando il servizio non risponde.

**Azioni nel menu**
1. **Una sola voce "Azioni" con un titolo per riga (mia scelta).** Il menu resta corto anche con molti titoli, e il totale delle azioni sta in un posto solo.
2. Una voce per titolo: scartata, perché con molti titoli il menu diventa una lista lunga.

## Come funziona

### Menu e pagine
```
 Home                 │  Fondo pensione X                    [Apri il sito ↗]
 Spese                │
 Pagamenti            │  Valore al 30/11/2026      12.340 €
 Anno                 │  Versato                   10.200 €   (oggi 10.450 €)
 RISPARMI             │  Guadagno                  +2.140 €   (+21%)
   Fondo pensione X   │  Versato quest'anno         1.250 €   dalle buste paga
   Fondo pensione Y   │  [grafico: valore e versato negli anni]
   Polizza Z          │  [Aggiorna il valore]
   Azioni             │  Elenco degli aggiornamenti · Versamenti
   + Aggiungi         │
```
(cifre inventate)
- **"RISPARMI"** nel menu è un titolo cliccabile: apre il riepilogo con tutte le voci e il totale.
- **Sotto** ci sono i fondi e le polizze, nell'ordine scelto, poi "Azioni" (sempre presente), poi "+ Aggiungi".
- **"+ Aggiungi"** chiede:
  - nome, tipo (fondo pensione o polizza/investimento) e indirizzo del sito (facoltativo);
  - solo per un fondo con contributi in busta, il testo con cui il fondo compare nella busta;
  - come si conosce il valore: "lo scrivo io" oppure "quote × valore pubblico della quota". Nel secondo caso chiede l'indirizzo della pagina pubblica con i valori mensili della quota del proprio comparto.
- **Alla creazione** si chiede il punto di partenza, copiato dal sito: data, versato totale e il valore, oppure il numero di quote se il fondo è a quote.
- **"Aggiorna il valore"** chiede data (oggi), valore oppure numero di quote, e, facoltativo, versato totale "se il sito lo mostra".
- **Il nome, il sito e il testo in busta** si cambiano dalla pagina della voce. La voce si elimina con il solito "Eliminato — Annulla": spariscono anche i suoi aggiornamenti e contributi, e i movimenti collegati restano spostamenti senza risparmio. Lo stesso vale per un titolo e le sue operazioni.
- **Un titolo venduto tutto** resta nella tabella con quantità 0: il guadagno mostrato è quello realizzato. Si toglie eliminandolo.
- **Pagina Azioni:**
  - una tabella con Titolo, Quantità, Prezzo (con valuta e data), Valore €, Pagato €, Guadagno € e %, e la riga del totale;
  - "Aggiungi azione": si scrive il nome o la sigla, si sceglie dall'elenco del servizio e si inserisce il primo acquisto (data, quantità, quanto si è pagato in € con le commissioni);
  - per ogni titolo, "Acquisto" e "Vendita" aggiungono un'operazione;
  - "Aggiorna prezzi" chiede subito i prezzi.
- **Il pulsante a occhio** nasconde anche questi importi: passano tutti dalla funzione unica che già lo rispetta.

### Dati (nuovi record, stessi campi di sistema degli altri)
- `Risparmio`: `nome`, `tipo` (`fondo` | `polizza`), `sito`, `ordine`, `testoBusta` (vuoto se non ha contributi in busta), `modo` (`valore` | `quote`), `paginaQuota` (solo per `quote`).
- `ValoreRisparmio`: `risparmio` (id), `data`, `valore` (centesimi, per il modo `valore`), `quote` (decimale, fino a 6 cifre, per il modo `quote`), `versato` (centesimi, facoltativo: `null` se non scritto). Il primo è il punto di partenza e ha sempre il versato.
- `ContributoBusta`: `risparmio`, `mese` (della busta), `lavoratore`, `azienda`, `tfr` (centesimi), `chiave` (busta + fondo, per non doppiare).
- `Titolo`: `sigla` (come la vuole il servizio dei prezzi), `nome`, `ordine`. La valuta arriva con il prezzo e sta con i prezzi.
- `Operazione`: `titolo`, `data`, `quantita` (decimale, fino a 6 cifre: + acquisto, − vendita), `centesimi` (€: negativo = pagati, positivo = incassati, come nel resto del modello).
- `Movimento.risparmio`: id del risparmio a cui va un movimento `spostamento`. Lo metteranno le regole dell'importazione (piano 2). Nella scheda del movimento, per gli spostamenti, si sceglie da un elenco.
- Tutto sta in `dati.json`: entra nella copia di sicurezza e un domani nella sincronizzazione, con le stesse regole di fusione degli altri record.
- I prezzi **non** stanno in `dati.json`: stanno in `%LOCALAPPDATA%\QuantoResta\quotazioni.json`, che si può rifare in ogni momento.

### Versato, valore e guadagno di un fondo o di una polizza
- **Contributi automatici** di un risparmio R in un periodo:
  - i `ContributoBusta` di R, con data uguale all'ultimo giorno del mese della busta, sommando lavoratore, azienda e TFR;
  - più i movimenti `spostamento` con `risparmio = R`, con il segno girato: un versamento dal conto (−) fa crescere il versato, un riscatto (+) lo fa scendere.
- **Base alla data d:** l'ultimo `ValoreRisparmio` con `versato` e data ≤ d.
- **Versato alla data d** = versato della base + contributi automatici con data > base e ≤ d.
- **Valore mostrato** = l'ultimo `ValoreRisparmio`, sempre con la sua data accanto.
- **Guadagno** = valore − versato alla data del valore. Si confrontano numeri dello stesso giorno, anche quando i versamenti dopo quella data sono già arrivati. La % è sul versato alla stessa data.
- **"Versato oggi"** compare tra parentesi quando è diverso dal versato alla data del valore.
- **Versato quest'anno** = contributi automatici con data nell'anno in corso.
- **Grafico:** il valore come punti uniti negli anni (uno per aggiornamento) e il versato come linea a gradini, a fine mese. Un solo asse, in euro.
- **Nota sotto il valore** dei fondi con contributi in busta: "I contributi arrivano al fondo qualche settimana dopo la busta: il valore sul sito può non avere ancora gli ultimi."

### Fondi a quote
Per i fondi che pubblicano ogni mese il valore della quota di ogni comparto su una pagina pubblica.
- **Lettura della pagina:** il programma scarica la pagina indicata in `paginaQuota` e ne legge la tabella con il mese (`mm/aaaa`) e il valore della quota (decimale con la virgola).
  - La lettura è generica, non legata a un fondo: cerca le righe "mese, valore".
  - Una volta al giorno, solo se c'è almeno un fondo a quote; i valori vanno in `quotazioni.json`.
  - Se la pagina non risponde o non ha la tabella, resta l'ultimo valore con il suo mese e la scritta "valore della quota non aggiornato".
- **Quote stimate alla data d** = quote dell'ultimo `ValoreRisparmio` con quote e data ≤ d, più, per ogni contributo automatico dopo quella data, contributo ÷ valore della quota del mese del contributo. Se quel mese non è ancora pubblicato, si usa l'ultimo valore disponibile. La stima non conta i costi del fondo: quando l'utente scrive il numero vero di quote, la stima riparte da lì.
- **Valore** = quote stimate alla fine dell'ultimo mese pubblicato × valore della quota di quel mese, con la data di fine mese accanto. Il guadagno si calcola a quella data, come per gli altri.
- **Nella pagina** si vedono il valore della quota con il suo mese, le quote (con "stimate" se ci sono contributi dopo l'ultimo numero scritto) e il grafico del valore mese per mese.

### Contributi dalla busta paga
- **Quando legge una busta** (come oggi, ogni 10 minuti), per ogni risparmio con `testoBusta` il programma cerca le righe di quel fondo e salva un `ContributoBusta`: quota del lavoratore, dell'azienda e TFR al fondo, quando la busta li riporta.
- **Quando si crea un risparmio** con il testo in busta, o lo si cambia, il programma rilegge le buste dal mese della partenza in poi. La `chiave` evita i doppioni.
- **Il formato delle righe** si ricava dalle buste vere con le cifre nascoste, prima di scrivere la lettura. Nella busta c'è anche una riga con il totale delle due quote (lavoratore + azienda): serve a controllare la lettura, e se non torna il contributo di quel mese non si salva.
- **Se una quota non c'è nella busta**, per esempio quella dell'azienda, la pagina lo dice ("quota dell'azienda non indicata in busta") invece di inventarla.
- **I contributi in busta non toccano il calcolo del mese:** sono trattenuti prima del netto, e lo stipendio entra già netto.

### Azioni e prezzi
- **Prezzo:** dal servizio pubblico di Yahoo Finance, senza chiave, non ufficiale.
  - Prezzo di oggi: `https://query1.finance.yahoo.com/v8/finance/chart/<SIGLA>?range=5d&interval=1d`, campi `meta.regularMarketPrice`, `meta.currency`, `meta.regularMarketTime`.
  - Storico mensile per il grafico: lo stesso indirizzo con `range=max&interval=1mo`, dalla prima operazione in poi.
  - Ricerca per nome: `https://query1.finance.yahoo.com/v1/finance/search?q=<testo>&quotesCount=8&newsCount=0`. Si mostrano solo azioni ed ETF.
- **Cambio** per i titoli non in euro, dalla Banca Centrale Europea.
  - Di oggi: `https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml`.
  - Mensile per il grafico: `https://data-api.ecb.europa.eu/service/data/EXR/M.<VALUTA>.EUR.SP00.A?format=csvdata`.
  - `GBp` (pence) vale 1/100 di `GBP`.
- **Quando:** all'avvio e ogni 4 ore, solo se c'è almeno un titolo, più il pulsante "Aggiorna prezzi".
  - Le chiamate le fa il programma sul PC, non la pagina.
  - Protocollo TLS 1.2, attesa massima 10 secondi, una richiesta per titolo, un nome generico del programma come User-Agent.
- **Se il servizio non risponde:** resta l'ultimo prezzo con la sua data e la scritta "prezzo non aggiornato". Se un titolo non ha mai avuto un prezzo, si può scrivere a mano; il prezzo a mano vale finché non ne arriva uno nuovo.
- **Calcoli per titolo:**
  - quantità = somma delle operazioni;
  - pagato netto = − somma dei `centesimi`;
  - valore = quantità × prezzo × cambio;
  - guadagno = valore − pagato netto, e la % sul pagato netto.
- **Grafico delle azioni:** il valore a fine mese (quantità posseduta in quel mese × chiusura del mese × cambio del mese) e il pagato netto come gradini.

### Cosa va su internet
Escono dal PC solo:
- la sigla del titolo e il testo scritto nella ricerca, verso Yahoo Finance;
- la valuta, verso la BCE;
- la richiesta della pagina pubblica dei valori della quota, verso il sito del fondo.

Quantità, importi, nomi dei fondi e qualsiasi dato dell'utente non escono mai. Nessuna richiesta parte se non ci sono titoli.

### Riepilogo
- **Una riga per voce:** valore con la data, versato o pagato, guadagno.
- **Il totale** somma l'ultimo valore di ogni voce. Sotto, una riga avverte quando le date sono diverse: "Valori di date diverse: il più vecchio è del …".

## Scelte mie, da controllare
- **Una voce "Azioni"** sola nel menu, invece di una per titolo.
- **I prezzi in un file a parte**, fuori da `dati.json` e quindi fuori dalla sincronizzazione.
- **"Versato quest'anno"** conta solo i versamenti automatici, non le differenze fra un aggiornamento e l'altro.
- **I contributi in busta hanno la data di fine mese** della busta, non quella dell'accredito.
- **Le voci nuove partono vuote:** il programma non ne crea da solo. L'utente aggiunge le sue con "+ Aggiungi"; i nomi dei suoi fondi non stanno nel codice.
- **Il collegamento dei movimenti al risparmio** (`Movimento.risparmio`) si fa qui; le regole che lo mettono da sole arrivano con l'importazione (piano 2).

## Lasciato a chi costruisce
- Il formato esatto delle righe del fondo nella busta, da leggere sulle buste vere con le cifre nascoste.
- La lettura della tabella dei valori della quota, da provare sulla pagina pubblica vera del fondo dell'utente e poi da fissare con un esempio inventato nei test.
- L'aspetto delle pagine, seguendo le regole e i colori di oggi e la skill per i grafici.
- La struttura di `quotazioni.json`.

## Prove
- **Test C#:**
  - versato alla data con base e contributi; guadagno confrontato alla data del valore;
  - versato quest'anno;
  - lettura dei contributi da un testo di busta inventato, con un fondo inventato;
  - lettura delle risposte di prezzo, ricerca e cambio da esempi salvati;
  - lettura di una pagina inventata con la tabella dei valori della quota; quote stimate con contributi; valore a fine mese;
  - `GBp`;
  - servizio che non risponde.

  I test non vanno mai su internet.
- **Prova della finestra** con `esegui-prova.ps1` e dati inventati che hanno risparmi e titoli:
  - menu, riepilogo, pagina del fondo, aggiunta e aggiornamento, pagina Azioni;
  - l'occhio nasconde gli importi;
  - nessun errore nella console;
  - fotografie in chiaro e in scuro.
