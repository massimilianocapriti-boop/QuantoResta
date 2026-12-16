# I risparmi nella Home — progetto breve

**Perché:** l'utente vuole vedere nella Home, accanto ai soldi dei conti di tutti i giorni, quanto ha
messo da parte (fondi pensione, conti deposito, libretti, polizze, azioni) senza aprire la pagina
Risparmi.

**Obiettivi**
- Un riquadro "I tuoi risparmi" nella colonna sinistra della Home, subito sotto "Nei tuoi conti".
- Una riga per ogni tipo presente, con il numero di voci tra parentesi e la somma dei valori:
  "Fondi pensione (n)", "Conti deposito e libretti (n)", "Polizze e investimenti (n)", "Azioni (n)".
  Ordine fisso: fondi, conti deposito, polizze, azioni. Un tipo senza voci non compare.
- In fondo "Totale dei risparmi": lo stesso numero della pagina Risparmi (`/api/risparmi` → `totale`).
- Link "Vedi tutti" che porta a `#risparmi`.
- Le voci senza valore sono scritte sotto ("«X» non ha ancora un valore: non entra nel totale"),
  come nella pagina Risparmi.
- L'occhio nasconde anche queste cifre.

**Non obiettivi:** un totale "conti + risparmi" (l'utente non l'ha chiesto); guadagni e percentuali
nella Home (restano nella pagina Risparmi); modifiche al programma C#.

**Vincoli:** si vede solo nel mese in corso, come "Nei tuoi conti". Se il calcolo dei risparmi non
risponde, la Home si apre lo stesso, senza il riquadro. Senza nessun risparmio il riquadro non c'è.

## Approcci considerati
1. **Raggruppare nella finestra (scelto).** La finestra chiede `/api/risparmi`, che dà già voci,
   azioni e totale; una funzione pura raggruppa per tipo. Nessuna modifica al C#, la funzione si
   prova con `node --test`.
2. **Un nuovo indirizzo nel programma C#** che dà i gruppi già fatti. Più codice e più test per un
   lavoro che i dati esistenti già permettono.
3. **Solo il totale, senza righe per tipo.** Più semplice, ma l'utente ha nominato i tipi
   (pensioni integrative, libretti, conti deposito): vuole vederli separati.

## Lasciato a chi costruisce
Nomi delle classi CSS, testi minori e il posto della funzione di raggruppamento.
