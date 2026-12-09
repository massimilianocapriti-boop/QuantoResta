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
- `atteso` contiene i campi di `RisultatoMese` da controllare (`entrate`, `entrateStimate`, `quota`, `spostati`, `rientrati`, `messiDaParte`, `spese`, `daPagare`, `tiRestano`, `giorniRimasti`, `alGiorno`), più due campi speciali:
  - `categorie`: oggetto `{ "<id categoria>": { "speso", "solito", "variazionePercento", "evidenzia" } }`. Si controllano solo i campi presenti, e `null` vuol dire "deve essere null".
  - `categorieAssenti`: elenco di id che **non** devono comparire tra le categorie del mese.
- Gli importi sono in centesimi.
