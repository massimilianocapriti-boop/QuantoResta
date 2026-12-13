# Casi di prova comuni del calcolo del mese

Ogni file `NN-nome.json` è un caso che il programma per il PC (C#) e l'app per iPhone (Swift) devono calcolare **allo stesso modo** (spec §9.4). Tutti i dati sono inventati.

```json
{
  "nome": "descrizione del caso",
  "oggi": "AAAA-MM-GG",
  "mese": "AAAA-MM",
  "dati": { "movimenti": [], "ricorrenti": [], "categorie": [], "regole": [], "impostazioni": {} },
  "atteso": { "…solo i campi da controllare…" }
}
```

- `dati` ha la stessa forma di `dati.json`. Le liste mancanti valgono vuote. Se `categorie` manca, si usano le categorie iniziali.
- `atteso` contiene i campi di `RisultatoMese` da controllare (`entrate`, `entrateStimate`, `quota`, `spostati`, `rientrati`, `messiDaParte`, `spese`, `speseFisse`, `speseVariabili`, `daPagare`, `tiRestano`, `giorniRimasti`, `alGiorno`), più due campi speciali:
  - `categorie`: oggetto `{ "<id categoria>": { "speso", "solito", "variazionePercento", "evidenzia" } }`. Si controllano solo i campi presenti, e `null` vuol dire "deve essere null".
    Con `"fissa": true/false` si sceglie la voce del gruppo giusto, perché la stessa categoria può comparire tra le spese fisse e tra quelle di tutti i giorni. Per controllarle tutte e due, la seconda chiave si scrive `"<id>|<etichetta>"` (per esempio `"casa|variabile"`): la parte dopo la barra è solo un'etichetta.
- **Spesa fissa:** è collegata a un pagamento (`ricorrente`) oppure la sua categoria è fissa. Il campo `fissa` della categoria vale quello scelto; se manca, sono fisse `bollette` e `abbonamenti`. Le categorie di sistema non sono mai fisse. Nel totale una spesa in contanti conta solo per la parte oltre i prelievi, e solo quella parte va tra le fisse.
  - `categorieAssenti`: elenco di id che **non** devono comparire tra le categorie del mese.
  - `saldi`: oggetto `{ "<conto>": centesimi }` con il saldo di ogni conto alla fine del giorno `oggi` (spec saldi-conti); `null` vuol dire "conto non seguito". Il saldo somma gli effetti dei movimenti validi dal primo `allineamento` del conto: `portafoglio` cambia il suo portafoglio, `carico` toglie dal conto e aggiunge al portafoglio, `giroconto` toglie dal conto e aggiunge ad `altroConto`, gli altri tipi cambiano il loro conto. Le carte hanno saldo negativo (da pagare).
- Gli importi sono in centesimi.
