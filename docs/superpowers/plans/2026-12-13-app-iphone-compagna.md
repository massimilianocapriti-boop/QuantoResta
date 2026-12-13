# App iPhone "compagna" del PC — piano di lavoro

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** un'app per iPhone che trasforma gli SMS Nexi in spese, fa segnare una spesa in pochi secondi, mostra le cifre del PC con la stima delle spese nuove e le passa al PC sul Wi-Fi di casa, cifrate.

**Architecture:** il PC resta l'unico che fa i conti. Una seconda porta TCP (47818) riceve solo buste AES-256-GCM. Dentro c'è uno scambio "spese del telefono → riepilogo del mese". L'app SwiftUI tiene una coda locale e una stima. La logica pura (modello, SMS, stima, busta, codice, archivio, sincronizzazione) sta nel pacchetto `QuantoRestaCore`, provato su Linux. Le viste e la rete sono nell'app, provate dalla compilazione su macOS e da foto del simulatore.

**Tech Stack:**
- PC: C# 5 con il `csc` di .NET Framework 4, BCrypt (P/Invoke) per AES-GCM, DPAPI, `DnsServiceRegister` per Bonjour, JS nella finestra.
- iPhone: Swift 5, SwiftUI, iOS 17, swift-crypto, App Intents, VisionKit, Network.framework, LocalAuthentication.
- Compilazione: XcodeGen e GitHub Actions (Linux e macOS), TestFlight.

**Spec:** `docs/superpowers/specs/2026-12-13-app-iphone-compagna-design.md` (completa `docs/superpowers/specs/2026-12-08-quanto-resta-design.md` §6, §7, §11).

## Global Constraints

- **C# 5:** niente `$""`, `?.`, `nameof`, membri `=>`. I test si compilano con `pc\test\compila-test.cmd` (solo `pc\logica\*.cs` + `pc\test\*.cs`): la logica nuova va in `pc\logica`, quella che tocca rete e finestre in `pc\app`.
- **Repository pubblico.** In codice, test, fixture e documenti solo dati inventati: niente testo vero degli SMS, città, cifre della carta o importi veri. SMS di esempio: `Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay`.
- **Porte:**
  - finestra: 47816, oppure 47817 in prova;
  - **porta per l'iPhone: 47818**, su tutte le schede di rete; **in prova 47819 e solo su 127.0.0.1**, così le prove non fanno comparire il firewall.
- **Busta:**
  - AES-256-GCM, nonce 12 byte casuale, tag 16 byte, dati associati `quantoresta-v1` (UTF-8);
  - byte sul filo = `nonce ‖ cifrato ‖ tag`;
  - `POST /iphone`, `Content-Type: application/octet-stream`, corpo al massimo 1 MB.
- **Busta esterna in chiaro**, prima di cifrare:
  - richiesta: `{"dispositivo":"<uuid>","ora":<ms UTC>,"contatore":<n>,"richiesta":{…}}`;
  - risposta: `{"contatore":<n della richiesta>,"ora":<ms>,"risposta":{…}}`.

  Il PC rifiuta:
  - un'ora lontana più di **300 000 ms** dalla sua;
  - un contatore ≤ all'ultimo accettato per quel dispositivo;
  - una busta che non si apre;
  - nessun collegamento attivo.

  Quando rifiuta, risponde sempre **400 con corpo vuoto**.
- **Spese dal telefono:**
  - `tipo` ∈ {`spesa`, `entrata`, `portafoglio`}, `fonte` ∈ {`iphone`, `sms`};
  - una spesa con la carta ha `provvisorio: true`;
  - le spese SMS hanno `conto: "nexi"`, `categoria: null` e `chiave` = SHA-256 esadecimale del testo dell'SMS senza spazi in testa e in coda.
- **Testi dell'interfaccia** esattamente come nello spec: "Aggiornato dal PC alle …", "Stima: N spese non ancora sul PC", "Da controllare", "sul telefono", "Collega il PC", "Segna spesa da SMS", "SMS delle carte", "Dati di <mese>: collegati al Wi-Fi di casa per il mese nuovo".
- **Swift:** Swift 5, iOS 17 come minimo, API prudenti. Su questo PC lo Swift non si compila: ogni riga Swift si prova solo su GitHub Actions. Per questo prima si controlla tutto il possibile in locale.
- **Prove della finestra** solo con `esegui-prova.ps1`, avvisando l'utente prima: la finestra non risponde per qualche minuto e poi chiede il codice.
- **Caricamenti:** ogni push su GitHub richiede il sì dell'utente; vedi il Task 6 per il permesso sul ramo `app-iphone`. Prima di ogni push si cercano nelle righe aggiunte dati veri, come dice la skill `quanto-resta`, `references/progetto.md` § 2.
- I commit finiscono con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **L'indirizzo del PC cambia** (DHCP, riavvio della eero): il telefono deve ritrovarlo con Bonjour e sincronizzare lo stesso. → Task 10, `TestOrdineIndirizzi`.
2. **L'ora del telefono è sbagliata di più di 5 minuti:** dopo 3 rifiuti di fila l'utente deve leggere "Il PC non accetta il telefono: controlla l'ora o ricollega", non un muto "PC non raggiungibile". → Task 8, `testTreRifiutiDiFila`.
3. **La risposta del PC si perde dopo il salvataggio:** il telefono rimanda e non nasce un doppione. → Task 3, `TestScambioRipetutoNonDoppia`.
4. **Un SMS arriva mentre l'app sta salvando una spesa a mano:** tutte e due restano. → Task 8, `testDueAggiunteInsieme`.
5. **L'utente ricollega il PC (chiave nuova) con spese ancora in coda:** le spese non si perdono e partono con la chiave nuova. → Task 8, `testRicollegaTieneLaCoda`.

---

### Task 1: La busta cifrata sul PC

**Files:**
- Create: `pc/logica/Busta.cs`, `pc/test/TestBusta.cs`, `fixtures/iphone/busta.json`, `fixtures/iphone/LEGGIMI.md`
- Modify: `pc/test/TestFixture.cs` (solo se serve per trovare la cartella `fixtures/iphone`)

