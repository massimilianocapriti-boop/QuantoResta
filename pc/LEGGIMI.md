# Quanto Resta per Windows

Il programma ti dice quanto ti resta da spendere fino a fine mese e dove vanno i soldi.
Gira solo sul tuo PC: nessun account, nessun dato su internet.

## Come si apre

- Dal menu Start o dal desktop: **Quanto Resta**.
- Si avvia da solo quando accendi il PC e resta vicino all'orologio (la moneta con l'euro).
  Doppio clic sulla moneta, oppure clic destro → **Apri Quanto Resta**. Per chiuderlo del tutto: clic destro → **Esci**.
- La finestra è una pagina di Edge senza barra degli indirizzi. Se chiudi la finestra il programma
  continua a lavorare vicino all'orologio: legge le buste paga e fa le copie di sicurezza.

## Il codice di sblocco

- La prima volta che apri la finestra scegli un **codice di 6 cifre** (quelli troppo facili, come
  123456 o 111111, non vanno bene). Sarà lo stesso anche sull'iPhone.
- Subito dopo compare il **codice di riserva** (tipo `XXXX-XXXX-XXXX`): scrivilo su un foglio e
  tienilo in un posto sicuro. Serve se dimentichi il codice e per aprire le copie di sicurezza.
- La finestra si blocca da sola dopo **5 minuti** che non la usi, quando blocchi Windows, quando il PC
  va in sospensione e con il pulsante **Blocca** in basso a sinistra. Da bloccata non mostra nessuna cifra.
- Prima di salvare un valore importante (saldi e risparmi, pagamenti e spese fisse, acquisti e vendite,
  la quota da mettere da parte, le impostazioni, e prima di eliminare qualcosa) chiede di nuovo il
  codice. Dopo, per 5 minuti, non lo chiede più. Le spese di tutti i giorni non lo chiedono.
- Dopo 5 codici sbagliati bisogna aspettare: 1 minuto, poi 2, 4… fino a 30 minuti.
- **Ho dimenticato il codice**: dalla schermata di blocco, con il codice di riserva ne scegli uno nuovo.
- In **Impostazioni → Codice di sblocco** puoi cambiare il codice o farti dare un nuovo codice di riserva.
- Senza il codice e senza il codice di riserva le copie di sicurezza non si aprono più: è voluto.

## I saldi dei conti

"Ti restano" è il conto del mese: stipendio meno spese, pagamenti ancora da fare e quota messa da parte.
Non è il saldo della banca. I soldi veri sono nel riquadro **Nei tuoi conti** della Home (mese in corso):
Conto BPER, Carta Nexi, Carta di credito BPER, PayPal, Satispay e Contanti, con il totale **Soldi tuoi oggi**.

- **Imposta i saldi di partenza**: per ogni conto scrivi la cifra che vedi nell'app della banca; per le
  carte quanto devi ancora pagare. Un conto lasciato vuoto non è seguito e si può impostare dopo.
- Da quel giorno ogni spesa, entrata, prelievo o versamento cambia il saldo del conto con cui l'hai fatto.
  I movimenti dei giorni prima non contano.
- **Allinea**, su ogni conto, quando la cifra non torna con la banca. Se mancano soldi puoi dire che sono
  **spese che non hai segnato**: contano nel mese in «Spese non segnate». Oppure che è un'altra cosa:
  cambia solo il saldo.
- **Sposta soldi**: l'addebito della carta sul conto, un prelievo, una ricarica Satispay. L'addebito della
  carta non è una spesa (le spese della carta contano quando le fai); prelievi e ricariche contano come
  spese «da dividere», come sempre.
- Saldi di partenza e Allinea chiedono il codice.

## Come si compila

Serve solo Windows: il compilatore C# è già dentro Windows (.NET Framework 4).

1. Apri PowerShell nella cartella del progetto.
2. Lancia `& .\pc\compila.cmd`.
3. Se Quanto Resta era chiuso, la versione nuova è subito in `pc\bin\QuantoResta.exe`.
   Se era aperto, in alto nella finestra compare **Aggiorna ora**: un clic e si riapre aggiornato.

La prima volta, per avere i collegamenti nel menu Start e sul desktop:
`powershell -ExecutionPolicy Bypass -File .\pc\crea-collegamenti.ps1`

