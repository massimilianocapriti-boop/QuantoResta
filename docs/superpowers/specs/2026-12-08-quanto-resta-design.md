# Quanto Resta — progetto

Data: 2026-12-08. Stato: **approvato dall'utente il 2026-12-08** ("faremo modifiche in corso").

## 1. Perché

L'utente vuole **capire dove vanno i suoi soldi, per trovare dove risparmiare, e sapere quanto gli resta a fine mese**. Lo vuole usare **dall'iPhone e dal PC Windows**, con gli stessi dati.

Il modello è **FineMese** (app Android con il pezzo "FineMese Web" per Windows, sincronizzati sul Wi-Fi di casa, senza account e senza server). L'utente ha un iPhone, quindi FineMese non lo può usare. Da FineMese prendiamo l'idea, non il nome né l'aspetto.

L'utente non è un programmatore e scrive in italiano: l'app è tutta in italiano, e anche le istruzioni che gli diamo.

## 2. Obiettivi

1. **"Ti restano X €"**: una previsione di quanto resta da spendere fino alla fine del mese, già dai primi giorni del mese.
2. **Dove vanno i soldi**: le spese divise per categoria, e il confronto con i mesi precedenti, così salta all'occhio la categoria che cresce.
3. **Paga prima te stesso**: una quota da mettere da parte ogni mese, tolta subito dal "ti restano"; mese per mese si vede quanto si è risparmiato davvero.
4. **Rate e contratti**: i pagamenti che si ripetono, con importo e scadenza; quelli non ancora arrivati entrano nel conto di fine mese.
5. **Spese quasi senza scriverle**: le spese con carta, bancomat, PayPal e Satispay arrivano dai file della banca, di Nexi, di PayPal e (se si può) di Satispay; a mano si segnano solo i contanti. **Ogni settimana un promemoria** ricorda di importare i file (richiesta dell'utente).
6. **iPhone e PC con gli stessi dati**, sincronizzati sul Wi-Fi di casa, senza account e senza server di terzi.

## 3. Cosa non fa (per ora)

- Patrimonio: fondo pensione, azioni, saldi dei conti. Verrà dopo, come progetto a parte. I trasferimenti verso gli altri conti dell'utente si riconoscono (§8.3) ma non si segue il saldo di quei conti.
- Scaricare da solo i movimenti dalla banca (open banking): niente, l'utente scarica i file a mano.
- Sincronizzazione fuori casa o via internet.
- Più persone: il conto e le carte li usa **solo l'utente**.
- Budget per categoria con avvisi, previsioni annuali, widget, Apple Watch, Android, pubblicazione sull'App Store.

## 4. Cosa la farebbe fallire anche se "funziona"

- **Contare due volte gli stessi soldi.** È l'errore peggiore: il "ti restano" sarebbe sbagliato e l'utente smetterebbe di fidarsi. I casi da coprire sono in §8.
- Dover scrivere a mano ogni spesa con la carta.
- I dati finanziari su server di terzi. Sono ammessi solo il normale backup dell'iPhone su iCloud e la copia di sicurezza su OneDrive (§10).
- Dati personali veri (movimenti, buste paga, IBAN, percorsi del PC) nel repository, che è pubblico.

## 5. Strade considerate

| Strada | Pro | Contro |
|---|---|---|
| 1. Pagina online di Claude con database (come "Spese di casa") | Stessi dati ovunque subito, niente passi Apple | Dati sul server di Claude; non può leggere il netto da un'altra pagina |
| 2. Sezione "Soldi" dentro la pagina "Straordinari, ferie, par e pensione" | Netto previsto automatico, tutto in un posto | Dati sul server di Claude; pagina più pesante |
| **3. App vera per iPhone + programma per Windows, sincronizzati sul Wi-Fi di casa** | Dati solo sui dispositivi dell'utente, app vera sull'iPhone, funziona senza internet | Molto più lavoro; build TestFlight da rinnovare ogni 90 giorni; la sincronizzazione va costruita |

**Scelta dell'utente: la 3, con sincronizzazione sul Wi-Fi come FineMese.**

## 6. Come è fatto

### 6.1 Pezzi

- **App iPhone** (SwiftUI). Si compila su GitHub Actions e si installa con TestFlight, con lo stesso metodo di RitmoCoach (skill `app-iphone-watch-senza-mac`: XcodeGen, firma manuale, runner `xcode-27`). La logica (calcolo del mese, confronti, fusione della sincronizzazione) sta in un pacchetto Swift `QuantoRestaCore`, testato su Linux.
- **Programma Windows** `QuantoResta.exe`, fatto come `CalendarioFerie.exe`: C# compilato con il `csc` di .NET Framework 4 (niente da installare; `dotnet` non c'è), interfaccia in HTML/JS mostrata in una finestra di Edge `--app`. Parte all'accesso a Windows e resta come icona vicino all'orologio (menu: Apri, Collega iPhone, Esci).
- **Un solo repository GitHub** `QuantoResta`, **pubblico** come RitmoCoach (minuti macOS gratuiti). Dentro ci sono solo codice e dati inventati.

### 6.2 Dove stanno i dati

- **iPhone**: file locale dell'app, niente iCloud Drive. Il formato lo decide chi costruisce: i volumi sono piccoli, poche migliaia di movimenti l'anno.
- **PC**: `%LOCALAPPDATA%\QuantoResta\dati.json`, con una copia `.bak` a ogni salvataggio, come il calendario ferie.
- Il PC ha **sempre la copia completa**. Se l'utente cambia iPhone, ricollega e ritrova tutto.

### 6.3 Riservatezza

- iPhone: Face ID per aprire l'app, attivabile dalle impostazioni (spento all'inizio).
- Su tutti e due: un pulsante a occhio che nasconde gli importi in euro, come nella pagina degli straordinari. La scelta resta salvata su ogni dispositivo.
- PC: nessuna password in più, basta l'accesso a Windows.

