# Risparmi: conti deposito e libretti — progetto breve

Approvato dall'utente il 2026-12-12 ("si").

## Perché
L'utente ha soldi anche in conti deposito e libretti e li vuole nel totale dei Risparmi. Oggi si possono
già aggiungere come "Polizza o investimento", ma quella scritta confonde nella tabella e nella pagina.

## Obiettivi
- Un terzo tipo di risparmio, **"Conto deposito o libretto"**, accanto a "Fondo pensione" e
  "Polizza o investimento".
- Per questo tipo la finestra parla di **saldo**: "Saldo", "Aggiorna il saldo", "Saldo e versato nel tempo".
- Spariscono le scelte che non servono: testo in busta e "Quote × valore pubblico".
- Calcolo identico agli altri: versato, saldo, guadagno (gli interessi); entra nel totale dei Risparmi;
  i movimenti «messo da parte» si collegano come per gli altri.

## Non obiettivi
- Nessun avviso di scadenza per i conti vincolati (l'utente lo chiederà se serve).
- Nessuna lettura automatica del saldo: servirebbero le credenziali della banca, che non si usano.

## Approcci
1. **Nessuna modifica:** usare "Polizza o investimento". Costo zero, ma le scritte sono sbagliate. Scartato.
2. **Nuovo tipo `conto` (scelto):** stesso calcolo e stesse API, cambiano il tipo ammesso e le scritte.
3. **Etichette scelte dall'utente:** più libero ma più complicato da usare. Scartato.

## Come
- Dati: `Risparmio.tipo` ammette `conto`. Un conto ha sempre `modo = valore`: il programma rifiuta
  `quote` (400) e non ha mai il testo in busta.
- Finestra: tre segmenti nel modulo; con `conto` si nascondono busta, modo e pagina della quota;
  "Quanto vale" diventa "Saldo". Nella pagina del conto: riquadro "Saldo", pulsante "Aggiorna il saldo",
  grafico "Saldo e versato nel tempo", aggiornamenti "saldi copiati dalla banca". Nel riepilogo il tipo
  si legge "Conto deposito o libretto".
- Scelta del costruttore: il riquadro del guadagno di un conto si chiama "Interessi".
