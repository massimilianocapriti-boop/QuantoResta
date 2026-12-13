# Nuova impaginazione della finestra PC — progetto

Data: 2026-12-10 · Stato: approvato dall'utente (prova della Home vista e accettata: "va bene").

## Perché
All'utente non piace come è impaginata la finestra del PC: una colonna stretta al centro con le schede in alto e molto spazio vuoto ai lati. Come riferimento ha indicato FineMese per Windows, da cui prendiamo l'organizzazione dello schermo, non il nome né l'aspetto (progetto generale, §1).

## Obiettivi
- Usare tutta la larghezza della finestra: menu a sinistra, contenuto in colonne.
- Vedere nella Home, senza scorrere e a colpo d'occhio, quanto resta, dove va la busta, cosa c'è da pagare e le ultime spese.
- Mostrare in chiaro le scadenze dei pagamenti ("Domani", "Tra 5 giorni", "In ritardo di 3 giorni").
- Segnalare dal menu che c'è qualcosa da fare: spese da sistemare e pagamenti in ritardo.

## Cosa non fa
- Non cambia i calcoli né i dati: cambiano solo `pagina.html`, `stile.css`, `app.js` e i testi di `formato.js`.
- Non aggiunge sezioni che il programma non sa ancora fare (risparmi, previsioni, patrimonio, collegamento all'iPhone).
- Non copia colori, sfumature, icone o nome di FineMese: restano il verde petrolio e la moneta d'oro di Quanto Resta.

## Strade considerate
1. **Rifare l'interfaccia web che c'è già (scelta).** Stessi quattro file serviti dal programma, stesse API: il lavoro resta nell'interfaccia, i calcoli testati non si toccano.
2. Un'interfaccia nuova con una libreria (React o simili): scartata, perché serve un passaggio di compilazione che oggi non c'è e il programma deve restare un solo EXE compilato con `csc`.
3. Solo ritocchi di stile alla pagina attuale: scartata, perché non risolve il problema, cioè una colonna stretta in mezzo allo schermo.

## Come è fatta (decisa con l'utente sulla prova)
- **Menu a sinistra** (verde petrolio, moneta d'oro): Home, Spese, Pagamenti, Anno; in fondo Impostazioni e "Nascondi importi". Accanto a Spese il numero delle spese da sistemare (giallo), accanto a Pagamenti quello dei pagamenti in ritardo (rosso).
- **Barra in alto**: a sinistra la parte della vista (mese con frecce e i 12 mesi per Home e Spese, anno per Anno, titolo per le altre); a destra la ricerca in tutti i mesi e "+ Spesa", sempre presenti.
- **Home**:
  - a sinistra:
    - il riquadro "Ti restano": cifra grande, giorni a fine mese, quanto al giorno;
    - la barra "dove vanno le entrate", con già spesi, messi da parte, ancora da pagare (a righe) e ti restano, e quattro riquadri con le cifre;
    - l'avviso delle spese da sistemare;
    - tre pulsanti rapidi: spesa in contanti, spesa con la carta, entrata;
    - "Dove vanno i soldi", le categorie con una tacca per "di solito";
  - a destra:
    - "Da pagare questo mese", con la scadenza in chiaro e un cerchietto "pagato" che apre la spesa già compilata;
    - "Ultime spese".
- **Spese, Pagamenti, Anno, Impostazioni**: stesso stile a riquadri, su due colonne quando la finestra è larga.
- Tema chiaro e scuro come oggi (segue Windows).

## Lasciato a chi costruisce
L'impaginazione di Spese, Pagamenti, Anno e Impostazioni nello stile della Home; la larghezza sotto la quale si passa a una colonna; la dimensione iniziale della finestra.
