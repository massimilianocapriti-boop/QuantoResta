# App iPhone "compagna" del PC — progetto

Data: 13/12/2026. Strada scelta dall'utente: "inizia con la parte A, ma quasi sicuramente passeremo
alla B". Completa il progetto principale (`2026-12-08-quanto-resta-design.md`, §6, §7, §11): dove
questo documento non dice niente, vale quello.

## Perché

L'utente usa Quanto Resta davvero dal 1° gennaio 2027. Il programma per il PC fa già tutti i conti,
ma le spese con la carta vanno scritte a mano. Nexi manda un SMS a ogni pagamento: l'app per iPhone
deve trasformare quegli SMS in spese senza che l'utente faccia niente. Deve anche fargli vedere fuori
casa quanto gli resta e fargli segnare in pochi secondi una spesa in contanti.

## Strade considerate

| Strada | Pro | Contro |
|---|---|---|
| **A. App compagna** (scelta) | I conti restano sul PC; pronta in circa una settimana | Fuori casa le cifre sono una stima fino al ritorno sul Wi-Fi; si modifica quasi tutto dal PC |
| B. App completa (progetto principale) | Tutto anche sul telefono, sincronizzazione nei due sensi | 3-4 settimane; per il 1° gennaio non è pronta |
| C. Solo Comandi rapidi che scrivono gli SMS in un file di iCloud Drive, letto dal PC | Nessuna app | Serve iCloud per Windows, i dati passano dal cloud, sul telefono non si vede niente. Scartata |

La A è il primo pezzo della B: stesso modello dei dati, stesso collegamento cifrato, stessi
identificativi. La B aggiungerà i calcoli sul telefono e lo scambio nei due sensi, senza rifare la A.

## Obiettivi

1. **Le spese Nexi dagli SMS**, senza aprire l'app: un'automazione dei Comandi rapidi passa il testo
   dell'SMS all'app.
2. **"+ Spesa" in pochi secondi**: contanti, carta (Bancomat BPER, Credito BPER, Nexi), Satispay,
   oppure un'entrata.
3. **Vedere sull'iPhone** quello che il PC ha calcolato all'ultimo collegamento:
   - "Ti restano", con i giorni e gli euro al giorno;
   - i quattro riquadri: Già spesi, Ancora da pagare, Messi da parte, Ti restano;
   - "Nei tuoi conti";
   - le ultime spese.

   A queste cifre si tolgono le spese segnate dopo sul telefono.
4. **Le spese passano al PC sul Wi-Fi di casa**, cifrate, senza server, appena il telefono trova il PC.
5. **Lo stesso codice di sblocco del PC**, con Face ID facoltativo.

## Cosa non fa (nella A)

- Risparmi, Pagamenti, Anno, Impostazioni del programma: restano sul PC.
- Modificare dal telefono una spesa già passata al PC, Sposta soldi, Allinea, saldi di partenza:
  si fanno sul PC (arriveranno con la B).
- Importare file delle banche: lo fa il PC (piano 2).
- Leggere le notifiche di BPER o Satispay: si aggiunge quando l'utente manda degli esempi e se iOS lo
  permette.
- Apple Watch, widget.

## Cosa la farebbe fallire anche se "funziona"

- **Una spesa contata due volte:** per esempio lo stesso SMS arrivato due volte, o lo stesso invio ripetuto
  perché la risposta del PC si è persa.
- **Una spesa persa:** segnata fuori casa e mai arrivata al PC, oppure rifiutata dal PC senza dirlo.
- **Cifre vecchie mostrate come fresche:** accanto alle cifre c'è sempre "Aggiornato dal PC alle
  21:04" oppure "Stima: 2 spese non ancora sul PC".
- **Dati su server di terzi:** niente iCloud Drive per i dati. È ammesso il normale backup dell'iPhone
  (progetto principale §4).
- **Qualcuno sulla stessa rete che legge o manda spese al PC:** il PC accetta solo messaggi cifrati
  con la chiave del collegamento.

## Come è fatta

### Pezzi

- **iPhone:** app SwiftUI. La logica pura sta nel pacchetto Swift `QuantoRestaCore`, testato su Linux:
  - modello `Movimento` con lo stesso JSON del PC;
  - lettura degli SMS;
  - stima sul telefono;
  - busta cifrata;
  - lettura del riepilogo.

  Si compila su GitHub Actions e si installa con TestFlight, come RitmoCoach (skill
  `app-iphone-watch-senza-mac`: XcodeGen, firma manuale, bundle nel segreto `APP_BUNDLE_ID`, iOS 17
  come minimo). Cartella `ios/` nel repository.