**Interfaces:**
- Produces:
  - `public static class Busta`:
    - `const string Etichetta = "quantoresta-v1"`;
    - `byte[] Chiudi(byte[] chiave, byte[] testo)`: nonce casuale;
    - `byte[] Chiudi(byte[] chiave, byte[] nonce, byte[] testo)`;
    - `byte[] Apri(byte[] chiave, byte[] busta)`: `null` se è toccata, la chiave è sbagliata o è più corta di 28 byte.
  - `fixtures/iphone/busta.json`: `{ "chiave": b64(32), "nonce": b64(12), "testo": "<json di esempio>", "busta": b64 }`, letto anche dai test Swift (Task 8).

- [ ] **Step 1: Crea il caso comune con un'implementazione indipendente.** Usa uno script Node con `crypto.createCipheriv('aes-256-gcm', …)` e `setAAD('quantoresta-v1')`. Chiave, nonce e testo sono inventati; il testo è `{"dispositivo":"prova","ora":1798761600000,"contatore":1,"richiesta":{}}`. Scrivi `fixtures/iphone/busta.json`. `LEGGIMI.md` dice a cosa servono i file della cartella e che vanno tenuti uguali per C# e Swift.
- [ ] **Step 2: Scrivi i test** in `TestBusta.cs`:
  - `TestBustaCasoComune`: `Chiudi(chiave, nonce, testo)` = `busta` del file, e `Apri` ridà il testo;
  - `TestBustaToccata`: cambiare un byte qualsiasi (nonce, cifrato, tag) → `Apri` = null;
  - `TestBustaChiaveSbagliata` → null;
  - `TestBustaCorta`: 27 byte → null;
  - `TestBustaNonceCasuale`: due `Chiudi(chiave, testo)` danno buste diverse, e si aprono tutte e due.
- [ ] **Step 3: Lancia i test.** Expected: compilazione fallita, perché `Busta` non esiste.
- [ ] **Step 4: Scrivi `Busta`** con BCrypt (`bcrypt.dll`):
  - `BCryptOpenAlgorithmProvider("AES")`;
  - `BCryptSetProperty("ChainingMode", "ChainingModeGCM")`;
  - `BCryptGenerateSymmetricKey`;
  - `BCryptEncrypt`/`BCryptDecrypt` con `BCRYPT_AUTHENTICATED_CIPHER_MODE_INFO`: `cbSize`, `dwInfoVersion` = 1, puntatori e lunghezze di nonce, dati associati e tag. La struttura va con `LayoutKind.Sequential` e i puntatori fissati con `GCHandle`;
  - un errore di `BCryptDecrypt` (`STATUS_AUTH_TAG_MISMATCH`) → null.
- [ ] **Step 5: Lancia i test.** Run: `cmd //c "pc\\test\\compila-test.cmd"`. Expected: `OK: <N> test`, compresi i 5 nuovi.
- [ ] **Step 6: Commit** "App iPhone: la busta cifrata sul PC".

### Task 2: Il collegamento sul PC (chiave, QR, contatori)

**Files:**
- Create: `pc/logica/Collegamento.cs`, `pc/test/TestCollegamento.cs`

**Interfaces:**
- Produces: `public class Collegamento`.
  - `Collegamento(string percorso)`: file `iphone.json` nella cartella dei dati.
  - `bool Attivo`, `byte[] Chiave` (null se non collegato), `string IdPc`.
  - `string Nuovo(string nomePc, string[] indirizzi, int porta)`: crea una chiave nuova e restituisce il testo del QR
    `{"v":1,"pc":"<nomePc>","id":"<IdPc>","ip":[…],"porta":<porta>,"k":"<b64 32 byte>"}`.
  - `void Scollega()`.
  - `bool AccettaContatore(string dispositivo, long contatore, DateTime adesso)`: vero solo se il contatore supera l'ultimo di quel dispositivo; lo salva e segna l'ultimo contatto.
  - `long? UltimoContatto` (ms).
  - Il file contiene la chiave protetta con DPAPI (`ProtectedData`, utente corrente, entropia `QuantoResta-iphone`), mai in chiaro.

- [ ] **Step 1: Scrivi i test:**
  - `TestCollegamentoNuovo`: il QR si legge come JSON con `k` di 32 byte, porta e indirizzi; il file su disco non contiene la chiave in base64;
  - `TestCollegamentoRicarica`: una nuova istanza sullo stesso file ha la stessa `Chiave` e lo stesso `IdPc`;
  - `TestCollegamentoScollega`: `Attivo` falso e `Chiave` null; un `Nuovo` dopo dà una chiave diversa;
  - `TestContatori`:
    - dispositivo A: 5 → vero, 5 → falso, 4 → falso, 6 → vero;
    - dispositivo B: 1 → vero;
    - dopo la ricarica dal file, A 6 → falso.
- [ ] **Step 2: Lancia i test.** Expected: compilazione fallita.
- [ ] **Step 3: Scrivi `Collegamento`.** Salva con un file temporaneo e `File.Replace`, come `Codice.Salva`. L'`IdPc` resta uguale anche dopo `Scollega`.
- [ ] **Step 4: Lancia i test.** Expected: `OK`.
- [ ] **Step 5: Commit** "App iPhone: collegamento, chiave e contatori sul PC".

### Task 3: Lo scambio e il riepilogo (logica del PC)

**Files:**
- Create: `pc/logica/ApiIphone.cs` (partial class `Api`), `pc/test/TestApiIphone.cs`, `fixtures/iphone/riepilogo.json`, `fixtures/iphone/codice.json`
- Modify:
  - `pc/logica/Modello.cs`: `Elenchi.Fonti` + `"iphone"`, `"sms"`;
  - `pc/logica/Codice.cs`: `public Dictionary<string, object> PerIphone()`, che restituisce `{sale, iterazioni, verifica}`, oppure null se il codice non c'è;
  - `pc/logica/Portafogli.cs`: `public static long DaDividere(List<Movimento> movimenti, string portafoglio)`, la somma dei resti dei prelievi non ancora divisi.

