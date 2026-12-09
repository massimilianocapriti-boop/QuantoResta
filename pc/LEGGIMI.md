# Quanto Resta per Windows

Il programma ti dice quanto ti resta da spendere fino a fine mese e dove vanno i soldi.
Gira solo sul tuo PC: nessun account, nessun dato su internet.

## Come si apre

- Dal menu Start o dal desktop: **Quanto Resta**.
- Si avvia da solo quando accendi il PC e resta vicino all'orologio (la moneta con l'euro).
  Doppio clic sulla moneta, oppure clic destro → **Apri Quanto Resta**. Per chiuderlo del tutto: clic destro → **Esci**.
- La finestra è una pagina di Edge senza barra degli indirizzi. Se chiudi la finestra il programma
  continua a lavorare vicino all'orologio: legge le buste paga e fa le copie di sicurezza.

## Come si compila

Serve solo Windows: il compilatore C# è già dentro Windows (.NET Framework 4).

1. Apri PowerShell nella cartella del progetto.
2. Lancia `& .\pc\compila.cmd`.
3. Se Quanto Resta era chiuso, la versione nuova è subito in `pc\bin\QuantoResta.exe`.
   Se era aperto, in alto nella finestra compare **Aggiorna ora**: un clic e si riapre aggiornato.

La prima volta, per avere i collegamenti nel menu Start e sul desktop:
`powershell -ExecutionPolicy Bypass -File .\pc\crea-collegamenti.ps1`

## Dove stanno i dati

| Cosa | Dove |
|---|---|
| I tuoi dati | `%LOCALAPPDATA%\QuantoResta\dati.json` |
| La versione precedente | `%LOCALAPPDATA%\QuantoResta\dati.json.bak` (rifatta a ogni salvataggio) |
| Il registro di quello che fa il programma | `%LOCALAPPDATA%\QuantoResta\registro.txt` |
| Le copie di sicurezza | `OneDrive\Documenti\Quanto Resta\Backup\` (una al giorno, tiene le ultime 30) |
| Le buste paga che legge | `OneDrive\Documenti\Buste paga\` (le controlla ogni 10 minuti) |

Per aprire la cartella dei dati scrivi `%LOCALAPPDATA%\QuantoResta` nella barra di Esplora file.

Se `dati.json` si rovina, il programma usa da solo `dati.json.bak` e mette da parte il file rovinato
come `dati.json.rovinato-<data>`, senza cancellarlo.

## Come si ripristina una copia di sicurezza

1. Chiudi Quanto Resta del tutto: clic destro sulla moneta vicino all'orologio → **Esci**.
2. Apri `OneDrive\Documenti\Quanto Resta\Backup\` e scegli il giorno, per esempio `2026-12-08.json`.
3. Copialo in `%LOCALAPPDATA%\QuantoResta\`.
4. Lì rinomina il `dati.json` attuale in `dati-vecchio.json` (così non perdi niente),
   poi rinomina la copia in `dati.json`.
5. Riapri Quanto Resta dal menu Start.

## Le buste paga

Il programma legge da solo i PDF delle buste nella cartella qui sopra e mette il netto come entrata.
Il netto con valuta dal 25 in poi conta per il mese dopo (lo stipendio di fine novembre è per dicembre).
Per leggere i PDF usa `pdftotext`, che arriva con Git per Windows. Se manca, le buste non vengono lette.

## Per chi sviluppa

- Test della logica: `& .\pc\test\compila-test.cmd` (da PowerShell).
- Test delle funzioni della pagina: `node --test pc/test/js/`.
- I casi di calcolo condivisi con l'app iPhone sono in `fixtures/calcolo/` (vedi il loro LEGGIMI).
- Il programma risponde solo su `127.0.0.1:47816` e solo alle richieste della sua finestra.
