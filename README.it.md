# Clipboard Manager

[![.NET 10.0](https://img.shields.io/badge/.NET-10.0--windows-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Piattaforma](https://img.shields.io/badge/Piattaforma-Windows%2010%20(1903+)%20%2F%2011-0078D6?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![Architettura](https://img.shields.io/badge/Architettura-WPF%20%7C%20MVVM%20%7C%20Win32-informational)](#architettura-e-stack-tecnologico)
[![Database](https://img.shields.io/badge/Storage-SQLite%20(WAL%20%2B%20SecureDelete)-003B57?logo=sqlite&logoColor=white)](https://sqlite.org/)
[![Licenza: GPL v3](https://img.shields.io/badge/Licenza-GPLv3-blue.svg)](LICENSE)
[![Privacy](https://img.shields.io/badge/Telemetria-0%25%20Offline-success.svg)](PRIVACY.md)
[![Prezzo](https://img.shields.io/badge/Prezzo-100%25%20Gratuito%20%26%20FOSS-brightgreen.svg)](#)
[![Lingue](https://img.shields.io/badge/Lingue-Italiano%20%7C%20English-brightgreen)](#localizzazione)

> **Clipboard Manager** è un'applicazione desktop per Windows potente, completa e ad alte prestazioni, realizzata in C# / WPF con .NET 10 e SQLite. Gestisce una cronologia organizzata e ricercabile di testi, HTML, RTF, immagini e percorsi di file, permettendo di cercare, trasformare, comporre, annotare e incollare contenuti all'istante—operando al **100% offline con zero telemetria cloud**.

*Disponibile anche in: [English](README.md)*

---

## Indice

- [Panoramica](#panoramica)
- [Screenshot](#screenshot)
- [Censimento Funzionalità](#censimento-funzionalità)
  - [1. Cronologia Virtualizzata e Motore di Ricerca](#1-cronologia-virtualizzata-e-motore-di-ricerca)
  - [2. Incolla Rapido, Coda per Moduli e Tasti Diretti F1–F12](#2-incolla-rapido-coda-per-moduli-e-tasti-diretti-f1f12)
  - [3. Editor Integrato di Annotazione Immagini e Censura Dati](#3-editor-integrato-di-annotazione-immagini-e-censura-dati)
  - [4. Trasformazioni Immediate del Testo (18 Tipi)](#4-trasformazioni-immediate-del-testo-18-tipi)
  - [5. Motore OCR Locale su Immagini (Windows WinRT)](#5-motore-ocr-locale-su-immagini-windows-winrt)
  - [6. Snippet Dinamici con Campi Interattivi](#6-snippet-dinamici-con-campi-interattivi)
  - [7. Regole Automatiche di Cattura e Routing Applicazioni](#7-regole-automatiche-di-cattura-e-routing-applicazioni)
  - [8. Sicurezza, DPAPI e Protezione Dati](#8-sicurezza-dpapi-e-protezione-dati)
  - [9. Manutenzione, Pulizia Automatica e Compattazione](#9-manutenzione-pulizia-automatica-e-compattazione)
  - [10. Backup, Portabilità e Archivi Cifrati (.clipbak)](#10-backup-portabilit%C3%A0-e-archivi-cifrati-clipbak)
  - [11. Composizione Avanzata di Selezioni Multiple](#11-composizione-avanzata-di-selezioni-multiple)
  - [12. Area di Notifica e Protezione Istanza Singola](#12-area-di-notifica-e-protezione-istanza-singola)
- [Architettura e Stack Tecnologico](#architettura-e-stack-tecnologico)
  - [Struttura del Progetto](#struttura-del-progetto)
  - [Tecnologie Core e Dipendenze](#tecnologie-core-e-dipendenze)
  - [Concorrenza, Canali e Protezione Memoria](#concorrenza-canali-e-protezione-memoria)
  - [Sicurezza Forense e Integrità File](#sicurezza-forense-e-integrit%C3%A0-file)
- [Scorciatoie da Tastiera](#scorciatoie-da-tastiera)
- [Guida Introduttiva](#guida-introduttiva)
  - [Prerequisiti](#prerequisiti)
  - [Compilazione da Sorgente](#compilazione-da-sorgente)
  - [Distribuzione Standalone (Self-Contained)](#distribuzione-standalone-self-contained)
- [Configurazione e Percorsi Dati](#configurazione-e-percorsi-dati)
- [Riepilogo Sicurezza e Riservatezza](#riepilogo-sicurezza-e-riservatezza)
- [Contributi e Community](#contributi-e-community)
- [Localizzazione](#localizzazione)
- [Autore e Licenza](#autore-e-licenza)

---

## Panoramica

Molti gestori di appunti scendono a compromessi su sicurezza, funzionalità o prestazioni: integrano sincronizzazioni cloud invasive, impiegano runtime pesanti basati su browser (Electron) o lasciano password e dati sensibili memorizzati in chiaro sul disco.

**Clipboard Manager** segue una filosofia opposta:
- **100% Gratuito e Open Source (FOSS)**: Rilasciato sotto la licenza copyleft GNU General Public License v3 (GPL-3.0).
- **100% Offline e Riservato**: Opera esclusivamente sul PC locale dell'utente. Nessuna chiamata di rete, nessuna telemetria remota, nessun tracciamento di terze parti e nessun account richiesto.
- **Protezione di Livello Enterprise per le Password**: Cifratura DPAPI automatica per i contenuti sensibili, azzeramento immediato dei buffer in memoria (`ZeroMemory`), export JSON protetti e archivi di backup cifrati con AES-256-GCM.
- **Prestazioni Native per Windows**: Progettato con .NET 10, WPF nativo ad accelerazione hardware, hook di sistema Win32 a basso livello e database SQLite in modalità WAL asincrona.

---

## Screenshot

### Finestra Principale Cronologia e Anteprima Testo
![Popup Principale e Anteprima Testo](docs/screenshots/copy-text.png)

### Cronologia Immagini e Anteprima Affiancata
![Cronologia Immagini e Anteprima](docs/screenshots/image-preview.png)

### Filtri per Tipologia e Gestione Gruppi
![Filtri e Gruppi](docs/screenshots/fiter-and-groups.png)

### Incolla Speciale e Trasformazioni Testo Immediate
![Incolla Speciale e Trasformazioni](docs/screenshots/paste-special.png)

### Editor Integrato di Annotazione Immagini e Censura
![Editor Immagini e Annotazioni](docs/screenshots/edit-image.png)

### Proprietà Clip e Protezione DPAPI
![Proprietà Clip e Protezione DPAPI](docs/screenshots/clip-properties.png)

### Impostazioni e Personalizzazione Applicazione
![Impostazioni e Personalizzazione](docs/screenshots/settings.png)

---

## Censimento Funzionalità

### 1. Cronologia Virtualizzata e Motore di Ricerca
- **Paginazione Virtualizzata**: Scorrimento a 60 FPS attraverso decine di migliaia di elementi grazie a un controllo virtualizzato che carica blocchi da 100 elementi su richiesta.
- **Ricerca Letterale Immediata**: Ricerca multi-termine su testo, descrizioni utente, tag e **testo estratto tramite OCR** dalle immagini. I caratteri speciali come `%` e `_` sono cercati letteralmente.
- **Filtri Multi-Dimensionali**:
  - Filtro per tipo di contenuto: Testo semplice, Immagini, File (`FileDrop`), Link web, HTML, RTF.
  - Filtro per stato: Bloccati in cima (Pin), Preferiti (Star), Importanti, Temporanei, Snippet.
  - Filtro per origine: Nome eseguibile dell'applicazione sorgente, Gruppi/Cartelle di progetto, intervallo di date.
- **Deduplicazione Intelligente**: L'acquisizione di una copia identica aggiorna la data di ultimo utilizzo senza frammentare la cronologia con doppioni.

### 2. Incolla Rapido, Coda per Moduli e Tasti Diretti F1–F12
- **Modalità di Incolla Principali**:
  - `Invio`: Incolla il contenuto nel formato originale completo (HTML/RTF/Immagine/File).
  - `Shift+Invio`: Incolla forzato come **testo semplice** (rimuove stili, colori, font e formattazioni).
- **Coda per Compilazione Moduli ("Una clip alla volta")**:
  - Seleziona più elementi e inseriscili nella coda di sessione.
  - Posizionati nel modulo di destinazione e premi `Ctrl+Invio` per incollare gli elementi in sequenza nei campi successivi, azzerando i continui cambi di finestra.
- **Tasti Funzione Diretti (`F1`–`F12`)**: Assegna tasti funzione rapidi agli snippet o blocchi di codice usati più di frequente per incollarli con un solo tocco mentre il popup è visibile.
- **Riconoscimento Finestre Elevate**: Rileva automaticamente le finestre con privilegi di Amministratore (UAC) e ripristina lo stato del focus prima dell'invio dei tasti.

### 3. Editor Integrato di Annotazione Immagini e Censura Dati
Non occorre avviare editor esterni per spiegare o ripulire uno screenshot:
- **Strumenti Vettoriali**: Penna a mano libera, evidenziatore semitrasparente, rettangoli, cerchi, frecce direzionali e linee rette.
- **Badge Numerati Sequenziali**: Inserisci cerchietti numerati (1, 2, 3...) con incremento automatico per guide e documentazione immediata.
- **Censura e Protezione Dati**:
  - **Pixelatura**: Sfoca zone riservate con effetto mosaico.
  - **Copertura Opaca (Censura definitiva)**: Sovrascrive aree opache direttamente sui byte dell'immagine esportata prima della condivisione.
- **Ritaglio e Undo/Redo**: Ritaglio veloce con cronologia completa di annullamento e ripristino per qualsiasi operazione grafica.
- **Flusso di Lavoro Immediato**:
  - **Incolla Subito**: Copia l'immagine modificata e la inietta all'istante nella finestra attiva precedente.
  - **Salva / Copia**: Esporta in file PNG/JPEG o copia negli appunti.

### 4. Trasformazioni Immediate del Testo (18 Tipi)
Modifica istantaneamente il testo prima dell'incolla tramite l'apposita finestra di trasformazione:
- **Maiuscole / Minuscole**: `MAIUSCOLO`, `minuscolo`, `Iniziali Maiuscole`.
- **Casing per Sviluppatori**: `camelCase`, `PascalCase`, `snake_case`, `kebab-case`.
- **Pulizia Spazi e Righe**: Rimuovi spazi ai bordi per riga, elimina righe vuote, converti in riga singola.
- **Formattazione Codice & Dati**:
  - **JSON**: Formatta, indenta e valida JSON.
  - **XML**: Indenta e normalizza XML senza espansione di entità esterne.
  - **SQL**: Indenta parole chiave e clausole SQL preservando rigorosamente commenti e letterali stringa.
- **Web & Codifiche**: URL Encode/Decode, codifica e decodifica entità HTML.

### 5. Motore OCR Locale su Immagini (Windows WinRT)
- **OCR 100% Offline**: Utilizza il motore `Windows.Media.Ocr.OcrEngine` integrato in Windows 10/11.
- **Elaborazione in Background**: Una coda asincrona dedicata analizza le immagini senza rallentare l'interfaccia utente.
- **Screenshot Ricercabili**: Il testo riconosciuto viene associato alla voce, rendendo le immagini ricercabili dalla barra principale.
- **Supporto Lingue**: Riconosce qualsiasi language pack OCR installato in Windows.

### 6. Snippet Dinamici con Campi Interattivi
- **Segnaposto Dinamici**: Salva modelli riutilizzabili contenenti variabili di sistema come `{date}`, `{time}` e campi personalizzati come `{nome_cliente}` o `{numero_ticket}`.
- **Compilazione Interattiva**: Al momento dell'incolla, Clipboard Manager richiede i valori mancanti tramite un dialogo rapido e compone il testo finale.

### 7. Regole Automatiche di Cattura e Routing Applicazioni
- **Riconoscimento Processi**: Crea regole basate sul nome del processo sorgente con supporto ai caratteri jolly (`*` e `?`).
- **Azioni Automatiche**:
  - Assegnazione automatica di tag (es. tagga automaticamente `dev` le copie da `devenv.exe`).
  - Smistamento automatico in gruppi di lavoro.
  - Impostazione di scadenze temporanee.
  - Esclusione automatica (inibizione totale della cattura per applicazioni sensibili o bancarie).

### 8. Sicurezza, DPAPI e Protezione Dati
- **Cifratura Windows DPAPI**: Le clip contrassegnate come **Password** hanno il payload protetto a riposo con `ProtectedData.Protect` legato al profilo utente Windows corrente.
- **Mascheramento Grafico**: Le password sono nascoste nell'interfaccia; le miniature grafiche e l'estrazione OCR sono bloccate per queste voci.
- **Propagazione Flag Privacy**: All'incolla di una voce protetta, il coordinatore imposta i marker:
  - `ExcludeClipboardContentFromMonitorProcessing`
  - `CanIncludeInClipboardHistory = 0`
  - `CanUploadToCloudClipboard = 0` (impedisce l'invio al cloud della tastiera SwiftKey / Windows Cloud Clipboard).
- **Pulizia Memoria**: I buffer decifrati in RAM vengono azzerati esplicitamente con `CryptographicOperations.ZeroMemory()`.

### 9. Manutenzione, Pulizia Automatica e Compattazione
- **Pulizia a Tre Livelli**: Imposta limiti per età massima (giorni), numero massimo di clip o spazio occupato su disco.
- **Elementi Immuni**: Le clip con Pin, Preferiti, Importanti, Snippet ed elementi contrassegnati come `NeverDelete` sono protetti dalla rimozione automatica.
- **Compattazione Database**: Esecuzione del comando SQLite `VACUUM` con un clic dal menu della barra delle applicazioni per recuperare spazio su disco.

### 10. Backup, Portabilità e Archivi Cifrati (.clipbak)
- **Archivio Cifrato Portabile (`.clipbak`)**: Esporta l'intera cronologia (comprese le password) protetta da cifratura **AES-256-GCM** e derivazione chiave **PBKDF2** (password minima di 12 caratteri).
- **Esportazione JSON (`.json`)**: Formato aperto e leggibile per le clip non sensibili, gruppi e metadati.
- **Istantanea SQLite Verificata (`.db`)**: Backup coerente con il file WAL e unione non distruttiva tra archivi.

### 11. Composizione Avanzata di Selezioni Multiple
- **Dialogo di Composizione**: Seleziona più elementi, riordinali con pulsanti dedicati o trascina, definisci un separatore personalizzato (a capo, tabulazione, virgole o stringhe personalizzate) e visualizza l'anteprima finale.
- **Operazioni Massive**: Seleziona più righe con `Shift+Click` o con i tasti freccia per esportare, eliminare, bloccare o assegnare categorie in un unico passaggio.

### 12. Area di Notifica e Protezione Istanza Singola
- **Menu Tray Completo**: Sospendi la registrazione per 5, 15, 60 minuti o a tempo indeterminato, esegui la manutenzione o consulta la cartella dei log.
- **Controllo Istanza Singola**: Un Mutex di sistema garantisce che sia attiva una sola istanza del programma per sessione utente.
- **Temi Chiaro / Scuro**: Stile Fluent moderno che rispetta le preferenze di colore del sistema Windows.

---

## Architettura e Stack Tecnologico

```
ClipboardManager/
├── App.xaml / App.xaml.cs          # Ciclo di vita applicazione, Tray icon & Gestione eccezioni
├── Data/
│   └── ClipboardDbContext.cs       # Entity Framework Core 10 SQLite context & migrazioni
├── Helpers/
│   ├── NativeMethods.cs            # P/Invoke Win32 user32/kernel32/advapi32
│   ├── ImageProcessingHelper.cs    # Codifica/decodifica BitmapSource & anteprime
│   ├── ThemeManager.cs             # Gestore temi Fluent Chiaro / Scuro
│   └── Controls.xaml               # Stili XAML e template controlli condivisi
├── Models/
│   ├── ClipEntry.cs                # Modello dati principale per la singola clip
│   ├── ClipGroup.cs                # Modello per gruppi e categorie
│   └── AppSettings.cs              # Impostazioni con validazione e regole di cattura
├── Services/
│   ├── ClipboardMonitorService.cs  # Listener hook appunti Win32 & coda Bounded Channel
│   ├── PasteCoordinator.cs         # Cancello unificato e sincronizzato per scritture e incolla
│   ├── PasteService.cs             # Gestione focus finestra bersaglio & SendInput Win32
│   ├── ContentProtectionService.cs # Cifratura DPAPI & azzeramento memoria RAM
│   ├── ClipSearchService.cs        # Motore query SQL/LINQ con escape caratteri letterali
│   ├── TextTransformService.cs     # 18 trasformazioni di formattazione testo e codice
│   ├── OcrService.cs               # Wrapper OCR locale su Windows.Media.Ocr
│   ├── ExportImportService.cs      # Motore import/export JSON, AES-GCM .clipbak & SQLite
│   └── LogService.cs               # Logger thread-safe rotativo giornaliero (30 giorni)
├── ViewModels/                     # ViewModel basati su CommunityToolkit MVVM
└── Views/                          # Finestre WPF XAML (Popup, Annotatore, Impostazioni, ecc.)
```

### Tecnologie Core e Dipendenze
- **Runtime**: [.NET 10.0 (Windows)](https://dotnet.microsoft.com/) (`net10.0-windows10.0.22621.0`)
- **Framework UI**: Windows Presentation Foundation (WPF) con integrazione tray WinForms
- **Framework MVVM**: [CommunityToolkit.Mvvm 8.4.2](https://github.com/CommunityToolkit/dotnet) (MIT)
- **Accesso Dati**: [Microsoft.EntityFrameworkCore.Sqlite 10.0.12](https://github.com/dotnet/efcore) (MIT)
- **SQLite Nativo**: [SQLitePCLRaw 3.0.5](https://github.com/ericsink/SQLitePCL.raw) (Apache-2.0) con SQLite 3.53.4 (Dominio Pubblico)
- **Motore OCR**: Windows Runtime (`Windows.Media.Ocr`, integrato in Windows 10/11)

### Concorrenza, Canali e Protezione Memoria
- **Canali Asincroni con Limite (Bounded Channels)**: Gli eventi di copia passano attraverso una coda `System.Threading.Channels` limitata a 16 istantanee e con un tetto massimo di memoria di 256 MB per evitare picchi durante copie intense.
- **Serializzazione delle Operazioni di Incolla**: Tutte le scritture e gli invii verso la clipboard sono regolati da `PasteCoordinator` tramite un `SemaphoreSlim`, prevenendo conflitti con altre applicazioni.
- **Coda OCR Dedicata e Indipendente**: L'analisi OCR avviene su un worker in background separato per non bloccare mai la reattività del programma.

### Sicurezza Forense e Integrità File
- **SQLite Secure Delete**: A ogni apertura della connessione viene forzato `PRAGMA secure_delete=ON`, che impone a SQLite di sovrascrivere con zeri i dati eliminati su disco.
- **Scritture Atomiche**: File di configurazione, export e database utilizzano la sostituzione atomica di file temporanei per scongiurare danneggiamenti in caso di arresto anomalo.

---

## Scorciatoie da Tastiera

| Scorciatoia | Contesto | Azione |
| :--- | :--- | :--- |
| `Ctrl+Shift+V` | Globale | Mostra / nasconde il popup della cronologia *(configurabile)* |
| `Invio` | Popup Principale | Incolla l'elemento selezionato con formattazione originale |
| `Shift+Invio` | Popup Principale | Incolla l'elemento come **testo semplice non formattato** |
| `Shift+↑` / `Shift+↓` | Popup Principale | Estende la selezione a più elementi consecutivi |
| `Shift+Canc` | Popup Principale | Elimina definitivamente la clip selezionata |
| `F1` – `F12` | Popup Principale | Incolla la clip associata al tasto funzione corrispondente |
| `Ctrl+Invio` | Globale / Popup | Incolla l'elemento successivo nella coda moduli attiva |
| `Esc` | Qualsiasi Finestra | Chiude il popup o annulla l'operazione in corso |
| `P`, `H`, `R`, `C`, `A`, `L`, `T`, `B`, `X` | Editor Immagini | Seleziona Penna, Evidenziatore, Rettangolo, Ellisse, Freccia, Linea, Testo, Pixelatura, Ritaglio |
| `Ctrl+S` / `Ctrl+C` | Editor Immagini | Salva l'immagine modificata su disco / Copia negli appunti |

---

## Guida Introduttiva

### Prerequisiti
- **Sistema Operativo**: Windows 10 (Versione 1903 o superiore) o Windows 11 (x64 / ARM64).
- **Ambiente di Sviluppo**: [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0) o Visual Studio 2026+.

### Compilazione da Sorgente

```powershell
# Clona il repository
git clone https://github.com/bencyo/ClipboardManager.git
cd ClipboardManager

# Compila la soluzione in configurazione Release
dotnet build ClipboardManager.sln -c Release --nologo

# Avvia l'applicazione
dotnet run --project ClipboardManager/ClipboardManager.csproj -c Release
```

### Distribuzione Standalone (Eseguibile Singolo Self-Contained)

Per creare un eseguibile portatile autonomo per Windows x64 avviabile immediatamente senza richiedere l'installazione del runtime .NET:

```powershell
dotnet publish ClipboardManager/ClipboardManager.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish/win-x64
```

Verrà generato un singolo file `ClipboardManager.exe` autonomo e pronto all'uso nella cartella `publish/win-x64/`.

---

## Configurazione e Percorsi Dati

Tutti i dati, le impostazioni e i registri dell'applicazione risiedono nel profilo utente di Windows:

| File / Cartella | Descrizione |
| :--- | :--- |
| `%LOCALAPPDATA%\ClipboardManager\clipboard.db` | Database SQLite principale (modalità WAL) |
| `%LOCALAPPDATA%\ClipboardManager\settings.json` | File impostazioni in formato JSON (scrittura atomica) |
| `%LOCALAPPDATA%\ClipboardManager\logs\clipboard_AAAA-MM-GG.log` | File di diagnostica tecnica (puliti automaticamente dopo 30 giorni) |

---

## Riepilogo Sicurezza e Riservatezza

Clipboard Manager è progettato per garantire la massima riservatezza:
- 🚫 **Nessuna Telemetria né Analitica**: Nessun tracciatore, pixel o SDK esterno.
- 🚫 **Nessun Accesso a Internet**: Il codice non contiene client HTTP; è completamente isolato dalla rete.
- 🔒 **Crittografia DPAPI**: Le password salvate sono protette dalle chiavi di sicurezza dell'utente Windows.
- 🛡️ **Flag di Protezione**: Riconosce e inietta i marker di esclusione per gli appunti di sistema.
- 📖 Consulta l'informativa completa nel documento **[PRIVACY.md](PRIVACY.md)**.
- 🛡️ Consulta la politica di sicurezza e il threat model in **[SECURITY.md](SECURITY.md)**.

---

## Contributi e Community

Ogni contributo è il benvenuto! Consulta i documenti di riferimento prima di inviare contributi o segnalazioni:
- **[CONTRIBUTING.md](CONTRIBUTING.md)**: Linee guida di contribuzione, standard di codice e parità bilingue.
- **[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)**: Codice di condotta e impegno verso la community.
- **[SECURITY.md](SECURITY.md)**: Segnalazione responsabile di vulnerabilità tramite GitHub Advisories.

---

## Localizzazione

- 🇬🇧 **English**: Documentazione in lingua inglese ([README.md](README.md))
- 🇮🇹 **Italiano**: Documentazione in lingua italiana ([README.it.md](README.it.md))

---

## Autore e Licenza

Sviluppato e mantenuto da **[Bencyo](https://github.com/bencyo)**.

Distribuito sotto i termini della licenza **[GNU General Public License v3 (GPL-3.0)](LICENSE)**.  
*Sei libero di usare, studiare, modificare e ridistribuire questa applicazione nel rispetto dei diritti e delle libertà garantiti dalla licenza GPL v3.*