**Interfaces:**
- Consumes:
  - `SalvaMovimento(Archivio, string, long)`, `ErroreApi` (Api.cs);
  - `Calcolo.Mese(Dati, string, string)`;
  - `Saldi.Elenco(Dati, string)`;
  - `Codice.PerIphone()`.
- Produces: `public static string Api.ScambioIphone(Archivio a, Codice codice, string nomePc, string richiestaJson, DateTime adesso)`.
  - Richiesta: `{"dispositivo":…,"movimenti":[Movimento…],"riepilogo":true}`.
  - Risposta: `{"ricevuti":[id…],"rifiutati":[{"id","errore"}],"riepilogo":{…}}`.
  - Riepilogo:

    ```
    { "versione":1, "pc":<nomePc>, "ora":<ms>, "oggi":"aaaa-mm-gg",
      "mese":{ mese, entrate, entrateStimate, messiDaParte, spese, speseFisse, speseVariabili,
               daPagare, tiRestano, giorniRimasti, alGiorno },
      "saldi":{ conti:[{conto,nome,tipo,seguito,centesimi}], totale, qualcunoSeguito },
      "daDividere":{ "contanti":n, "satispay":n },
      "ultime":[ fino a 30 movimenti del mese, dal più recente: id,data,centesimi,descrizione,
                 categoria,conto,tipo,portafoglio,provvisorio,fonte ],
      "categorie":[ {id,nome} delle categorie che si possono scegliere, nell'ordine del PC ],
      "codice":{ sale, iterazioni, verifica } | null }
    ```

    Il riepilogo non contiene risparmi, buste, ricorrenti né regole.

**Regole dello scambio,** una spesa per volta; l'errore di una spesa non blocca le altre:
- `tipo` fuori da {spesa, entrata, portafoglio} → rifiutata con "Dal telefono si segnano solo spese ed entrate";
- `id` vuoto o più lungo di 64 caratteri → rifiutata con "Manca l'identificativo";
- `fonte` diversa da `iphone`/`sms` → diventa `iphone`;
- **`id` già salvato:**
  - se il `modificato` del telefono è più grande di quello salvato e il contenuto è diverso, si risalva con le regole di `SalvaMovimento`;
  - con `eliminato: true` diventa una lapide;
  - altrimenti non si tocca niente.

  In tutti questi casi la spesa conta come ricevuta (spec §7.3);
- **`id` nuovo** con `fonte: sms` e una `chiave` uguale a quella di una spesa SMS non eliminata → ricevuta, senza salvarla;
- **`id` nuovo con `eliminato: true`** → ricevuta, senza salvarla;
- **gli errori di `SalvaMovimento`** (`ErroreApi.Message`) vanno in `rifiutati`.

- [ ] **Step 1: Scrivi i test,** con dati inventati e oggi fisso al 2027-01-15:
  - `TestScambioSpesaNuova`: una spesa Nexi 12,34 € → in `ricevuti`, salvata con `fonte: iphone` e `provvisorio`; "Già spesi" del mese cresce di 1234;
  - `TestScambioRipetutoNonDoppia`: la stessa richiesta due volte → una sola spesa, ricevuta tutte e due le volte;
  - `TestScambioModificaPiuRecente`: stesso `id`, importo diverso e `modificato` più grande di quello salvato → importo nuovo;
  - `TestScambioModificaVecchiaIgnorata`: `modificato` più piccolo → resta quello del PC;
  - `TestScambioEliminata`: `eliminato: true` più recente → lapide, e non conta più nel mese;
  - `TestScambioRifiuti`: in una richiesta, un giroconto, una spesa a importo zero e una spesa buona → due rifiutate con i loro messaggi, una ricevuta;
  - `TestScambioSmsDoppio`: due `id` diversi con la stessa `chiave` SMS → una sola spesa salvata, tutte e due ricevute;
  - `TestRiepilogoUgualeAllaHome`:
    - `mese` uguale a `Calcolo.Mese` sugli stessi campi;
    - `saldi` uguale a `Saldi.Elenco`;
    - `ultime` al massimo 30, ordinate dalla più recente;
    - con un prelievo di 50 € e una spesa in contanti di 20 €, `daDividere.contanti` = 3000;
  - `TestRiepilogoSenzaAltro`: il JSON non ha le chiavi `risparmi`, `buste`, `ricorrenti`, `regole`;
  - `TestRiepilogoCodice`: `codice` uguale a `PerIphone()`; null se il codice non c'è;
  - `TestRiepilogoFixture`:
    - dati inventati fissi, `nomePc` "PC-PROVA", ora fissa;
    - il riepilogo è uguale a `fixtures/iphone/riepilogo.json` (confronto del JSON letto, non del testo);
    - se è diverso, scrive quello calcolato in `pc/test/bin/riepilogo-calcolato.json`;
  - `TestCodiceFixture`: `Codice.Deriva` + HMAC "verifica" su `fixtures/iphone/codice.json` (codice "123456", sale inventato, 1000 iterazioni) dà la `verifica` del file.
- [ ] **Step 2: Lancia i test.** Expected: compilazione fallita, perché `ScambioIphone` non esiste. Lo stesso per `PerIphone` e `DaDividere`.
- [ ] **Step 3: Scrivi il codice.**
  - Prima `Portafogli.DaDividere` e `Codice.PerIphone`.
  - Poi `ScambioIphone`, che usa `SalvaMovimento` passando il JSON di una spesa per volta. `fixtures/iphone/riepilogo.json` si crea dal primo `riepilogo-calcolato.json` dopo averlo controllato a mano.
  - `codice.json` si crea con Node: `crypto.pbkdf2Sync` + HMAC. Così è un controllo indipendente.
- [ ] **Step 4: Lancia i test.** Expected: `OK`, con tutti i test di prima ancora verdi.
- [ ] **Step 5: Commit** "App iPhone: scambio delle spese e riepilogo del mese sul PC".

### Task 4: La porta per l'iPhone e Bonjour

