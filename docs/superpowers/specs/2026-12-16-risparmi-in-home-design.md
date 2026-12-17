# I risparmi nella Home — progetto breve

**Perché:** l'utente vuole vedere nella Home, accanto ai soldi dei conti di tutti i giorni, quanto ha
messo da parte (fondi pensione, conti deposito, libretti, polizze, azioni) senza aprire la pagina
Risparmi.

**Obiettivi**
- Un riquadro "I tuoi risparmi" nella colonna sinistra della Home, subito sotto "Nei tuoi conti".
- Ogni voce su una riga sua, con il suo nome e sotto il tipo ("Fondo pensione", "Conto deposito o
  libretto", "Polizza o investimento"): prima i fondi pensione, poi i conti deposito, poi le polizze,
  nell'ordine della pagina Risparmi. L'utente, il 16/12, dopo aver visto la prima versione con le voci
  raggruppate per tipo, ha chiesto i fondi pensione separati e poi "si anche quelli" per i conti
  deposito; le polizze seguono per coerenza (scelta mia: ora non ne ha). In fondo ogni titolo
  posseduto con il suo nome e sotto "Azione · SIGLA" (l'utente, 17/12: "il nome dell'azione al posto
  di Azioni (1)"). Se un titolo non ha il prezzo, il programma toglie tutte le azioni dal totale: allora
  nessun titolo mostra la cifra e i loro nomi vanno nella nota delle voci senza valore.
- In fondo "Totale dei risparmi": lo stesso numero della pagina Risparmi (`/api/risparmi` → `totale`).
- Il guadagno (l'utente, 17/12: "metti anche il guadagno"): sotto la cifra di ogni riga, in verde o in
  rosso con la percentuale, e sotto il totale "Guadagno …", calcolato come nella pagina Risparmi (voci
  con un valore più le azioni intere, compresi i titoli già venduti, sul versato alla stessa data).
- Link "Vedi tutti" che porta a `#risparmi`.
- Le voci senza valore sono scritte sotto ("«X» non ha ancora un valore: non entra nel totale"),
  come nella pagina Risparmi.
- L'occhio nasconde anche queste cifre.

**Non obiettivi:** un totale "conti + risparmi" (l'utente non l'ha chiesto); il versato e le date dei
valori nella Home (restano nella pagina Risparmi); modifiche al programma C#.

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
