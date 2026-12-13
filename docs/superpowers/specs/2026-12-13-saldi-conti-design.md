# Saldi dei conti — progetto

Data: 13/12/2026. Approvato dall'utente: "fai quello che hai deciso tu", dopo la proposta "A" (sotto).

## Perché

L'utente comincia a usare Quanto Resta il 1° gennaio 2027 e vuole che le cifre tornino con quelle della
banca. Oggi "Ti restano" è il conto del mese (stipendio − spese − pagamenti da fare − quota) e non
c'entra con il saldo del conto: dentro il conto ci sono gli avanzi dei mesi prima e altri soldi, le
spese con la carta di credito escono il mese dopo, e lo stipendio può arrivare negli ultimi giorni del
mese prima. Lo scopo dell'app è risparmiare: deve far vedere se si spende più di quanto si guadagna.

## Approcci

- **A — "Ti restano" resta il conto del mese; accanto, i saldi dei conti** (scelto). Due numeri: il
  primo dice se si spende più di quanto si guadagna, il secondo torna con la banca.
- B — "Ti restano" parte dal saldo del conto. Un numero solo, ma gli avanzi e gli altri soldi sul conto nascondono che si
  spende più dello stipendio.
- C — correggere a mano "Ti restano" (per esempio con un'entrata finta). Scartato: sballa le entrate e
  l'anno.

## Cosa vede l'utente

**Nella Home**, sotto "Ti restano" e solo nel mese in corso, il riquadro **"Nei tuoi conti"**:

| Conto | id | Tipo | Cosa si scrive |
|---|---|---|---|
| Conto BPER | `bper` | conto | il saldo disponibile nell'app della banca |
| Carta Nexi | `nexi` | carta | quanto c'è da pagare (speso e non ancora addebitato) |
| Carta di credito BPER | `bpercredito` (nuovo) | carta | come sopra |
| PayPal | `paypal` | conto | il saldo PayPal |
| Satispay | `satispay` | portafoglio | il saldo Satispay |
| Contanti | `contanti` | portafoglio | i contanti nel portafoglio |

- Una riga per conto, con il saldo di oggi. Le carte mostrano il debito come cifra negativa, con
  "da pagare". In fondo il totale **"Soldi tuoi oggi"**: la somma dei conti seguiti (le carte tolgono).
- Un conto senza saldo di partenza non è seguito: la riga dice "Imposta" e non entra nel totale.
- Se nessun conto è seguito, il riquadro spiega a cosa serve e ha il pulsante
  **"Imposta i saldi di partenza"**.
- In alto a destra: **"Sposta soldi"**.
- L'occhio "Nascondi importi" nasconde anche queste cifre.

**Saldi di partenza** (finestra): data (oggi, non nel futuro) e una casella per conto; le caselle
vuote restano non seguite. Chiede il codice (conferma di 5 minuti). Per le carte l'utente scrive la
cifra da pagare in positivo: il programma la salva come debito.

**Allinea** (clic su una riga seguita): "Per Quanto Resta: X €", la cifra della banca, la data (oggi,
non nel futuro e non prima della partenza di quel conto), la differenza calcolata mentre scrive.
- Differenza negativa: si sceglie tra **"Sono spese che non ho segnato"** (scelta già fatta: diventano
  una spesa nella categoria di sistema **"Spese non segnate"**, che conta nel mese) e **"È un'altra
  cosa (un pagamento della carta, soldi spostati…): cambia solo il saldo"**.
- Differenza positiva: cambia solo il saldo.
- Differenza zero: "Il saldo torna già", niente da salvare.
- Chiede il codice. Su un conto non seguito la stessa finestra imposta il saldo di partenza di quel conto.

**Sposta soldi** (finestra): da, a, importo, data, nota. Per l'addebito della carta sul conto, un
prelievo, una ricarica Satispay. Non chiede il codice.
- Verso Contanti o Satispay da un conto o una carta è un **prelievo/ricarica** (`carico`): conta subito
  come spesa "da dividere", come oggi.
- Ogni altro caso è un **giroconto**: non è spesa né entrata, cambia solo i due saldi.

**Nuova spesa**: la carta si sceglie tra **Bancomat BPER** (`bper`), **Credito BPER** (`bpercredito`) e
**Nexi**. Nuovo modo **Satispay** accanto a Contanti, Carta, Entrata: è una spesa dal portafoglio
Satispay, che consuma le ricariche come fanno i contanti.

## Regole del calcolo

Il saldo di un conto `X` al giorno `D` si calcola solo dai movimenti validi (non eliminati, non uniti
a un altro) con data ≤ `D`, a partire dal giorno di partenza di `X` (la data del suo primo
allineamento valido; senza allineamenti il conto non è seguito):

| Tipo di movimento | Effetto |
|---|---|
| `spesa`, `entrata`, `stipendio`, `spostamento`, `allineamento` | `conto` += importo |
| `portafoglio` (spesa da contanti o Satispay) | `portafoglio` += importo |
| `carico` (prelievo, ricarica) | `conto` += importo; `portafoglio` −= importo |
| `giroconto` | `conto` += importo; `altroConto`, se c'è, −= importo |

Gli importi sono in centesimi, negativi quando i soldi escono dal conto (come in tutto il programma).

- **Allineamento** (`tipo: "allineamento"`, nuovo): un movimento con la differenza tra la cifra della
  banca e il saldo calcolato a quella data. Non è mai spesa né entrata: il calcolo del mese lo ignora.
  - Saldo di partenza: differenza = cifra − effetti dei movimenti già presenti nello stesso giorno.
    I movimenti dei giorni prima non contano mai: correggerli o eliminarli non sposta i saldi.
  - I movimenti segnati dopo, anche nello stesso giorno, si sommano.
  - Descrizione: "Saldo di partenza" oppure "Allineamento del saldo".
- **Spese non segnate**: un movimento normale nella categoria di sistema `spese-non-segnate`.
  - Per i conti e le carte è una `spesa` su quel conto.
  - Per Contanti e Satispay è una `portafoglio`: consuma i prelievi rimasti, quindi non conta due volte
    i soldi già contati con il prelievo.
- Il giroconto ha il campo nuovo `altroConto` (un id della tabella, diverso da `conto`). I giroconti
  già importati senza `altroConto` cambiano solo il loro conto.
- La categoria di sistema "Spese non segnate" si aggiunge anche ai dati già esistenti quando il
  programma li apre.
- I casi del calcolo condivisi con l'iPhone (`fixtures/calcolo`) controllano anche i saldi.

## Codice di sblocco

Chiedono la conferma (spec codice-sblocco): saldi di partenza, Allinea, e il salvataggio di un
movimento `allineamento` (modifica). Eliminare chiede già il codice. Sposta soldi e le spese no.

## Fuori da questo lavoro

- Lettura di SMS e notifiche (app iPhone).
- Rate "Paga in 3" di PayPal come debito: l'utente le segna tra i pagamenti, come oggi.
- I risparmi (fondi, polizze, azioni) non entrano in "Soldi tuoi oggi": hanno la loro sezione.
- Lo storico dei saldi e un grafico.

## Decisioni mie (da controllare leggendo)

- La Carta di credito BPER diventa un conto a sé: senza, le sue spese abbasserebbero il saldo BPER
  un mese prima della banca.
- Il modo Satispay nella nuova spesa: senza, il saldo Satispay potrebbe solo scendere con Allinea.
- Una differenza positiva non si conta mai come entrata.
- Un allineamento si modifica solo eliminandolo e rifacendolo: nella finestra di modifica importo e
  data sono bloccati.