**Files:**
- Create:
  - `pc/logica/ScambioCifrato.cs`;
  - `pc/test/TestScambioCifrato.cs`;
  - `pc/app/PortaIphone.cs`;
  - `pc/app/Bonjour.cs`.
- Modify:
  - `pc/app/Program.cs`: `public static int PortaIphone { get { return Prova ? 47819 : 47818; } }`, l'avvio e la fermata della porta e di Bonjour, l'istanza `Collegamento` in `%LOCALAPPDATA%\QuantoResta\iphone.json` (in prova nella cartella di prova come gli altri file);
  - `pc/LEGGIMI.md`: porta, firewall e cosa fare se l'iPhone non trova il PC.

**Interfaces:**
- Consumes: `Busta`, `Collegamento`, `Api.ScambioIphone`.
- Produces: `public static byte[] ScambioCifrato.Gestisci(Collegamento c, Func<string, string> scambio, byte[] corpo, DateTime adesso)`.
  - Restituisce la risposta già chiusa nella busta, oppure null, cioè 400 senza corpo.
  - `scambio` riceve il JSON di `richiesta` e restituisce quello di `risposta`.
  - Accetta il contatore solo dopo aver aperto la busta e controllato l'ora.

- [ ] **Step 1: Scrivi i test:**
  - `TestCifratoGiro`: una richiesta buona → la risposta si apre con la chiave, ha lo stesso `contatore` e contiene quello che ha dato `scambio`;
  - `TestCifratoOraLontana`: ora + 300 001 ms → null, e il contatore non viene consumato: la stessa richiesta con l'ora giusta passa;
  - `TestCifratoContatoreRipetuto` → null;
  - `TestCifratoNonCollegato` → null;
  - `TestCifratoToccata` → null;
  - `TestCifratoJsonRotto`: una busta valida con un testo che non è JSON → null.
- [ ] **Step 2: Lancia i test.** Expected: compilazione fallita.
- [ ] **Step 3: Scrivi `ScambioCifrato`** (logica).
- [ ] **Step 4: Scrivi `PortaIphone`** (app):
  - un `TcpListener` su `IPAddress.Any`, oppure `Loopback` in prova;
  - `NonEreditare` come in `Server`;
  - risponde solo a `POST /iphone` con un corpo di al massimo 1 MB;
  - chiama `ScambioCifrato.Gestisci` dentro `lock (Program.Blocco)`;
  - non guarda la sessione della finestra: lo scambio va anche con Windows bloccato.

  Riusa la lettura della richiesta di `Server` rendendola `internal`.
- [ ] **Step 5: Scrivi `Bonjour`:**
  - `DnsServiceRegister` di `dnsapi.dll`, Windows 10 1809 o più recente;
  - istanza "Quanto Resta" e tipo `_quantoresta._tcp.local`, sulla porta per l'iPhone, con il TXT `id=<IdPc>`;
  - si registra solo se il collegamento è attivo e si toglie con `Scollega`;
  - un errore si scrive nel registro e non ferma il programma.
- [ ] **Step 6: Controlli.**
  - Lancia i test (Expected: `OK`).
  - Compila il programma: dalla cartella del repository, `Stop-Process -Name QuantoResta -Force -ErrorAction SilentlyContinue; & .\pc\compila.cmd`. Expected: "Quanto Resta aggiornato".
- [ ] **Step 7: Commit** "App iPhone: la porta cifrata per l'iPhone e l'annuncio Bonjour".

### Task 5: "Collega iPhone" nella finestra e un finto iPhone

**Files:**
- Create: `pc/web/qrcode.js`, cioè la libreria `qrcode-generator` 1.4.4 di Kazuhiko Arase, licenza MIT, con l'intestazione della licenza; si scarica dal pacchetto npm e si controlla che sia quella.
- Modify:
  - `pc/compila.cmd` (`/resource:web\qrcode.js,qrcode.js`);
  - `pc/app/Server.cs`:
    - `FileWeb` + `/qrcode.js`;
    - le rotte `GET /api/iphone`, che restituisce `{collegato, ultimoContatto}`;
    - `POST /api/iphone/collega`, che restituisce `{qr}`;
    - `POST /api/iphone/scollega`;
    - le rotte stanno nel server perché servono `Program.Collegamento`, il nome del PC e gli indirizzi;
  - `pc/logica/Sicurezza.cs`: `RichiedeConferma` → vero per `POST` su `iphone`. Il collegamento mostra la chiave: per collegare e per scollegare serve il codice;
  - `pc/app/Vassoio.cs`: la voce "Collega iPhone", che apre la finestra sulle Impostazioni;
  - `pc/web/pagina.html` (script `qrcode.js`);
  - `pc/web/app.js`: la sezione "iPhone" in Impostazioni;
  - `pc/web/stile.css`;
  - `pc/test/TestSicurezza.cs`;
  - `pc/LEGGIMI.md`.
- Skill (fuori dal repo):
  - `scripts/prova-finestra.mjs`: il blocco 10;
  - `scripts/finto-iphone.mjs`: la busta con `crypto` di Node e `POST http://127.0.0.1:47819/iphone`;
  - `references/prove.md`.

**Interfaces:**
- Consumes: `Collegamento`, `Program.PortaIphone`.
- Indirizzi del QR: gli IPv4 privati delle schede attive, senza le virtuali e senza loopback.

- [ ] **Step 1: Scrivi `TestIphoneChiedeIlCodice`** in `TestSicurezza.cs`: `POST /api/iphone/collega` e `POST /api/iphone/scollega` chiedono il codice, `GET /api/iphone` no. Lancia: deve fallire.
- [ ] **Step 2: Scrivi il blocco 10 di `prova-finestra.mjs`** (sezione iPhone):
  1. Impostazioni → "iPhone": "Nessun iPhone collegato";
  2. "Collega iPhone" → conferma del codice → c'è un `svg` del QR e i passi "Apri Quanto Resta sull'iPhone → Collega il PC → inquadra il codice";
  3. il testo del QR (attributo `data-qr` del riquadro) ha `porta: 47819`;
  4. il finto iPhone manda una spesa "Prova iPhone" di 4,20 € → ricevuta;
  5. la Home mostra "Prova iPhone" in "Ultime spese";
  6. la sezione iPhone dice "Ultimo collegamento: oggi alle …";
  7. "Scollega" → conferma → il finto iPhone riceve 400.

  Foto `18-iphone-qr` (chiaro) e `18b-iphone-qr-scuro`. Lancia il test con il vecchio programma, avvisando prima l'utente: deve fallire al blocco 10.