## 7. Sincronizzazione sul Wi-Fi di casa

### 7.1 Collegamento la prima volta
1. Sul PC: "Collega iPhone". Compare un codice QR con nome del PC, identificativo del PC, indirizzi IP locali, porta e una **chiave casuale da 32 byte**.
2. Sull'iPhone: Impostazioni → Collega il PC → inquadra il QR. La chiave va nel Portachiavi dell'iPhone.
3. "Scollega" sul PC cambia la chiave: l'iPhone non può più sincronizzare finché non ricollega. **I dati restano su tutti e due**, a differenza di FineMese che cancella la copia del PC: qui il PC è la copia di sicurezza.

### 7.2 Trovarsi in rete
- Il PC si annuncia con **Bonjour** (`_quantoresta._tcp`, dalla funzione `DnsServiceRegister` di Windows); l'iPhone lo cerca con `NWBrowser`. Info.plist: `NSBonjourServices` e `NSLocalNetworkUsageDescription`. Non serve il permesso speciale "multicast" di Apple.
- Ripiego: gli ultimi indirizzi IP che hanno funzionato, poi quelli del QR.
- Al primo avvio Windows chiede di consentire il programma nel firewall: **solo reti private**.

### 7.3 Scambio
- È sempre **l'iPhone a cercare il PC**: iOS non può restare in ascolto in background. Si sincronizza all'apertura dell'app, quando torna in primo piano, dopo ogni modifica (con un breve ritardo) e tirando giù l'elenco. Se iOS lo concede, anche ogni tanto in background (`BGAppRefreshTask`).
- Il PC ha due porte di ascolto distinte:
  - l'**interfaccia locale**, solo da `127.0.0.1`;
  - la **porta per l'iPhone**, sulla rete. Accetta solo messaggi cifrati con **AES-256-GCM**, con la chiave del QR e un nonce casuale per ogni messaggio. Ogni messaggio porta un'ora e un contatore, così chi lo registra non può rimandarlo. Sull'iPhone si usa CryptoKit, sul PC l'AES-GCM di Windows (BCrypt) chiamato da C#.
