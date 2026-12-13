# Risparmi: interesse annuo dei conti deposito e libretti — progetto breve

L'utente il 2026-12-12 ha scelto "saldo che cresce" e poi ha lasciato a me il resto ("facciamo quello che
vorresti fare tu"). Le scelte qui sotto sono mie, salvo quella del saldo che cresce.

## Perché
Per i conti deposito e i libretti l'utente vuole segnare la percentuale che dà la banca e vedere il saldo
crescere da solo tra un aggiornamento e l'altro, senza copiarlo spesso dall'app della banca.

## Obiettivi
- Nel modulo di un conto (nuovo e Modifica), una casella facoltativa **"Interesse annuo lordo, %"**:
  la percentuale del contratto, prima delle tasse (es. 3,25).
- Il **saldo cresce un po' ogni giorno**: dall'ultimo saldo copiato dalla banca fino a oggi, con gli
  interessi netti (tolto il 26% di tasse). Si scrive "stimato" ed entra nel totale dei Risparmi.
- Quando l'utente copia il saldo vero con "Aggiorna il saldo", la stima riparte da lì.
- Nella pagina del conto un riquadro **"Interesse annuo"**: la percentuale e "circa X € netti in un anno".
- Nel riepilogo, sotto il nome del conto: "Conto deposito o libretto · 3,25% l'anno".

## Non obiettivi
- Nessuna data di fine del vincolo né storico dei tassi: se la banca cambia il tasso, l'utente lo
  cambia con Modifica e la stima usa il nuovo tasso dall'ultimo saldo copiato.
- Niente imposta di bollo: cambia tra conto e libretto; la stima può essere un poco più alta.
- Niente interessi composti: la banca li aggiunge al saldo quando li versa, e l'utente lo ricopia.

## Approcci
1. **Solo vedere la percentuale:** proposto da me, scartato dall'utente: voleva il saldo che cresce.
2. **Un po' ogni giorno (scelto):** non serve sapere quando paga la banca; tra un versamento della banca
   e l'altro il saldo stimato è un po' più alto di quello nell'app.
3. **Solo quando la banca versa gli interessi:** coincide con l'app, ma serve sapere per ogni conto ogni
   quanto e da quando paga; un giorno sbagliato sposta il salto. Scartato.

## Come
- Dati: `Risparmio.tasso` (`decimal?`, percentuale lorda annua). Solo per `tipo = conto`: per gli altri
  tipi il programma lo toglie. Vuoto o 0 = nessuna crescita. Ammesso da 0 a 20, con al massimo 3
  decimali (i libretti ordinari danno anche 0,001%); fuori → 400 "L'interesse annuo deve essere tra 0 e 20%".
- Calcolo (`Risparmi.Calcola`), solo per un conto con tasso > 0 e ultimo saldo con data prima di oggi:
  - interesse netto al giorno = saldo del giorno × tasso / 100 × 0,74 / 365;
  - il saldo del giorno parte dall'ultimo saldo copiato e cambia con i movimenti «messo da parte» o
    «tolto» dopo quella data e fino a oggi (un movimento del giorno D frutta da D in poi); sotto zero
    non frutta;
  - saldo stimato = ultimo saldo + movimenti dopo quella data fino a oggi + interessi, arrotondato al
    centesimo alla fine;
  - il risultato ha `valore` = stima, `dataValore` = oggi, `stimato = true`, `saldoBanca` e
    `dataSaldoBanca` (l'ultimo saldo copiato), e il versato e il guadagno a oggi;
  - `interesseAnno` = valore (stimato o no) × tasso × 0,74 / 100, arrotondato al centesimo;
  - il grafico ha in più il punto di oggi con la stima.
- Finestra:
  - modulo: la casella appare solo con "Conto deposito o libretto", con la frase "Quello del contratto,
    prima delle tasse. Il saldo crescerà da solo ogni giorno, tolto il 26% di tasse.";
    controllo prima di salvare;
  - pagina del conto: riquadro "Saldo" con la nota "stimato · dalla banca X al giorno"; riquadro
    "Interesse annuo"; una nota che spiega che il saldo cresce da solo e riparte dal saldo copiato;
  - riepilogo: il tipo con la percentuale, la data "Al" con "stima".