- [ ] **Step 3: Scrivi il codice.**
  - Rotte, `Sicurezza`, vassoio.
  - La sezione "iPhone" della finestra, con lo stato, il QR (`qrcode(0, 'M')`, `createSvgTag`), i passi e "Scollega".
  - Il riquadro del QR ha `data-qr` con il testo del QR.
- [ ] **Step 4: Prove.**
  - Compila; lancia i test C# e JS.
  - Lancia `esegui-prova.ps1`, avvisando prima l'utente. Expected: tutti i controlli superati e "impronta uguale: True".
  - Guarda le foto 18 e 18b.
- [ ] **Step 5: Commit** "App iPhone: Collega iPhone nella finestra".

### Task 6: Il progetto iOS e le automazioni GitHub

**Files:**
- Create:
  - `ios/project.yml` (XcodeGen, target `QuantoResta`, iOS 17, `APP_BUNDLE_ID` di comodo `com.example.quantoresta` sostituito dal segreto, pacchetto locale `QuantoRestaCore`);
  - `ios/QuantoResta/QuantoRestaApp.swift`, con una schermata "Quanto Resta";
  - `ios/QuantoResta/Assets.xcassets`, con un'icona provvisoria verde con "€";
  - `ios/QuantoRestaCore/Package.swift` (swift-tools 5.9, dipendenza `https://github.com/apple/swift-crypto.git` from "3.0.0", prodotto `Crypto`);
  - `ios/QuantoRestaCore/Sources/QuantoRestaCore/Versione.swift`;
  - `ios/QuantoRestaCore/Tests/QuantoRestaCoreTests/VersioneTests.swift`;
  - `.github/workflows/iphone-test.yml`, `.github/workflows/iphone-compila.yml`, `.github/workflows/iphone-testflight.yml`.
- Modify: `.gitignore` (`ios/*.xcodeproj`, `.build`).

**Interfaces:**
- Produces:
  - `iphone-test.yml`: "Test logica iPhone", Linux, container `swift:5.10`, `swift test --package-path ios/QuantoRestaCore`, errori come `::error::`;
  - `iphone-compila.yml`: "Compila iPhone", macOS come RitmoCoach. Fa `xcodegen` in `ios/` e la compilazione senza firma. Poi, per il simulatore, installa e lancia l'app con l'argomento `-fotoProva`, che mostra dati inventati ed esiste solo in Debug. Salva le foto con `xcrun simctl io booted screenshot` nell'artefatto `foto-iphone`;
  - `iphone-testflight.yml`: "TestFlight iPhone", solo `workflow_dispatch`. È il `testflight.yml` di RitmoCoach senza la parte Watch: i segreti sono gli stessi, tranne `WATCH_*`.
  - Tutte e tre partono solo per cambi in `ios/**`, `fixtures/iphone/**` e nel loro file.

- [ ] **Step 1: Copia e adatta i workflow e `project.yml`** dalla skill `app-iphone-watch-senza-mac` (`assets/ritmocoach/`). Controlli locali:
  - `bash -n` sugli script estratti dai workflow;
  - nessun percorso `C:\Users\…`;
  - nessun nome di segreto scritto dentro un valore.
- [ ] **Step 2: Chiedi all'utente il permesso di caricare il ramo `app-iphone`** ogni volta che serve compilare durante questo piano. Prima di ogni caricamento fai sempre il controllo dei dati veri. Senza il suo sì ci si ferma qui.
- [ ] **Step 3: Carica il ramo.**
  - Expected: "Test logica iPhone" verde (1 test) e "Compila iPhone" verde, con l'artefatto `foto-iphone`.
  - Scarica le foto con `gh run download` e guardale.
  - Segui le esecuzioni come dice la skill, nella sezione "Seguire GitHub Actions".
- [ ] **Step 4: Commit** (se il passo 3 ha richiesto correzioni) "App iPhone: progetto e automazioni".

### Task 7: QuantoRestaCore — modello, SMS e stima

**Files:**
- Create in `ios/QuantoRestaCore/Sources/QuantoRestaCore/`: `Movimento.swift`, `Riepilogo.swift`, `LettoreSMS.swift`, `Stima.swift`
- Test: `Tests/QuantoRestaCoreTests/` con `LettoreSMSTests.swift`, `RiepilogoTests.swift`, `StimaTests.swift`

**Interfaces:**
- Consumes: `fixtures/iphone/riepilogo.json` (Task 3), letto con un percorso relativo a `#filePath`.
- Produces:
  - `public struct Movimento: Codable, Equatable, Identifiable`, con i campi e i nomi JSON del PC: `id, data, centesimi, descrizione, esercente, categoria, conto, tipo, portafoglio, provvisorio, fonte, chiave, nota, modificato, dispositivo, eliminato`. Gli opzionali si omettono quando sono nil.
  - `public struct Riepilogo: Codable`, con la forma del Task 3: `mese`, `saldi.conti`, `daDividere`, `ultime`, `categorie`, `codice?`.
  - `public enum EsitoSMS { case spesa(Movimento), daControllare(String) }`.
  - `public enum LettoreSMS { public static func leggi(_ testo: String, ricevuto: Date, fuso: TimeZone, dispositivo: String, id: String) -> EsitoSMS }`.
  - `public struct Stima`: `tiRestano, alGiorno, giorniRimasti, spese, conti: [Riepilogo.Conto], totale, daMandare: Int, meseVecchio: Bool`.
  - `public enum Calcolatore { public static func stima(_ r: Riepilogo, locali: [Movimento], oggi: String) -> Stima }`.