- **PC:** una seconda porta di ascolto, solo per l'iPhone (progetto principale §7.3). Poi l'annuncio
  Bonjour e la pagina "Collega iPhone".

### Collegamento, la prima volta

Come il progetto principale §7.1:

1. Sul PC, da "Collega iPhone" nel menu dell'icona o da Impostazioni → iPhone, compare un QR. Contiene:
   - versione;
   - nome e identificativo del PC;
   - indirizzi IP locali e porta;
   - una chiave casuale da 32 byte.
2. Sull'iPhone, al primo avvio, "Collega il PC" apre la fotocamera e legge il QR. La chiave va nel
   Portachiavi, solo su questo dispositivo.
3. "Scollega" sul PC cambia la chiave. I dati restano su tutti e due.

### Trovarsi in rete

- Il PC si annuncia con Bonjour (`_quantoresta._tcp`).
- L'iPhone prova prima l'ultimo indirizzo che ha funzionato, poi Bonjour, poi gli indirizzi del QR.
- Info.plist: `NSLocalNetworkUsageDescription`, `NSBonjourServices`, `NSCameraUsageDescription`.
- Porta per l'iPhone: 47818, oppure 47819 con `QUANTORESTA_PROVA=1`. Ascolta su tutte le schede
  di rete.
- Alla prima apertura Windows chiede il permesso del firewall: **solo reti private**.

### Busta cifrata

- Ogni richiesta e ogni risposta è un JSON cifrato con **AES-256-GCM**, con la chiave del collegamento
  e un nonce casuale da 12 byte.
- Dentro ci sono:
  - l'identificativo del dispositivo;
  - l'ora in millisecondi;
  - un contatore che cresce a ogni richiesta.
- Il PC rifiuta:
  - un'ora lontana più di 5 minuti dalla sua;
  - un contatore non più grande dell'ultimo visto da quel dispositivo;
  - una busta che non si apre.

  In questi casi non dice perché: risponde solo con un errore generico.
- La risposta ripete il contatore della richiesta.
- **Un caso di prova comune** in `fixtures/iphone/busta.json` (chiave, nonce, testo, cifrato atteso) fa
  sì che C# e Swift cifrino nello stesso modo.

### Scambio

È sempre l'iPhone a chiamare:
- all'apertura e quando l'app torna in primo piano;
- dopo ogni spesa nuova, con un breve ritardo;
- tirando giù la schermata;
- se iOS lo concede, ogni tanto in background.

- **Richiesta:**
  - le spese nuove o cambiate sul telefono e non ancora confermate dal PC, con il loro `id` (UUID),
    `modificato` e `dispositivo`;
  - la richiesta del riepilogo.
- **Il PC, per ogni spesa:**
  - **`id` nuovo:** la controlla con le stesse regole di `POST /api/movimenti` e la salva;
  - **`id` già salvato con lo stesso contenuto:** la conta come ricevuta, senza salvarla di nuovo.
    Così ripetere un invio non crea doppioni;
  - **`id` già salvato, cambiato sul telefono prima della conferma:** vince il `modificato` più
    recente, con la regola di fusione del progetto principale §7.3.

  `fonte` è `iphone` o `sms`. Le spese dal telefono non chiedono il codice di conferma: sono spese di
  tutti i giorni, come sul PC.
- **Risposta:**
  - `ricevuti`: gli `id` salvati;
  - `rifiutati`: per ciascuno l'`id` e il messaggio d'errore;
  - il **riepilogo**.

  Il telefono segna le spese ricevute come "sul PC". Le rifiutate le mostra in cima, "Da controllare",
  con il messaggio: non le cancella mai da solo.
- **Riepilogo:**
  - il mese in corso, con gli stessi numeri della Home del PC;
  - i saldi di "Nei tuoi conti";
  - le ultime 30 spese del mese;
  - le categorie;
  - i conti;
  - quanto resta "da dividere" dei prelievi e delle ricariche Satispay;
  - la verifica del codice: sale, iterazioni, verifica;
  - il nome del PC e l'ora del riepilogo.

  Il riepilogo contiene solo il mese in corso. Niente risparmi, buste paga o altro.

### Stima sul telefono