- **Regola di fusione.** Ogni elemento salvato ha:
  - `id` (UUID);
  - `modificato` (millisecondi UTC);
  - `dispositivo`;
  - `eliminato` (sì/no: un elemento cancellato resta come "lapide").

  Vince la modifica più recente. A parità di ora vince l'identificativo del dispositivo più alto in ordine alfabetico.
- **Protocollo.** Il PC numera in ordine ogni modifica che salva (`seq`). L'iPhone ricorda l'ultimo `seq` ricevuto e tiene la coda delle modifiche non ancora mandate. Una richiesta contiene "le mie modifiche + dammi tutto dopo seq N". Il PC fonde, risponde con le modifiche dopo N e con il nuovo `seq`, e l'iPhone fonde con la stessa regola.
- Sull'iPhone una riga dice lo stato: "Sincronizzato con il PC alle 21:04" oppure "PC non raggiungibile — le modifiche partono appena sei a casa".

## 8. Da dove arrivano i soldi

### 8.1 Conti
| Conto | Cos'è | Da dove arrivano i movimenti |
|---|---|---|
| BPER conto corrente | stipendio in entrata; bancomat, bonifici, addebiti in uscita | file dei movimenti scaricato da BPER Smart Web |
| Carta BPER | bancomat sul conto | è già nei movimenti del conto |
| Nexi | carta di credito, addebito unico mensile sul conto BPER | file dei movimenti della carta scaricato da nexi.it |
| PayPal | acquisti online, pagati con la carta BPER o con Nexi; l'utente usa anche **"Paga in 3 rate"** | file "attività" scaricato da paypal.com (CSV) |
| Satispay | pagamenti dal saldo Satispay, ricaricato dal conto BPER | file dei movimenti, se l'app lo permette (non ho trovato conferme per i privati); altrimenti solo le ricariche su BPER |
| Altri conti dell'utente | dove l'utente **sposta i soldi che mette da parte** | solo i bonifici in uscita e in entrata sul conto BPER |
| Contanti | prelievi al bancomat; spese a mano | prelievi dal conto BPER; spese dall'iPhone o dal PC |

**I formati dei file non si conoscono ancora.** Non ho trovato una conferma che BPER Smart Web esporti in Excel o CSV. Per Nexi un sito parla di PDF, Excel o testo. Non so come compaia "Paga in 3 rate" nel file di PayPal, né se Satispay dia un file ai privati.

**Primo passo del lavoro:** l'utente scarica un file di prova da BPER, uno da Nexi e uno da PayPal. Il file di PayPal deve coprire un periodo con almeno un acquisto "Paga in 3 rate". Se l'app di Satispay lo permette, scarica anche quello. Indica poi quali sono i suoi altri conti, cioè l'intestatario o l'IBAN come compaiono nei bonifici. Questi dati restano solo sui dispositivi, mai nel repository.