- [ ] **Step 1: Scrivi i test**, solo con SMS inventati:
  - **`LettoreSMSTests`:**
    - l'esempio dei Global Constraints ricevuto il 2027-01-05 → spesa:
      - `centesimi` −1234, `data` "2027-01-05";
      - `descrizione` "NEGOZIO ESEMPIO · CITTA", `esercente` "NEGOZIO ESEMPIO";
      - `conto` "nexi", `tipo` "spesa", `provvisorio` true, `fonte` "sms", `categoria` nil;
      - `chiave` = SHA-256 esadecimale del testo;
    - online `… EUR 6.50 05/01 14.06 - Sito.it - www.sito - …` → descrizione "Sito.it · www.sito";
    - PayPal `- PAYPAL *NEGOZIO 004…` → esercente "PAYPAL *NEGOZIO";
    - importi `1234.56`, `1,234.56`, `1.234,56` → −123456;
    - un SMS del 31/12 ricevuto il 2027-01-01 → "2026-12-31";
    - il testo "Nexi: operazione negata …" → `daControllare`;
    - nessun campo dell'uscita contiene "Carta" o "0000";
  - **`RiepilogoTests`:** il file comune si legge, `mese.tiRestano` è uguale al valore del file e `ultime.count` ≤ 30;
  - **`StimaTests`**, su un riepilogo costruito nel test:
    - una spesa con la carta di 10 € → `tiRestano` −1000 e `spese` +1000; se Nexi è seguito, il suo saldo −1000;
    - contanti 20 € con `daDividere.contanti` 3000 → `tiRestano` uguale;
    - contanti 50 € con `daDividere` 3000 → `tiRestano` −2000;
    - due spese in contanti di 20 € con `daDividere` 3000 → la seconda toglie 1000;
    - un'entrata di 100 € → +10000;
    - un conto non seguito → saldo nil e totale uguale;
    - un movimento locale con un `id` già in `ultime` → ignorato;
    - `alGiorno` arrotondato per difetto anche quando è negativo (−1001/10 → −101);
    - `oggi` in un mese diverso da `mese.mese` → `meseVecchio` true;
    - `daMandare` = numero dei locali non ancora nel riepilogo.
- [ ] **Step 2: Carica e controlla.** Expected: "Test logica iPhone" rosso: i tipi non esistono.
- [ ] **Step 3: Scrivi il codice.**
  - **`LettoreSMS`** con espressioni regolari (`NSRegularExpression`):
    - testa `^Nexi: richiesta autorizzazione EUR (importo) (gg)/(mm) (hh)\.(mm) - (resto)`;
    - le parti divise da ` - ` fino a "verifica le spese";
    - il codice numerico di 6-8 cifre in fondo all'esercente si toglie;
    - l'anno è quello di `ricevuto`, oppure quello prima se la data verrebbe dopo `ricevuto`.
  - **`Stima`** segue le regole dello spec: consuma i `daDividere` in ordine di data.
- [ ] **Step 4: Carica e controlla.** Expected: test verde.
- [ ] **Step 5: Commit** "App iPhone: modello, lettura degli SMS e stima".

### Task 8: QuantoRestaCore — busta, codice, archivio e sincronizzazione

**Files:**
- Create in `Sources/QuantoRestaCore/`:
  - `Busta.swift`;
  - `VerificaCodice.swift`;
  - `DatiCollegamento.swift`;
  - `Archivio.swift`;
  - `Sincronizzatore.swift`.
- Test: `BustaTests`, `VerificaCodiceTests`, `ArchivioTests`, `SincronizzatoreTests`.

**Interfaces:**
- Consumes: `fixtures/iphone/busta.json`, `fixtures/iphone/codice.json`, `Movimento`, `Riepilogo`.
- Produces:
  - `public enum Busta { static func chiudi(_ testo: Data, chiave: SymmetricKey) throws -> Data; static func apri(_ busta: Data, chiave: SymmetricKey) -> Data? }` (Crypto `AES.GCM`, dati associati `quantoresta-v1`).
  - `public enum VerificaCodice { static func giusto(_ codice: String, sale: Data, iterazioni: Int, verifica: Data) -> Bool }`: PBKDF2-HMAC-SHA256 scritto con `HMAC<SHA256>` di Crypto, poi HMAC(m, "verifica"), confronto a tempo costante.
  - `public enum Attesa { static func secondi(sbagliatiDiFila: Int) -> Int }`: 0 fino a 4; poi 60 × 2^(n−5), al massimo 1800.
  - `public struct DatiCollegamento: Codable { pc, id, ip: [String], porta: Int, k: String }`, con `static func leggi(qr: String) -> DatiCollegamento?`, che controlla `v == 1` e una chiave di 32 byte.
  - `public actor Archivio`:
    - `init(file: URL)`;
    - `aggiungi(_:)`;
    - `modifica(_:)`;
    - `elimina(id:)`: solo se non confermata; se era già partita, diventa `eliminato` con `modificato` nuovo;
    - `coda() -> [Movimento]`;
    - `conferma(ids:)`;
    - `rifiuta([(id, errore)])`;
    - `salvaRiepilogo(_:)`;
    - `riepilogo() -> Riepilogo?`;
    - `daControllare() -> [Voce]`;
    - `aggiungiSMS(testo:ricevuto:) -> EsitoSMS`, che ignora una `chiave` già vista.

    Scrive in modo atomico; la protezione dati di iOS si imposta nell'app.
  - `public struct Sincronizzatore`:
    - `func richiesta(coda:, dispositivo:, contatore:, ora:) -> Data`, la busta esterna in chiaro;
    - `func leggiRisposta(_ testo: Data, contatore: Int) -> RisultatoScambio?`, con `ricevuti`, `rifiutati` e `riepilogo`; nil se il contatore è diverso;
    - lo stato dei rifiuti di fila: `registraRifiuto()`, `registraSuccesso()`, `var messaggio: String?`.