Le cifre mostrate sono quelle del riepilogo, corrette con le spese del telefono non ancora comprese:

- **una spesa con la carta** toglie l'importo da "Ti restano" e da "Già spesi". Se il conto ha un
  saldo seguito, cambia il saldo come fa `Saldi.Effetto` sul PC;
- **una spesa in contanti o con Satispay** consuma prima quello che resta "da dividere" di quel
  portafoglio, e toglie da "Ti restano" solo la parte che avanza. È la stessa regola del PC: il
  prelievo conta già come spesa;
- **un'entrata** si aggiunge.

Una riga lo dice sempre: "Stima: 2 spese non ancora sul PC". Al collegamento successivo il riepilogo
del PC prende il posto della stima.

Se il mese cambia prima di un collegamento, il telefono mostra il mese vecchio con l'avviso "Dati di
dicembre: collegati al Wi-Fi di casa per il mese nuovo". Le spese nuove si segnano lo stesso.

### SMS Nexi

- **L'automazione dei Comandi rapidi.**
  - Trigger "Messaggio", con "il messaggio contiene" una parola fissa degli SMS Nexi.
  - Azione dell'app "Segna spesa da SMS", con il testo del messaggio.
  - Impostata su "Esegui subito".

  L'app mostra i passi per iOS 27 in Impostazioni → SMS delle carte.
- **L'azione gira senza aprire l'app e anche con l'app bloccata**, perché non mostra dati. Legge:
  - importo;
  - esercente;
  - data e ora.

  Le ultime cifre della carta non si salvano.
- **Che spesa crea:** `tipo` spesa, `conto` nexi, `provvisorio` vero, `fonte` sms, senza categoria (va
  in "Da sistemare").
  - `chiave` = impronta del testo dell'SMS: lo stesso SMS arrivato due volte crea una spesa sola.
  - Quando arriverà l'estratto Nexi, la spesa provvisoria si unirà alla riga importata (progetto
    principale §8.3, piano 2).
- **Un SMS che non si riesce a leggere** non diventa mai una spesa con un importo inventato. Resta
  come "SMS da controllare", con il testo, e l'utente scrive l'importo a mano.
- **Il formato** (visto su SMS veri il 13/12/2026; qui e nei test solo esempi inventati):
  `Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay`
  - il mittente è un numero: l'automazione filtra con "il messaggio contiene" `richiesta autorizzazione`;
  - importo con il punto per i decimali; si accettano anche le migliaia (`1234.56`, `1,234.56`, `1.234,56`);
  - data `gg/mm` senza anno e ora `hh.mm`: l'anno è quello del giorno in cui arriva l'SMS, o l'anno prima se
    la data verrebbe dopo oggi;
  - l'esercente è la prima parte dopo l'ora, senza il codice numerico del terminale in fondo; la seconda
    parte (città o sito) va nella descrizione dopo l'esercente, non nei test con valori veri;
  - le ultime cifre della carta non si salvano;
  - un SMS Nexi di altro tipo (negata, storno, rimborso) va in "da controllare".

### Codice e Face ID

- **Prima del collegamento** l'app mostra solo "Collega il PC". Gli SMS che arrivano intanto si
  conservano.
- **Il codice viene dal PC.** Dopo il collegamento il telefono conosce la verifica del codice: PBKDF2-SHA256
  con le iterazioni e la verifica HMAC che usa il PC (spec codice-sblocco).
  - **Quando si chiede:** all'apertura dell'app e dopo 5 minuti in background.
  - **Face ID:** si attiva da Impostazioni, dopo aver scritto il codice una volta.
  - **Tentativi sbagliati:** dal quinto errore di fila un'attesa di 60 secondi, che raddoppia a ogni errore, come sul PC.
- **Il codice si cambia solo sul PC.** Il telefono lo riceve al collegamento successivo. Se lo
  dimentica: lo cambia sul PC con il codice di riserva, poi si collega.
- **Il pulsante a occhio** nasconde gli importi, come sul PC.
- **Dove stanno i dati sul telefono:**
  - le spese e il riepilogo in un file dell'app, con la protezione dati di iOS;
  - la chiave nel Portachiavi, solo su questo dispositivo: su un iPhone nuovo si ricollega.

### Schermate

Tre schede in basso: **Mese**, **Spese**, **Impostazioni**. Colori e scritte come sul PC.

