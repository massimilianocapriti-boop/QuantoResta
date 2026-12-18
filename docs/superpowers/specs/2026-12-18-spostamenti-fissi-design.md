# Spostamenti fissi ("Ripeti" in Sposta soldi) — progetto breve

Data: 18/12/2026. Approvato dall'utente in chat ("si va bene") sulla proposta qui sotto.

## Perché

Ogni mese la banca addebita da sola lo stesso versamento verso un risparmio (per esempio una
pensione integrativa). Oggi l'utente deve rifare ogni mese "Sposta soldi" a mano; se lo mette tra i
Pagamenti diventa una spesa, che abbassa "Ti restano" come soldi spesi e non entra nel versato del
risparmio. Vuole che lo spostamento si ripeta da solo.

## Cosa fa

- Nella finestra **Sposta soldi** una casella **Ripeti** con "Quanto spesso" (ogni mese, 2, 3, 6
  mesi, ogni anno) e una data di fine facoltativa ("Fino al").
- Con "Ripeti" il programma salva uno **spostamento fisso** e, **da solo**, nel giorno previsto
  segna lo spostamento: uguale a quello fatto a mano (stesso tipo, conti, risparmio, descrizione).
  Se il PC è spento quel giorno, lo segna appena il programma lavora (all'avvio e ogni 10 minuti).
- Se la data scelta è oggi o passata, lo spostamento di quella data si segna subito.
- **"Ti restano"**: dal 1° del mese i versamenti fissi verso un risparmio non ancora segnati contano
  già tra i "Messi da parte" (non come spese): messi da parte = max(quota, spostati + da spostare)
  − rientrati.
- **Pagamenti** ha un gruppo nuovo **"Spostamenti fissi"**: nome, quanto spesso, prossima data,
  importo. Toccando una riga si cambiano importo, frequenza e fine, oppure si ferma la ripetizione
  ("Non ripetere più"). Salvare e fermare chiedono il codice di sblocco.
- Vale per ogni spostamento (anche conto → conto, prelievi, ricariche); solo quelli verso un
  risparmio toccano "Ti restano".
- Solo programma PC. L'app iPhone non cambia (riceve "Ti restano" già calcolato).

## Non obiettivi

- Riconoscere l'addebito vero tra i movimenti importati della banca (l'importazione non c'è ancora).
- Una spunta di conferma mensile (scartata dall'utente: lo vuole automatico).
- Spostamenti fissi tra due risparmi (già esclusi da Sposta soldi).

## Anti-obiettivi (fallirebbe anche se "funziona")

- Lo stesso spostamento segnato due volte, anche dopo aver cambiato le date o l'importo.
- Uno spostamento cancellato a mano (un mese l'addebito è saltato) che ricompare da solo.
- Versamenti contati due volte in "Ti restano" (una volta "da spostare" e una volta "spostati").
- Dati veri nel repository: test e prove usano solo nomi e cifre inventati.

## Approcci considerati

1. **Spostamento fisso automatico (scelto dall'utente)**: comodo, l'addebito della banca parte
   sempre; se un mese salta, si elimina lo spostamento o si usa Allinea.
2. **Promemoria con spunta**, come i Pagamenti: più sicuro, ma va ricordato ogni mese. Scartato.
3. **Allargare i Pagamenti** (un pagamento che diventa spostamento): toccherebbe riconoscimento,
   "Da pagare" e suggerimenti dei Pagamenti, tutti pensati per le spese. Scartato per il rischio.

## Decisioni prese da me (da controllare)

- Dati: una raccolta nuova `spostamentiFissi` con il movimento modello, `frequenzaMesi`, `inizio`,
  `fine`. I movimenti creati portano `spostamentoFisso` (id) e `dataPrevista`.
- **Si segnano solo le date dei mesi dopo quello dell'ultima già segnata** (contando anche quelle
  eliminate): così un cambio di giorno o di importo non crea doppioni e uno spostamento eliminato non torna.
- Il collegamento al fisso lo conserva il server quando si modifica a mano uno spostamento creato.
- Un addebito già fatto nel mese: si usa "Ripeti" con la data dell'addebito, e quello si segna subito.
- I movimenti creati hanno fonte `fisso`.
