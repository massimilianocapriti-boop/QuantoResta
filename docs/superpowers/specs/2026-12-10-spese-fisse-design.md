# Spese fisse e spese di tutti i giorni — progetto

Data: 2026-12-10 · Stato: approvato dall'utente ("parti con la divisione delle spese").

## Perché
L'utente vuole dividere le spese in due: quelle fisse (bollette, rate, abbonamenti, condominio…) e quelle di tutti i giorni (spesa, ristoranti, benzina…). Così vede quanto del mese è già impegnato e su quanto può davvero risparmiare, che è lo scopo dell'app.

## Approvato con l'utente
La bozza che ha visto:
```
Già spesi                 1.289 €
  Spese fisse               412 €   bollette, rate, condominio
  Di tutti i giorni         877 €   spesa, ristoranti, benzina…
Ancora da pagare (fisse)    402 €
```
- **Una spesa è fissa** se è collegata a un pagamento della pagina Pagamenti (`ricorrente`), oppure se la sua categoria è segnata come fissa.
- All'inizio sono fisse le categorie **Bollette** e **Abbonamenti**. Nelle Impostazioni ogni categoria ha una spunta "fissa".
- "Dove vanno i soldi" e la pagina Spese si dividono allo stesso modo.

## Strade considerate
1. **Fissa per collegamento o per categoria (scelta).** Il collegamento prende il condominio anche se sta in "Casa", la categoria prende le bollette importate che non sono ancora collegate a un pagamento.
2. Solo per categoria: scartata, perché "Casa" mescola il condominio (fisso) e la ferramenta (di tutti i giorni).
3. Solo per collegamento ai pagamenti: scartata, perché una bolletta non collegata finirebbe tra le spese di tutti i giorni.

## Come funziona
- **Calcolo (C#):**
  - ogni voce di spesa ha `fissa`;
  - `RisultatoMese` ha `speseFisse` e `speseVariabili`, con `speseFisse + speseVariabili = spese`;
  - ogni `VoceCategoria` ha `fissa`: la stessa categoria può comparire due volte, una per gruppo (per esempio Casa: condominio e ferramenta);
  - il "di solito" si calcola per gruppo e categoria;
  - `RiepilogoMese` (anno) ha `speseFisse`, e i totali per categoria dell'anno hanno `fissa`.
- **Contanti:** il prelievo conta subito come spesa di tutti i giorni ("Contanti da dividere"), come oggi. Una spesa in contanti che entra nel totale solo per la parte oltre i prelievi è fissa se segue la regola. Una bolletta pagata in contanti già prelevati compare quindi tra le categorie fisse, mentre nel totale quei soldi restano dentro il prelievo. È un caso raro e resta così.
- **Categorie:** il campo nuovo `fissa` può mancare; se manca vale il valore iniziale, cioè vero per `bollette` e `abbonamenti`. `GET /api/categorie` restituisce il valore già risolto e `POST /api/categorie` lo salva. Le categorie di sistema non sono mai fisse.
- **Interfaccia:**
  - colori: viola per le spese fisse (#6a4ce2 chiaro / #9887ef scuro), arancio per quelle di tutti i giorni, come oggi. La tavolozza è verificata;
  - nella Home il riquadro "Già spesi" mostra le due parti e la barra ha in ordine: di tutti i giorni, fisse pagate, fisse da pagare (a righe), messi da parte, ti restano;
  - "Dove vanno i soldi", il pannello di Spese e le categorie dell'anno sono divisi in due gruppi;
  - Spese si filtra anche per gruppo e le spese fisse hanno l'etichetta "fissa";
  - Impostazioni ha la spunta "fissa" per ogni categoria.
- **Casi comuni (fixtures):** un caso nuovo per le spese fisse; nelle categorie attese il campo `fissa` dice quale delle due voci si controlla.

## Non fa
Non legge le bollette dai PDF e non confronta le offerte: sono il lavoro successivo, quando l'utente manda le bollette di prova.