- [ ] **Step 1: Scrivi i test:**
  - **`BustaTests`:** il caso comune del file; una busta toccata → nil;
  - **`VerificaCodiceTests`:** "123456" sul file → vero; "123457" → falso;
  - **`AttesaTests`:** 4 → 0, 5 → 60, 6 → 120, 12 → 1800;
  - **`DatiCollegamento`:** un QR inventato si legge; una chiave di 31 byte o `v` 2 → nil;
  - **`ArchivioTests`:**
    - `testDueAggiunteInsieme`: 50 aggiunte in parallelo (`TaskGroup`) → 50 in coda, anche dopo aver riletto il file;
    - lo stesso SMS due volte → una sola spesa;
    - una spesa confermata esce dalla coda;
    - una rifiutata va in "Da controllare" e non riparte;
    - si elimina una spesa già partita e non confermata → in coda con `eliminato`;
  - **`SincronizzatoreTests`:**
    - la richiesta contiene la coda e `riepilogo: true`;
    - una risposta con un contatore diverso → nil;
    - `testTreRifiutiDiFila`: dopo 3 rifiuti `messaggio` = "Il PC non accetta il telefono: controlla l'ora o ricollega"; dopo un successo torna nil;
    - `testRicollegaTieneLaCoda`: si cambia `DatiCollegamento` → la coda resta e la richiesta dopo la contiene.
- [ ] **Step 2: Carica e controlla.** Expected: rosso.
- [ ] **Step 3: Scrivi il codice.**
- [ ] **Step 4: Carica e controlla.** Expected: test verde.
- [ ] **Step 5: Commit** "App iPhone: busta, codice, archivio e sincronizzazione (logica)".

### Task 9: L'app — schede Mese e Spese, "+ Spesa"

**Files:**
- Create in `ios/QuantoResta/`:
  - `Negozio.swift`: `@MainActor final class Negozio: ObservableObject`, che tiene `Archivio`, `stima`, `voci` e `stato`;
  - `ContentView.swift` (TabView: Mese, Spese, Impostazioni);
  - `MeseView.swift`;
  - `SpeseView.swift`;
  - `NuovaSpesaView.swift`;
  - `Formato.swift`: euro all'italiana come `formato.js` del PC, "−" per i negativi;
  - `FotoProva.swift`: dati inventati per `-fotoProva`, solo `#if DEBUG`.

**Interfaces:**
- Consumes: `Archivio`, `Calcolatore.stima`, `Riepilogo`.
- Produces: `Negozio.aggiungi(_ m: Movimento)` (Task 10 e 12), `Negozio.aggiorna()`.

- [ ] **Step 1: Scrivi il codice:**
  - **Mese:**
    - "Ti restano", i giorni e gli euro al giorno;
    - Già spesi, Ancora da pagare, Messi da parte;
    - "Nei tuoi conti" solo se qualcuno è seguito;
    - le righe "Aggiornato dal PC alle hh:mm" e "Stima: N spese non ancora sul PC";
    - l'avviso del mese vecchio;
    - il pulsante "+ Spesa".
  - **Spese:**
    - "Da controllare" in cima;
    - poi locali più `ultime`, per data;
    - l'etichetta "sul telefono";
    - scorrendo una spesa locale non confermata compaiono Modifica ed Elimina.
  - **+ Spesa:**
    - importo con `.decimalPad`;
    - le categorie del riepilogo, le più usate sul telefono per prime;
    - il modo: Contanti (portafoglio contanti), Carta (Bancomat BPER `bper`, Credito BPER `bpercredito`, Nexi `nexi`, tipo spesa, provvisoria), Satispay (portafoglio satispay), Entrata (conto bper);
    - data, nota.

  Colori come il PC: verde scuro `#14524a`, fondo chiaro; anche in scuro.
- [ ] **Step 2: Controlla `iphone-compila.yml`.** Aggiungi foto di Mese, Spese e "+ Spesa", in chiaro e in scuro (`xcrun simctl ui booted appearance dark`).
- [ ] **Step 3: Carica e controlla.**
  - Expected: "Compila iPhone" verde.
  - Scarica le foto e guardale: niente testo tagliato, cifre con "−" e "€", nessuna cifra vera.
  - Correggi e ricarica finché le foto sono giuste.
- [ ] **Step 4: Commit** "App iPhone: schede Mese e Spese, nuova spesa".

### Task 10: L'app — collegamento, rete e sincronizzazione

**Files:**
- Create in `ios/QuantoResta/`:
  - `CollegaView.swift`: lettura del QR con `DataScannerViewController` di VisionKit. Se non è disponibile, il testo del QR si incolla dagli appunti;
  - `Portachiavi.swift`: la chiave e i dati del collegamento in `kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly`;
  - `Rete.swift`: `NWBrowser` su `_quantoresta._tcp`, poi `URLSession` POST `http://<host>:<porta>/iphone`, con timeout di 8 secondi;
  - `Sincronizzazione.swift`.
- Create in `QuantoRestaCore`: `OrdineIndirizzi.swift`, `public static func ordine(ultimo: String?, bonjour: [String], qr: [String]) -> [String]`, senza doppioni, con un test.
- Modify: `ios/project.yml`, chiavi di Info.plist:
  - `NSLocalNetworkUsageDescription` ("Per passare le spese al PC di casa");
  - `NSBonjourServices` [`_quantoresta._tcp`];
  - `NSCameraUsageDescription` ("Per leggere il codice del PC");
  - `NSAppTransportSecurity.NSAllowsLocalNetworking` true;
  - `BGTaskSchedulerPermittedIdentifiers` [`$(APP_BUNDLE_ID).sincronizza`];
  - `UIBackgroundModes` [`fetch`].

**Interfaces:**
- Consumes:
  - `DatiCollegamento`, `Sincronizzatore`, `Busta`, `Archivio`;
  - `Negozio`;
  - dal PC: la porta del Task 4, il formato del QR del Task 2.

