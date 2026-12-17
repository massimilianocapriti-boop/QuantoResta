# Revolut come conto e "Sposta soldi" verso e dai risparmi — progetto breve

**Perché:** l'utente paga anche con la carta Revolut (conto principale, separato dal conto deposito con
gli interessi, che resta un risparmio) e sposta soldi tra i conti e i risparmi. Oggi non può segnare
né l'una né l'altra cosa: "Nuova spesa" non ha Revolut e "Sposta soldi" elenca solo i conti.

**Obiettivi**
- **Revolut tra i conti** (id `revolut`, nome "Revolut", tipo conto): compare in "Nei tuoi conti"
  dopo il Conto BPER, all'inizio "non ancora impostato"; il suggerimento del saldo dice di scrivere
  il saldo del conto principale, senza il conto deposito.
- **Nuova spesa → Carta:** Bancomat BPER, Credito BPER, Nexi, Revolut; sul PC e nell'app iPhone.
- **Sposta soldi verso un risparmio** (A = un fondo, una polizza o un conto deposito): un movimento
  "spostamento" collegato al risparmio, con l'importo in meno sul conto di partenza. Sale il versato
  del risparmio (e il saldo stimato se ha l'interesse), sale "Messi da parte" del mese, quindi
  "Ti restano" scende.
- **Sposta soldi da un risparmio** (Da = un risparmio): lo stesso movimento con l'importo in più sul
  conto di arrivo ("Ripreso dai risparmi"): il versato scende, "Messi da parte" scende.
- Da e A tutti e due risparmi: non si può ("Scegli almeno un conto").
- La spiegazione sotto Da/A dice in parole semplici cosa succede, come già per giroconti e ricariche.

**Non obiettivi:** spese pagate direttamente da un risparmio; spostamenti tra due risparmi; leggere i
movimenti di Revolut da un file.

**Vincoli:** il programma C# sa già contare gli "spostamento" con il risparmio collegato (versato,
saldo stimato, "Messi da parte", codice richiesto): sul PC cambia l'elenco dei conti e la finestra.
L'app iPhone ha bisogno di una build nuova su TestFlight (con il sì dell'utente prima di avviarla).

## Approcci considerati
1. **Revolut conto separato dal risparmio Revolut (scelto, approvato dall'utente "si").** Rispecchia
   l'app Revolut (conto principale e conto deposito sono separati); gli spostamenti tra i due passano
   da "Sposta soldi".
2. **Spese pagate dal risparmio Revolut.** Il valore di un risparmio non scende con le spese: andrebbe
   cambiato il calcolo dei risparmi e "Ti restano" mescolerebbe spese e risparmi.
3. **Solo il nome Revolut nella spesa, senza saldo.** Il saldo di Revolut non tornerebbe mai con la banca.

## Lasciato a chi costruisce
La funzione pura che costruisce il movimento di "Sposta soldi", i testi delle descrizioni dei movimenti.
