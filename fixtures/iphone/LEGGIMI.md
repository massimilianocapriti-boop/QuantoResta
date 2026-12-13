# Casi di prova comuni tra PC e iPhone

I file di questa cartella li leggono sia i test C# del PC (`pc/test`) sia i test Swift dell'app
(`ios/QuantoRestaCore/Tests`). Servono a essere sicuri che i due lati facciano la stessa cosa:
se cambia il formato da una parte, un test fallisce dall'altra.

Contengono solo dati inventati: niente importi, nomi o SMS veri.

| File | Cosa controlla |
|---|---|
| `busta.json` | La busta cifrata AES-256-GCM: con la stessa chiave, lo stesso nonce e lo stesso testo, C# e Swift devono dare gli stessi byte (`nonce ‖ cifrato ‖ tag`, dati associati `quantoresta-v1`). Creato con `crypto` di Node, un'implementazione indipendente da tutte e due. |
| `riepilogo.json` | Il riepilogo del mese che il PC manda al telefono, calcolato su dati inventati fissi. |
| `codice.json` | La verifica del codice di sblocco (PBKDF2-SHA256 + HMAC "verifica"), per il codice inventato "123456". Creato con Node. |

Se un file va cambiato, va cambiato per tutti e due i lati nello stesso commit.