Poi si scrive un lettore per ciascun file e si fanno i test con file **inventati** nello stesso formato. Se BPER dà solo PDF, si legge con `pdftotext` di Git (`C:\Program Files\Git\ucrt64\bin\pdftotext.exe`; l'opzione `-table` funziona, provata sulle buste paga).

### 8.2 Importare
- Si importa **sul PC**: trascinando il file nella finestra o con un pulsante. Prima di salvare compare un riepilogo: "32 nuovi, 18 già presenti, 4 da sistemare".
- **Doppioni**: se l'utente scarica periodi che si sovrappongono, i movimenti già presenti vengono saltati. Un movimento si riconosce dalla fonte, dalla data, dall'importo e dalla descrizione normalizzata. Due righe identiche nello stesso giorno restano due movimenti distinti, numerate in ordine.

### 8.3 Non contare due volte gli stessi soldi
| Caso | Regola |
|---|---|
| Addebito mensile di Nexi sul conto BPER | è un **giroconto**, non una spesa: le spese vere arrivano dal file Nexi |
| Riga "PayPal" su BPER o su Nexi | si **unisce** alla riga di PayPal con lo stesso importo, a ±5 giorni. Il nome del negozio viene da PayPal. La spesa si conta una volta sola, con la data dell'acquisto |
| Riga di PayPal arrivata prima di quella della carta | resta in attesa; si unisce quando arriva la riga della carta. Nel frattempo conta come spesa una volta sola |
| Ricariche e finanziamenti dentro il file PayPal | si ignorano |
| Stipendio sul conto BPER | si **unisce** all'entrata letta dalla busta paga (§8.5), stesso importo, a ±3 giorni |
| Spesa con la carta segnata a mano sull'iPhone ("provvisoria") | si unisce al movimento importato con lo stesso importo a ±3 giorni. Se i candidati sono più di uno, il PC chiede quale |
| Rimborso o storno | entrata nella categoria della spesa originale: abbassa le spese di quella categoria |
| Bonifico verso un altro conto dell'utente | **messo da parte**, non spesa (§9.1) |
| Bonifico da un altro conto dell'utente verso BPER | **preso dai risparmi**, non entrata: riduce quanto messo da parte nel mese |
| "Paga in 3 rate" di PayPal | l'acquisto è **un pagamento a rate**, non una spesa intera. Ogni rata conta come spesa nel mese in cui viene addebitata, nella categoria dell'acquisto. Le rate future compaiono in "ancora da pagare" nei loro mesi, come le altre rate (§9.3). Le righe delle rate sulla carta o su BPER si uniscono alla rata attesa, per non contare due volte |
| Prelievo al bancomat | conta come **spesa** nella categoria "Contanti (da dividere)". Le spese in contanti segnate a mano non si aggiungono: spostano quella cifra dal "da dividere" alla loro categoria. Se in un mese le spese a mano superano i prelievi, si scala dal residuo dei mesi prima; quello che resta oltre conta come spesa nuova. Così il "ti restano" non è mai troppo alto quando ci si dimentica di segnare qualcosa |
| Ricarica Satispay da BPER | stessa regola dei contanti: spesa in "Satispay (da dividere)". Se c'è il file di Satispay, i pagamenti lì dentro la dividono per categoria |

Le spese con la carta di credito contano **nel mese in cui si fanno**, non in quello dell'addebito.

### 8.4 Categorie
- Elenco iniziale, modificabile: Spesa alimentare, Ristoranti e bar, Bollette, Casa, Auto e carburante, Trasporti, Salute, Abbigliamento, Tecnologia, Abbonamenti, Svago e viaggi, Regali, Tasse e commissioni, Altro.
- **Il programma impara.** Quando l'utente sceglie una categoria per un negozio nuovo, nasce una regola "testo del negozio → categoria", e le volte dopo la categoria viene messa da sola. Si parte con regole già pronte per i negozi italiani più comuni (supermercati, carburanti, Amazon, luce e gas…).
- I movimenti senza categoria finiscono in **"Da sistemare"**, che si vede sia sul PC sia sull'iPhone.

### 8.5 Entrate dalla busta paga
- Il programma sul PC legge le buste paga che l'attività "Archivia buste paga" mette già in `OneDrive\Documenti\Buste paga\<anno>\AAAA-MM Mese*.pdf`. Ignora i file `CUD …`.
- Da ogni PDF prende il **"Netto a pagare"** e la **"Valuta"** dell'accredito (`pdftotext -table`). Le buste dello stipendio hanno la valuta negli ultimi giorni del mese; la tredicesima arriva a metà dicembre.
- **A quale mese va lo stipendio:** se la valuta cade dal 25 in poi, lo stipendio va al **mese dopo**, perché si spende lì; prima del 25 va al mese stesso. Esempi: una busta accreditata il 28/11 finanzia dicembre; una tredicesima accreditata il 15/12 va a dicembre.
- Così all'inizio del mese l'entrata è già **esatta**. Se manca, si usa come **stima** il netto del mese prima, scritta "stima".
- **Altre entrate** (bonifici ricevuti, rimborsi): un accredito sul conto che non è lo stipendio va in "Da sistemare" come entrata da confermare. Si possono anche segnare a mano.

## 9. I calcoli

### 9.1 "Ti restano" del mese M (mese di calendario)
```
entrate     = stipendi assegnati a M (§8.5) + altre entrate con data in M
quota       = quota scelta: cifra fissa in € oppure % di entrate
spostati    = bonifici di M verso gli altri conti dell'utente
rientrati   = bonifici di M dagli altri conti dell'utente verso BPER
messi_da_parte = max(quota, spostati) − rientrati
spese       = spese con data in M − rimborsi
              (senza giroconti, addebiti Nexi, trasferimenti tra conti
               dell'utente, righe già unite)
da_pagare   = importi previsti dei pagamenti ricorrenti e delle rate
              con scadenza in M non ancora riconosciuti (anche in ritardo)
ti_restano  = entrate − messi_da_parte − spese − da_pagare
al_giorno   = ti_restano / giorni che mancano a fine mese, oggi compreso
```
- Finché l'utente non ha spostato la quota, il calcolo toglie comunque la quota. Se sposta di più, toglie quello che ha spostato davvero. Nella schermata: "Messi da parte 300 di 400 €".
- Se `ti_restano` è negativo, si vede in rosso.
- A mese chiuso, **risparmio vero = entrate − spese**, cioè quello che è uscito verso gli altri conti più quello che è rimasto su BPER. Si confronta con la quota scelta e si vede nella vista Anno.
- Sotto il riquadro "Ti restano" c'è sempre la riga **"Spese importate fino al 5 dicembre"**. Diventa arancione quando l'ultima importazione ha più di 7 giorni. Se i file di prova mostrano che Nexi dà i movimenti solo a fine estratto conto, o comunque con più di una settimana di ritardo, si aggiunge una riga "stima carta non ancora importata", calcolata sulla spesa media al giorno con quella carta.

### 9.1 bis Promemoria settimanale
L'utente ha chiesto un promemoria ogni settimana per importare i file. Ce ne sono due:
- **sull'iPhone**, una notifica locale ripetuta, il sabato alle 10:00 se non lo si cambia;
- **sul PC**, una notifica del programma all'accesso o alla stessa ora, se l'ultima importazione ha più di 7 giorni.

Giorno e ora si cambiano nelle impostazioni. Toccando la notifica sul PC si apre la schermata Importa.

### 9.2 Confronto per categoria
Per ogni categoria: speso nel mese fino a oggi, confrontato con **quanto si spendeva di solito allo stesso giorno del mese**, cioè la media dei 6 mesi precedenti fino allo stesso giorno. Così all'inizio del mese il confronto non è falsato. Si evidenzia quando la differenza è almeno del 25% **e** di almeno 20 €. Se ci sono meno di 2 mesi di storia, il confronto non si mostra.

### 9.3 Rate e contratti
- Ogni pagamento ricorrente ha questi campi:
  - nome e categoria;
  - importo previsto (per le bollette variabili, la media degli ultimi pagamenti riconosciuti);
  - frequenza: mensile, bimestrale, trimestrale, semestrale o annuale;
  - giorno o prossima scadenza;
  - fine facoltativa: una data, oppure quante rate restano;
  - **come riconoscerlo**: testo che compare nel movimento, conto, tolleranza sull'importo (±20% per le bollette, 0 per le rate fisse).
- Quando un movimento importato corrisponde, la scadenza risulta pagata e si sposta alla successiva.
- **Suggerimenti**: se lo stesso negozio compare almeno 3 volte a intervalli regolari, il programma propone di aggiungerlo come pagamento ricorrente.

### 9.4 Stessi risultati su iPhone e PC
I calcoli (§9.1–9.3) e la fusione (§7.3) sono scritti due volte: in Swift sull'iPhone e in C# sul PC. Per evitare che diano risultati diversi, nel repository ci sono **casi di prova comuni in JSON** (`fixtures/`): stato iniziale, data di oggi, risultato atteso. Li fanno girare sia i test Swift (Linux, GitHub Actions) sia un eseguibile di test C# (sul PC e su un runner Windows).

## 10. Copia di sicurezza
Una volta al giorno il PC salva una copia in `OneDrive\Documenti\Quanto Resta\Backup\AAAA-MM-GG.json` e tiene le ultime 30. OneDrive è il cloud dell'utente, dove ci sono già le buste paga, anche loro non cifrate. La copia **non è cifrata**: così si riapre anche se il PC si rompe e la chiave si perde. Si può spegnere dalle impostazioni. È una scelta mia, segnalata all'utente.

## 11. Schermate

### iPhone (schede in basso)
1. **Mese**: il riquadro grande "Ti restano X € · Y €/giorno"; sotto entrate, messi da parte, già spesi, ancora da pagare; poi le categorie del mese con il confronto; in fondo il pulsante "+ Spesa". La bozza approvata con l'utente:
   ```
     Dicembre 2026
     ┌───────────────────────────┐
     │   Ti restano  460 €       │
     │   fino al 31 · 19 €/giorno│
     └───────────────────────────┘
     Entrate (busta)     2.450 €
     Messi da parte       −400 €
     Già spesi          −1.210 €
     Ancora da pagare     −380 €  luce, rata auto…

     Questo mese rispetto al solito
     Spesa         410 €   +12%
     Ristoranti    180 €   +40%  ◀
     Carburante     95 €   −20%

           [ + Spesa in contanti ]
   ```
2. **Movimenti**: elenco per giorno, ricerca, cambio di categoria, "Da sistemare" in cima quando c'è qualcosa.
3. **Pagamenti**: rate e contratti, con la prossima scadenza e lo stato (pagato, da pagare, in ritardo).
4. **Anno**: mese per mese entrate, spese, risparmio vero contro quota scelta; totali per categoria.
5. **Impostazioni**: collegamento al PC, quota da mettere da parte, i miei altri conti, giorno e ora del promemoria, Face ID, categorie.

"+ Spesa": tastierino per l'importo, categorie suggerite, contanti oppure carta (provvisoria, §8.3), nota facoltativa. Deve bastare qualche secondo.

### PC
Le stesse viste, in una finestra più larga, in più:
- **Importa**: trascina i file, guarda il riepilogo, conferma;
- **Da sistemare**: categorie, unioni dubbie, entrate da confermare;
- **Regole delle categorie**;
- **Anno con i grafici**;
- **Collega iPhone**: il QR.

## 12. Vincoli
- Niente Mac. L'iPhone si compila solo su GitHub Actions; c'è già l'account Apple Developer usato per RitmoCoach. Il certificato di distribuzione scade il 2027-11-26.
- Lato Apple serve:
  - un nuovo identificativo `it.massimilianocapriti.quantoresta`, senza capacità speciali;
  - un nuovo profilo App Store;
  - una nuova app in App Store Connect;
  - i segreti nel nuovo repository. La chiave API e il certificato sono gli stessi di RitmoCoach.
  
  Si segue `references/portali-apple.md` della skill. L'utente fa fatica con il copia-incolla: mettere i valori negli appunti con `clip.exe`.
- Le build TestFlight valgono 90 giorni: promemoria nel Google Calendar, come per RitmoCoach. I dati sull'iPhone restano anche quando la build scade.
- Sul PC: Windows 11, `csc` di .NET Framework 4, Node 26, Python, `pdftotext` di Git. Nessun SDK .NET moderno.
- Repository pubblico: mai file veri della banca o buste paga, mai l'IBAN, mai percorsi come `C:\Users\…`, mai l'email dell'utente. Identità git del repository: quella usata per RitmoCoach.

## 13. Lasciato a chi costruisce
- Formato del file dati sull'iPhone e sul PC, purché segua la regola di fusione di §7.3.
- Numero della porta e dettagli del protocollo, purché valgano §7.2 e §7.3.
- Aspetto grafico, colori e icone: semplice, leggibile, in italiano, coerente con la bozza di §11.
- Regole iniziali dei negozi e normalizzazione delle descrizioni.
- Ordine dei lavori, tenendo fermo che il primo passo sono i file di prova di §8.1.
- Come aggiornare l'EXE (si può riusare il metodo "Aggiorna ora" del calendario ferie).

## 14. Dopo
- La pagina "Spese di casa" (vuota) si può cancellare quando l'app funziona: chiederlo all'utente in quel momento.
- Patrimonio (fondo pensione, azioni) come progetto successivo.
