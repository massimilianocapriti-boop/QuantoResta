# Codice di sblocco — progetto breve

Il 2026-12-13 l'utente ha deciso di usare l'app davvero dal 1° gennaio 2027, inserendo a mano i valori di
partenza di conti, piano di accumulo e pensioni. Visto che dentro ci saranno tutte le sue cifre, vuole
un codice di sblocco. Ha approvato la mia proposta ("va bene così") e ha aggiunto il codice anche prima
di modificare i valori, "per non andare a fare modifiche per errore". Ha approvato anche quella parte
("va bene così"). Il resto qui sotto sono scelte mie.

Questo progetto cambia il progetto generale (`2026-12-08-quanto-resta-design.md`), che diceva: Face ID
facoltativo sull'iPhone, nessuna password sul PC.

## Perché
- Chi si siede al PC o prende il telefono non deve vedere le cifre.
- La copia di sicurezza in OneDrive è l'unica che esce dai dispositivi dell'utente: non deve leggerla chi
  entra nel suo OneDrive.
- Un valore importante (saldo, valore di un fondo, spesa fissa, eliminazione) non si cambia per sbaglio.

## Obiettivi (questo lavoro: solo il PC)
- **Codice di 6 cifre**, scelto la prima volta che si apre la finestra. Rifiutati i codici troppo facili:
  tutte cifre uguali (000000) e sequenze crescenti o decrescenti (123456, 987654).
- **Codice di riserva** di 12 caratteri (`XXXX-XXXX-XXXX`), mostrato una volta quando si sceglie il
  codice, da scrivere su un foglio. Serve se si dimentica il codice e per aprire le copie di sicurezza.
- **La finestra si apre con il codice** e si richiude dopo 5 minuti che non si usa, quando si blocca
  Windows, quando il PC va in sospensione e con il pulsante **"Blocca"**. Finché è bloccata, il programma
  non dà cifre a nessuno, nemmeno ad altri programmi del PC.
- **Dopo 5 codici sbagliati** si aspetta 1 minuto. Ogni errore dopo l'attesa raddoppia l'attesa, fino a
  30 minuti. Un codice giusto azzera il conto.
- **Il codice si chiede di nuovo prima di salvare:**
  - qualsiasi eliminazione;
  - le spese fisse (nuove o cambiate) e le impostazioni, tra cui la quota da mettere da parte;
  - tutto nei Risparmi: fondi, polizze, conti, valori e saldi, titoli, prezzi a mano, acquisti e vendite;
  - un movimento «messo da parte / ripreso dai risparmi» (i versamenti);
  - il ripristino di una copia di sicurezza;
  - in futuro: i saldi di partenza dei conti e "Allinea".
- **Non si chiede** per le spese e le entrate di tutti i giorni, le categorie, le regole e "Annulla" dopo
  un'eliminazione. Dopo averlo inserito, per 5 minuti non si richiede. Sbloccare la finestra non conta
  come conferma.
- **Impostazioni:** cambiare il codice (serve quello attuale), avere un nuovo codice di riserva (serve il
  codice), ripristinare una copia di sicurezza.
- **Copie di sicurezza in OneDrive cifrate.** Si aprono con il codice o con il codice di riserva, anche su
  un PC nuovo. Finché il codice non è scelto, la copia non si fa.

## Non obiettivi
- **Cifrare `dati.json` sul PC.** Il programma lavora in sottofondo (buste paga, prezzi, copie) quando il
  codice non c'è. Il file resta leggibile da chi usa l'account Windows dell'utente: lo protegge la
  password di Windows.
- Un secondo codice per le conferme. Il codice sulle spese di tutti i giorni. Windows Hello.
- L'iPhone: arriva con i piani 3 e 4 (vedi "Più avanti").

## Approcci
- **Dove sta il blocco.**
  1. Solo nella pagina: scartato, perché altri programmi del PC leggerebbero lo stesso le cifre dal
     server locale.
  2. **Nel server, con una sessione dopo il codice (scelto).**
  3. Cifrare tutti i dati con il codice: scartato. Il lavoro in sottofondo non avrebbe il codice, e
     dimenticando codice e codice di riserva si perderebbe tutto.
- **Le copie in OneDrive.**
  1. In chiaro come oggi: scartato, perché sono l'unica copia che esce dai dispositivi.
  2. Cifrate solo con il codice: impossibile, perché la copia si fa in sottofondo, senza codice.
  3. **Cifrate con una chiave casuale custodita da Windows (DPAPI) e chiusa a sua volta con il codice e
     con il codice di riserva (scelto).** Il PC fa la copia da solo; per aprirla serve uno dei due codici.