- [ ] **Step 1: Scrivi `TestOrdineIndirizzi`** nel pacchetto: l'ultimo che ha funzionato, poi Bonjour, poi QR, senza doppioni. Carica e controlla: rosso.
- [ ] **Step 2: Scrivi il codice.**
  - Quando si sincronizza:
    - all'apertura e al ritorno in primo piano;
    - 2 secondi dopo ogni spesa nuova;
    - tirando giù le schede;
    - con `BGAppRefreshTask`.
  - Il contatore si salva prima di ogni invio.
  - Le righe di stato:
    - "PC non raggiungibile: le spese partono appena sei a casa";
    - il `messaggio` del `Sincronizzatore`;
    - "Aggiornato dal PC alle …".
  - Il primo avvio senza collegamento mostra solo "Collega il PC".
- [ ] **Step 3: Carica e controlla.** Expected: test verde, compilazione verde, foto della schermata "Collega il PC".
- [ ] **Step 4: Commit** "App iPhone: collegamento e sincronizzazione con il PC".

### Task 11: L'app — codice, Face ID e occhio

**Files:**
- Create: `ios/QuantoResta/BloccoView.swift`, `ios/QuantoResta/Blocco.swift`

**Interfaces:**
- Consumes: `VerificaCodice`, `Attesa`, `Riepilogo.codice`, `Negozio`.

- [ ] **Step 1: Scrivi il codice:**
  - **Quando si chiede il codice:** con un collegamento e un codice nel riepilogo, all'apertura e dopo 5 minuti in background.
  - **La tastiera:** a 6 cifre.
  - **I tentativi sbagliati:** si contano e si salvano, e dopo il quinto c'è l'attesa di `Attesa.secondi`.
  - **Face ID:** si attiva da Impostazioni dopo un codice giusto, con `LAContext`, `deviceOwnerAuthenticationWithBiometrics`. Info.plist: `NSFaceIDUsageDescription` "Per aprire Quanto Resta".
  - **"Blocca ora"** in Impostazioni.
  - **L'occhio:** nasconde gli importi in tutte le schede (`@AppStorage("nascondi")`) e si vede in alto a destra.
  - **Il codice si salva:** la verifica del riepilogo va nel Portachiavi, non nel file.
- [ ] **Step 2: Foto.** Aggiungi la foto della schermata del codice e della Home con gli importi nascosti.
- [ ] **Step 3: Carica e controlla.** Expected: compilazione verde, foto giuste.
- [ ] **Step 4: Commit** "App iPhone: codice di sblocco, Face ID e occhio".

### Task 12: L'app — "Segna spesa da SMS" e i passi dell'automazione

**Files:**
- Create: `ios/QuantoResta/SegnaSpesaDaSMS.swift`, `ios/QuantoResta/SMSView.swift`

**Interfaces:**
- Consumes: `Archivio.aggiungiSMS`, `LettoreSMS`.
- Produces:
  - `struct SegnaSpesaDaSMS: AppIntent`:
    - titolo "Segna spesa da SMS", `@Parameter(title: "Testo") var testo: String`;
    - `openAppWhenRun = false`;
    - risponde con "Spesa segnata: 12,34 € NEGOZIO ESEMPIO" oppure "SMS da controllare".
  - `QuantoRestaShortcuts: AppShortcutsProvider`.

- [ ] **Step 1: Aggiungi il caso dell'azione al pacchetto.** Test `testSMSDuranteBlocco`: `aggiungiSMS` non richiede il codice e non legge il riepilogo. Carica e controlla: rosso se manca qualcosa.
- [ ] **Step 2: Scrivi il codice.**
  - **L'azione.**
  - **Impostazioni → "SMS delle carte"**, con i passi per iOS 27:
    1. Comandi rapidi → Automazione → nuova → Messaggio;
    2. "Il messaggio contiene" `richiesta autorizzazione`;
    3. "Esegui subito";
    4. azione "Segna spesa da SMS" con il messaggio come Testo.
  - **"Prova con un SMS di esempio"**: legge l'SMS inventato e mostra il risultato senza salvarlo.
- [ ] **Step 3: Carica e controlla.** Expected: test verde, compilazione verde, foto di "SMS delle carte".
- [ ] **Step 4: Commit** "App iPhone: spese dagli SMS Nexi".

### Task 13: Firma, TestFlight e prova vera (con l'utente)

**Files:**
- Modify: `pc/LEGGIMI.md` (sezione "App iPhone"); nella skill `quanto-resta`: `references/progetto.md` (app iPhone, segreti, scadenze); memoria `quanto-resta-app`.

- [ ] **Step 1: I passi sui siti Apple,** uno alla volta, guidati come dice `references/portali-apple.md` della skill iPhone:
  1. un identificativo nuovo, senza capacità aggiuntive;
  2. il profilo App Store per quell'identificativo, con il certificato di RitmoCoach;
  3. in App Store Connect, l'app "Quanto Resta".
- [ ] **Step 2: Prepara i segreti** con `prepara-segreti.sh`, sulla cartella della firma di RitmoCoach più il profilo nuovo.
  - Controlli: il profilo ha il bundle giusto e non ha `ProvisionedDevices`.
  - L'utente inserisce i segreti nel repository QuantoResta con il metodo degli appunti. Tu non li leggi e non li stampi.
- [ ] **Step 3: La prima versione.** Con il suo sì, avvia "TestFlight iPhone" (`gh workflow run`). Expected: esecuzione verde e mail di Apple entro 30 minuti.
  - Poi il gruppo di test interno e l'installazione.
  - Il promemoria dei 90 giorni nel Google Calendar, come per RitmoCoach.
- [ ] **Step 4: La prova vera a casa**, con l'utente:
  1. "Collega iPhone" sul PC → QR → l'iPhone si collega; Windows chiede il firewall → solo reti private;
  2. una spesa in contanti dal telefono → compare sul PC;
  3. "Prova con un SMS di esempio", poi l'automazione con un SMS vero → la spesa provvisoria compare sul PC;
  4. il Wi-Fi spento sul telefono e una spesa → "PC non raggiungibile: le spese partono appena sei a casa"; il Wi-Fi riacceso → la spesa arriva;
  5. il codice e Face ID.

  Ogni difetto: prima un test che lo mostra, poi la correzione.
- [ ] **Step 5: Aggiorna i documenti e la memoria. Commit** "App iPhone: prima versione su TestFlight".