## Dove stanno i dati

| Cosa | Dove |
|---|---|
| I tuoi dati | `%LOCALAPPDATA%\QuantoResta\dati.json` |
| La versione precedente | `%LOCALAPPDATA%\QuantoResta\dati.json.bak` (rifatta a ogni salvataggio) |
| Il registro di quello che fa il programma | `%LOCALAPPDATA%\QuantoResta\registro.txt` |
| Il codice di sblocco (cifrato, non si legge) | `%LOCALAPPDATA%\QuantoResta\codice.json` |
| Il collegamento con l'iPhone (chiave protetta da Windows) | `%LOCALAPPDATA%\QuantoResta\iphone.json` (non va nelle copie di sicurezza: dopo un ripristino si ricollega) |
| Le copie di sicurezza, cifrate | `OneDrive\Documenti\Quanto Resta\Backup\` (una al giorno, tiene le ultime 30) |
| Le buste paga che legge | `OneDrive\Documenti\Buste paga\` (le controlla ogni 10 minuti) |
| Prezzi delle azioni, cambi e valori delle quote | `%LOCALAPPDATA%\QuantoResta\quotazioni.json` (scaricati da internet, vedi Risparmi) |

Per aprire la cartella dei dati scrivi `%LOCALAPPDATA%\QuantoResta` nella barra di Esplora file.

Se `dati.json` si rovina, il programma usa da solo `dati.json.bak` e mette da parte il file rovinato
come `dati.json.rovinato-<data>`, senza cancellarlo.

## Come si ripristina una copia di sicurezza

Le copie sono cifrate con il codice: un altro programma o un'altra persona non le può leggere.
Il programma le fa solo dopo che hai scelto il codice.

1. In Quanto Resta vai in **Impostazioni → Copia di sicurezza → Ripristina una copia**.
2. Scegli il file del giorno in `OneDrive\Documenti\Quanto Resta\Backup\`, per esempio `2026-12-08.json`.
3. Scrivi il codice che avevi quel giorno, oppure il codice di riserva di allora.
4. **Ripristina**. I dati di prima non si perdono: restano accanto ai dati come
   `dati.prima-del-ripristino-<data e ora>.json`.

Anche le copie vecchie, fatte prima del codice e quindi non cifrate, si ripristinano così.

## Le buste paga

Il programma legge da solo i PDF delle buste nella cartella qui sopra e mette il netto come entrata.
Il netto con valuta dal 25 in poi conta per il mese dopo (lo stipendio di fine novembre è per dicembre).
Per leggere i PDF usa `pdftotext`, che arriva con Git per Windows. Se manca, le buste non vengono lette.

## Risparmi

Nel menu a sinistra, sotto **Risparmi**, c'è una voce per ogni fondo pensione, polizza o investimento,
più la voce **Azioni**. Cliccando su **Risparmi** vedi il totale e tutte le voci insieme.

- **Fondi e polizze.** Si aggiungono con **+ Aggiungi**, copiando dal sito la data, quanto hai versato
  in tutto e quanto vale. Poi, quando vuoi, **Aggiorna il valore**. Il guadagno confronta valore e
  versato alla stessa data.
  - Se scrivi come il fondo compare nella busta paga, il programma legge da solo dalle buste i tuoi
    contributi, quelli dell'azienda e il TFR. Se cambi quel testo, rilegge le buste già lette.
  - Se il fondo pubblica il valore della quota, scegli **Quote × valore pubblico** e incolla
    l'indirizzo della pagina: il valore si calcola da solo, quote per valore della quota.
  - Un movimento «messo da parte» si può collegare a un risparmio dalla sua scheda: conta nel versato.
- **Conti deposito e libretti.** Si aggiungono con **+ Aggiungi** → **Conto deposito o libretto**: scrivi
  quanto ci hai messo in tutto e il saldo, poi ogni tanto **Aggiorna il saldo** copiandolo dall'app della
  banca. Il guadagno sono gli interessi.
  Se scrivi l'**interesse annuo lordo** del contratto, il saldo cresce da solo ogni giorno (tolto il 26%
  di tasse) e si legge «stimato»; quando copi il saldo vero dalla banca, la stima riparte da lì.
- **Azioni.** Si aggiungono con **Aggiungi azione**: cerchi il titolo per nome o sigla e scrivi il primo
  acquisto (quantità e quanto hai pagato in euro, commissioni comprese). Gli altri acquisti, le vendite
  e un prezzo scritto a mano si aggiungono dalla riga del titolo. I titoli in altre valute si
  convertono in euro con il cambio della Banca Centrale Europea.

**Cosa va su internet.** Solo la sigla del titolo (prezzi da Yahoo Finance), il testo che scrivi
nella ricerca dei titoli, la valuta (cambi della Banca Centrale Europea) e la pagina pubblica del
fondo con il valore della quota. Mai le tue quantità, i tuoi importi o altri tuoi dati. Il programma
non entra nei siti dei fondi con le tue credenziali: i valori di fondi e polizze li copi tu.

**Quando.** Ogni 10 minuti il programma controlla: chiede un prezzo se quello che ha è più vecchio di
4 ore, la storia mese per mese una volta alla settimana, il valore della quota una volta al giorno.
**Aggiorna prezzi** li chiede subito. Senza internet restano gli ultimi prezzi.

**Dove stanno.** In `quotazioni.json`, accanto ai dati. Non contiene niente di tuo e non va nelle
copie di sicurezza: se lo cancelli, il programma lo riscarica.

## L'iPhone

L'app per iPhone passa al PC le spese segnate sul telefono e riceve il riepilogo del mese, solo sul
Wi-Fi di casa e cifrate con la chiave del collegamento. Non c'è nessun server in mezzo.

- **Collegare.** Dal menu dell'icona vicino all'orologio → **Collega iPhone**, oppure Impostazioni → iPhone →
  "Collega iPhone". Compare un QR: sull'iPhone apri Quanto Resta, tocca "Collega il PC" e inquadralo.
  Per collegare e per scollegare serve il codice di sblocco, perché il QR contiene la chiave.
  "Mostra un codice nuovo" cambia la chiave: l'iPhone collegato prima va ricollegato.
- **La porta.** Il PC ascolta l'iPhone sulla porta **47818**, solo quando un iPhone è collegato.
  La prima volta Windows chiede il permesso del firewall: scegli **solo reti private**.
- **Il PC si fa trovare** con Bonjour (`_quantoresta._tcp`): se il router gli dà un indirizzo nuovo,
  l'iPhone lo ritrova da solo.
- **Se l'iPhone non trova il PC:**
  1. il PC e l'iPhone devono essere sulla stessa rete Wi-Fi di casa;
  2. sul PC, Quanto Resta deve essere aperto (l'icona vicino all'orologio);
  3. nel firewall di Windows ("Consenti un'app attraverso Windows Firewall") Quanto Resta deve avere la
     spunta su **Privata**;
  4. sull'iPhone, in Impostazioni → Privacy e sicurezza → Rete locale, Quanto Resta deve essere acceso;
  5. se non basta, su "Collega iPhone" ricollega con un QR nuovo.

## Per chi sviluppa

- Test della logica: `& .\pc\test\compila-test.cmd` (da PowerShell).
- Test delle funzioni della pagina: `node --test pc/test/js/`.
- I casi di calcolo condivisi con l'app iPhone sono in `fixtures/calcolo/` (vedi il loro LEGGIMI).
- Il programma risponde solo su `127.0.0.1:47816` e solo alle richieste della sua finestra.
  Senza la sessione aperta con il codice (cookie `qr-sessione`) risponde solo "bloccato".
- Con la variabile d'ambiente `QUANTORESTA_SENZA_RETE=1` il programma non va su internet (la usano le prove).
- Con `QUANTORESTA_PROVA=1` non fa copie di sicurezza e risponde su `127.0.0.1:47817`: la finestra vera
  non parla mai con un programma di prova. La porta per l'iPhone diventa `127.0.0.1:47819` (niente
  firewall e niente annuncio Bonjour) e il collegamento sta in `iphone-prova.json`.
- Il QR si disegna con `web/qrcode.js`, la libreria qrcode-generator 1.4.4 di Kazuhiko Arase (licenza MIT),
  copiata senza modifiche dal pacchetto npm.
- La porta per l'iPhone risponde solo a `POST /iphone` con una busta AES-256-GCM (vedi
  `fixtures/iphone/LEGGIMI.md`); a tutto il resto risponde 400 senza corpo.