## Come
- **`codice.json`** in `%LOCALAPPDATA%\QuantoResta`, fuori da `dati.json`, scritto con file temporaneo e
  sostituzione. Contiene:
  - per il codice e per il codice di riserva: sale (16 byte), iterazioni (100.000) e verifica.
    `M = PBKDF2-SHA256(codice, sale, iterazioni, 32 byte)`, `verifica = HMAC-SHA256(M, "verifica")`.
    Mai il codice in chiaro.
  - la chiave delle copie `K` (32 byte casuali), protetta con DPAPI dell'utente;
  - `K` chiusa con il codice e con il codice di riserva: AES-256-CBC con chiave `HMAC-SHA256(M, "copie")`
    e un IV casuale;
  - errori di fila e "attesa fino a".
- **Codice di riserva:** 12 caratteri dall'alfabeto `ACDEFHJKLMNPQRTUVWXY3479` (niente lettere e cifre che
  si confondono). Si accetta scritto in minuscolo, con spazi o trattini.
- **Sessione:** dopo il codice, cookie `qr-sessione` (`HttpOnly; SameSite=Strict; Path=/`, senza
  scadenza scritta) con 32 byte casuali. Il server la tiene solo in memoria.
  - Scade dopo 5 minuti senza richieste. Non contano le domande di controllo (`GET /api/stato`,
    `GET /api/codice`).
  - La finestra, quando l'utente muove il mouse o scrive, avvisa al massimo una volta al minuto
    (`POST /api/codice/attivo`).
  - Il blocco di Windows, la sospensione e il riavvio del programma chiudono tutte le sessioni.
- **Senza sessione** ogni `/api/*` risponde `401 {"errore": "Quanto Resta è bloccato", "bloccato": true}`.
  Restano aperti:
  - `GET /api/apri`;
  - `GET /api/stato`, che dice anche `sbloccato`;
  - `GET /api/codice` (impostato, sbloccato, secondi di attesa);
  - `POST /api/codice/imposta`, solo se il codice non c'è ancora: restituisce il codice di riserva e apre
    la sessione;
  - `POST /api/codice/sblocca`;
  - `POST /api/codice/riserva` (codice di riserva + nuovo codice);
  - `POST /api/codice/blocca`.

  Con la sessione: `POST /api/codice/conferma`, `/cambia`, `/nuova-riserva`, `/attivo`. Le pagine
  (html, css, js) restano servite: non contengono cifre.
- **Conferma:** la regola sta in una funzione sola (`RichiedeConferma(metodo, percorso, corpo)`). Senza
  conferma valida: `403 {"errore": "Per salvare questa modifica serve il codice", "serveCodice": true}`.
  `POST /api/codice/conferma` vale 5 minuti.
- **Tentativi:** valgono per tutti i punti dove si scrive un codice. Il codice sbagliato dà `400` "Codice
  sbagliato"; durante l'attesa si risponde `429` "Troppi tentativi: riprova tra …".
- **Copia cifrata:** stesso nome `AAAA-MM-GG.json`, così le ultime 30 si tengono come oggi.
  - Contenuto: `{"formato": "quanto-resta-copia-cifrata", "versione": 1, "chiavi": [...], "iv": ...,
    "dati": ..., "firma": ...}`.
  - `chiavi` contiene, per il codice e per il codice di riserva, sale, iterazioni, IV e `K` chiusa: basta
    il file per riaprirla.
  - `dati`: AES-256-CBC dei byte di `dati.json` con chiave `HMAC(K, "cifra")`.
  - `firma`: HMAC-SHA256 con chiave `HMAC(K, "firma")` su IV e dati.
  - Le copie vecchie in chiaro escono da sole in 30 giorni. Cancellarle prima solo se l'utente dice sì.
  - Il programma lanciato dalle prove (`QUANTORESTA_PROVA=1`) non fa copie.
- **Ripristino** (`POST /api/copie/ripristina`, con conferma):
  - riceve il contenuto del file e il codice (o il codice di riserva);
  - apre la copia, controllando la firma; accetta anche una copia vecchia in chiaro;
  - controlla che siano dati validi;
  - salva i dati di adesso in `dati.prima-del-ripristino-AAAAMMGG-HHMMSS.json`, sostituisce e ricarica.
- **Finestra:**
  - una schermata a tutta pagina sopra ogni cosa, in tre modi:
    1. scegli il codice (due volte);
    2. il codice di riserva, con la spunta "L'ho scritto su un foglio";
    3. inserisci il codice, con "Ho dimenticato il codice" (codice di riserva e nuovo codice due volte);
  - quando si blocca: chiude le finestre aperte e svuota la vista;
  - controlla lo stato ogni 10 secondi e quando la finestra torna visibile;
  - una richiesta che risponde `403 serveCodice` apre la finestrella "Inserisci il codice per salvare" e
    poi ripete la richiesta. "Annulla" non salva.

## Più avanti (piani 3 e 4)
- L'iPhone, al collegamento con il QR, chiede lo stesso codice.
- La sincronizzazione porta sull'iPhone verifiche e chiave delle copie. Cambiare il codice su uno lo
  cambia sull'altro.
- Sull'iPhone, Face ID vale come codice, anche per le conferme.

## Lasciato al costruttore
I testi esatti, l'aspetto della schermata di blocco (colori e stile del programma) e il punto preciso del
pulsante "Blocca" nella barra laterale.
