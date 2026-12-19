# SMS della carta di credito BPER (progetto breve)

Data: 19/12/2026. Approvato dall'utente ("si vai carica").

## Perché

Gli SMS Nexi diventano già spese da sole. Anche la carta di credito BPER manda un SMS a ogni
pagamento, ma l'app non lo legge: l'automazione cerca "richiesta autorizzazione" e l'SMS BPER dice
"richiesta un'autorizzazione". L'utente vuole che anche quei pagamenti si segnino da soli.

## Cosa fa

- L'azione «Segna spesa da SMS» riconosce anche l'SMS BPER (valori inventati):
  `E' stata richiesta un'autorizzazione di 12.34 EUR - carta BPER 000 - 05/01 h 18.30 - NEGOZIO ESEMPIO. Info 000 0000`
- Ne fa una spesa provvisoria sulla **carta di credito BPER** (conto `bpercredito`), con fonte `sms`:
  - importo prima di `EUR`, con il punto per i decimali (stesse regole degli importi Nexi);
  - giorno `gg/mm` senza anno (stessa regola di Capodanno), ora `h hh.mm`;
  - esercente dopo la data, senza il `. Info …` finale.
- L'SMS non dice se è il Bancomat o la carta di credito. Secondo l'utente gli SMS BPER vengono dalla
  carta di credito, quindi vanno tutti lì. Se un giorno arriva un SMS BPER del Bancomat, si rivede.
- Le cifre della carta non si salvano mai, nemmeno negli SMS "da controllare" ("carta BPER ••••").
- L'automazione resta una sola. Nei passi dell'app la parola diventa `autorizzazione`, che c'è in
  tutti e due gli SMS. Il testo di Impostazioni → SMS delle carte parla di Nexi e BPER. La prova con
  l'SMS di esempio mostra la carta giusta.

## Non fa

- Niente scelta della carta nelle impostazioni: non serve finché manda SMS solo la carta di credito.
- Niente cambi al PC: accetta già spese `bpercredito` provvisorie dall'iPhone.

## Approcci

- **Scelto:** un secondo modello di SMS in `LettoreSMS`, accanto a quello Nexi, con lo stesso
  risultato (spesa provvisoria) e il conto `bpercredito`.
- Scartato: scegliere la carta nelle impostazioni dell'app (in più, inutile con una carta sola).
- Scartato: riconoscere la carta dalle ultime cifre (vorrebbe dire salvarle).
