# Informativa sulla Privacy / Privacy Policy

*Ultimo aggiornamento: 29 ottobre 2026*

La presente Informativa sulla Privacy descrive le modalità di trattamento, archiviazione e protezione dei dati personali e dei contenuti gestiti dall'applicazione **Clipboard Manager**.

Clipboard Manager è un'applicazione open source per Windows progettata secondo il principio della **privacy-by-design** e con un'architettura **completamente locale (offline-first)**.

---

## 1. Principi Fondamentali

- **Nessuna connessione remota**: L'applicazione non effettua chiamate di rete, non comunica con server esterni, né integra servizi cloud, webhook o API di terze parti.
- **Nessuna telemetria né tracciamento**: Non vengono raccolti dati analitici, identificativi del dispositivo, né statistiche sull'utilizzo.
- **Dati esclusivamente locali**: Tutti i contenuti memorizzati risiedono unicamente sul dispositivo dell'utente.

---

## 2. Tipologia dei Dati Trattati

L'applicazione monitora e memorizza i contenuti che l'utente copia esplicitamente negli appunti di sistema di Windows per consentirne la consultazione e il ripristino:

- **Testi, formati RTF e HTML**: Snippet di testo, blocchi di codice, formattazioni avanzate e collegamenti.
- **Immagini**: Screenshot e bitmap copiati negli appunti.
- **Elenchi di file**: Percorsi di file e cartelle copiati da Esplora File (`FileDrop`).
- **Metadati tecnici**: Data e ora di cattura, applicazione sorgente (nome dell'eseguibile), dimensione in byte, conteggio degli utilizzi, tag, gruppi e scorciatoie da tastiera associate.

---

## 3. Rispetto della Privacy degli Appunti di Sistema

Clipboard Manager rispetta nativamente le direttive di privacy standard del sistema operativo Windows e dei gestori di password (es. Bitwarden, 1Password, KeePass):

1. **Riconoscimento dei marker di esclusione**: L'applicazione non acquisisce i dati contrassegnati con:
   - `ExcludeClipboardContentFromMonitorProcessing`
   - `CanIncludeInClipboardHistory` impostato a `0`
2. **Esclusione applicazioni**: L'utente può configurare una lista di applicazioni escluse (es. password manager, browser privati) per cui la cattura è sempre inibita.
3. **Pausa della cattura**: È possibile sospendere temporaneamente o a tempo indeterminato la registrazione degli appunti direttamente dall'area di notifica.
4. **Protezione in fase di incolla**: Quando viene incollata una voce protetta (es. password), l'applicazione segnala al sistema operativo di escludere il valore dalla sincronizzazione cloud (`CanUploadToCloudClipboard = 0`) e dalla cronologia di sistema (`CanIncludeInClipboardHistory = 0`).

---

## 4. Memorizzazione e Sicurezza dei Dati

- **Posizione dei dati**: Il database locale e le impostazioni sono salvati nella cartella utente di Windows:
  `%LOCALAPPDATA%\ClipboardManager\clipboard.db`
- **Crittografia a riposo (Password / Dati Sensibili)**:
  - Le clip contrassegnate come **Password** hanno il payload cifrato a riposo tramite **Windows DPAPI** (`DataProtectionScope.CurrentUser`), vincolando la decifratura esclusivamente all'account Windows corrente.
  - Per tali clip, le miniature grafiche e l'indicizzazione OCR vengono azzerate per evitare fughe di informazioni visive o testuali.
- **Cancellazione sicura nel database**: Il database SQLite opera con la direttiva `PRAGMA secure_delete=ON`, che sovrascrive i blocchi di memoria su disco all'eliminazione di un record per ostacolare il recupero forense.
- **Esportazione e Backup**:
  - Le esportazioni in chiaro (JSON) **escludono automaticamente** tutte le clip protette/password.
  - I backup portabili protetti (`.clipbak`) cifrano l'intero archivio utilizzando **AES-256-GCM** con chiave derivata tramite **PBKDF2** e password minima obbligatoria di 12 caratteri.

---

## 5. Riconoscimento Ottico dei Caratteri (OCR)

La funzionalità di estrazione del testo dalle immagini acquisite:
- Viene eseguita **esclusivamente sul dispositivo locale** sfruttando le API native del sistema operativo (`Windows.Media.Ocr.OcrEngine`).
- Nessuna immagine viene trasmessa a servizi di elaborazione online o motori cloud di terze parti.
- L'OCR è automaticamente disabilitato per tutti i contenuti protetti o contrassegnati come password.

---

## 6. File di Registro e Diagnostica (Log)

L'applicazione genera file di log locali nella cartella:
`%LOCALAPPDATA%\ClipboardManager\logs\`

- I log registrano esclusivamente informazioni tecniche (avvio, eccezioni applicative, errori di accesso a risorse).
- **Nessun contenuto degli appunti, credenziale o dato personale viene inserito nei log.**
- I file di log vengono eliminati automaticamente dopo 30 giorni di conservazione.

---

## 7. Controllo e Diritti dell'Utente (GDPR / Sovranità sui Dati)

L'utente ha il pieno e totale controllo sui propri dati in qualsiasi momento:

- **Accesso e consultazione**: Tutti i dati salvati sono consultabili tramite l'interfaccia dell'applicazione.
- **Cancellazione (Diritto all'oblio)**: L'utente può rimuovere singole clip, cancellare selezioni multiple, svuotare l'intera cronologia o pianificare la scadenza automatica temporale delle clip temporanee.
- **Portabilità**: L'intero archivio o selezioni specifiche possono essere esportati in formato JSON aperto o come database SQLite completo.
- **Disinstallazione e rimozione totale**: La disinstallazione dell'applicazione e la cancellazione manuale della cartella `%LOCALAPPDATA%\ClipboardManager` rimuove definitivamente qualsiasi dato, impostazione o registro generato dal software.

---

## 8. Modifiche a questa Informativa

Eventuali aggiornamenti a questa informativa sulla privacy saranno pubblicati all'interno di questo repository. Essendo il codice sorgente completamente aperto, qualsiasi modifica alle modalità di trattamento o alle dipendenze è pubblicamente verificabile tramite la cronologia dei commit.

---

## 9. Contatti

Per domande relative alla privacy, alla sicurezza o al codice sorgente dell'applicazione, è possibile aprire una *Issue* o una *Discussion* su questo repository GitHub.