```
  Dicembre 2026            👁
  ┌───────────────────────────┐
  │ Ti restano     1.234,50 € │
  │ 19 giorni · 64,97 €/giorno│
  └───────────────────────────┘
  Già spesi           −812,00 €
  Ancora da pagare    −120,00 €
  Messi da parte      −200,00 €

  Nei tuoi conti
  BPER                  843,50 €
  Nexi                 −72,99 €  da pagare
  Contanti              80,00 €
  Soldi tuoi oggi      885,51 €

  Aggiornato dal PC alle 21:04
  Stima: 2 spese non ancora sul PC

        [ + Spesa ]
```

- **Spese:** le ultime spese, cioè quelle del riepilogo più quelle del telefono.
  - In cima: "Da controllare" (rifiutate dal PC, SMS non letti).
  - Le spese del telefono hanno l'etichetta "sul telefono" finché il PC non le conferma.
  - Una spesa del telefono non ancora confermata si modifica o si elimina; dopo, solo dal PC.
- **+ Spesa:**
  - importo con il tastierino;
  - le categorie più usate per prime;
  - il modo: Contanti, Carta (Bancomat BPER, Credito BPER, Nexi), Satispay, Entrata;
  - la data, oggi se non si cambia, e una nota facoltativa.

  Con la carta la spesa è provvisoria.
- **Impostazioni:**
  - PC collegato, con l'ultimo collegamento, "Collega ora" e "Scollega";
  - Face ID e "Blocca ora";
  - "SMS delle carte", con i passi dell'automazione e "Prova con un SMS di esempio".

### Sul PC

- **La porta per l'iPhone, l'annuncio Bonjour e la chiave del collegamento.** La chiave è protetta con
  DPAPI come quella del codice. Ci sono anche gli ultimi contatori per dispositivo.
- **"Collega iPhone"** nel menu dell'icona e in Impostazioni → iPhone, con:
  - il QR;
  - l'ultimo contatto ("Ultimo collegamento: oggi alle 21:04");
  - "Scollega", che chiede il codice.
- **Le spese arrivate dal telefono** si vedono come le altre, con la loro fonte.
- **La copia di sicurezza non contiene la chiave del collegamento:** dopo un ripristino si ricollega.

### Verso la B

La B aggiungerà:
- i calcoli in Swift, provati con gli stessi `fixtures/calcolo`;
- lo scambio di tutti i dati con `seq` e la regola di fusione: il modello del PC ha già `id`,
  `modificato`, `dispositivo`, `eliminato` e `seq`;
- le altre schermate.

Busta, collegamento e modello dei dati restano quelli della A.

## Prove

- **PC (test C#):**
  - busta: il caso comune, il rifiuto di ora e contatore, una busta toccata;
  - ricezione: una spesa nuova, lo stesso invio ripetuto, una spesa non valida rifiutata con il
    messaggio;
  - riepilogo: i numeri uguali a quelli della Home;
  - porta: con `QUANTORESTA_PROVA` è 47819.
- **Un finto iPhone sul PC**, uno script con la stessa busta, che fa tutto lo scambio con il
  programma di prova. Si lancia con `esegui-prova.ps1`.
- **Prova della finestra:** la pagina "Collega iPhone", con il QR e "Scollega".
- **iPhone (`swift test` su Linux):**
  - SMS inventati;
  - il caso comune della busta;
  - la stima, compreso il caso contanti oltre il "da dividere";
  - la lettura del riepilogo.
- **Prova vera:** a casa, con la prima versione TestFlight. Si provano il collegamento, una spesa a
  mano, un SMS di prova e il PC spento ("le spese partono appena sei a casa").

## Cosa serve dall'utente

- Il testo di uno o due SMS Nexi, con le cifre cambiate ma la stessa forma: virgole e punti come sono.
- I passi sui siti Apple, guidati: un identificativo nuovo, il profilo, l'app in App Store Connect,
  i segreti su GitHub. Il certificato è quello di RitmoCoach.
- Su "Consenti" al firewall di Windows e ai permessi dell'iPhone (rete locale, fotocamera).
- Creare l'automazione dei Comandi rapidi seguendo i passi nell'app.

## Lasciato a chi costruisce

- Il formato del file sul telefono, purché la stessa spesa resti con lo stesso `id`.
- Il modo di generare il QR sul PC.
- La lettura esatta degli SMS, dopo aver visto gli esempi.
- L'ordine delle categorie suggerite e i dettagli grafici, seguendo i colori del PC.
