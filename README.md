# AI Creatives

A Windows desktop app that scores **2–4 ad creatives** against performance-marketing best practices **before** you spend on Meta or Google. Every score is an **AI estimate**, not measured ad performance — always confirm winners with a small A/B test.

**Stack:** WinUI 3 · .NET 8 · unpackaged · CommunityToolkit.Mvvm · OpenRouter (vision) · QuestPDF  
**License:** [MIT](LICENSE)

### Download

**[AI Creatives v1.0.0](https://github.com/vinit-oza/AI-Ad-Creatives/releases/tag/v1.0.0)** — Windows x64 self-contained zip (`AI-Creatives-v1.0.0-win-x64.zip`). Extract and run `AICreatives.exe`.

---

## What it’s for

Small D2C brands and solo marketers often burn budget discovering weak creatives in the auction. This app gives a **fast, checklist-based pre-flight review**:

- Compare 2–4 image versions (or key frames from a short video)
- Get ranked overall scores, strengths, fixes, and per-criterion reasons
- Optionally score against **brand kit**, **competitor landing-page context**, **platform packs**, and free-text **prompt notes**
- Export a **PDF one-pager** for clients; keep local **history** and log real CTR/cost to see AI agreement over time

Bring your own **free OpenRouter API key**. The key is encrypted with Windows DPAPI under `%LOCALAPPDATA%\AdCreativeTester\` and is never committed.

---

## How it works (end-to-end)

1. **Settings** — paste an OpenRouter key; set main + fallback scoring model IDs (defaults: `meta/muse-ember-1.1:free` → `nvidia/nemotron-3.5-super-vl:free`).
2. **Test** — drop or browse 2–4 PNG/JPG/WEBP images (max 10 MB), or a short video (MP4/MOV/…) to extract frames from the first ~3 seconds. Optionally fill brand kit, competitor URL, platform pack, prompt notes, and a blind vote.
3. **Score** — the app runs local rule checks (aspect, resolution, brightness/contrast), then one multimodal OpenRouter call with all creatives + checklist. Retries once, then falls back to the secondary model.
4. **Results** — ranked cards, criteria comparison, disclaimer, copy summary, PDF export, and optional “log real results” (CTR / cost per result).
5. **History** — reopen past tests, search, delete, and view the weekly AI-agreement sparkline.

> **Note:** Image *generation* / “improve creative” was intentionally removed. The app scores and ranks creatives only.

---

## Navigation / screen flowchart

```mermaid
flowchart LR
  subgraph shell [MainWindow]
    Nav[NavigationView]
  end

  Nav --> Test[Test]
  Nav --> History[History]
  Nav --> Settings[Settings]

  Test -->|after successful Score| Results[Results]
  History -->|Open past test| Results
  Results -->|Test again / Esc| Test
```

| Screen | How you get there | What you do |
|--------|-------------------|-------------|
| **Test** | Nav → Test | Add 2–4 creatives, options, **Score my ads** |
| **Results** | After scoring, or History → Open | Review ranking, export PDF, log real results |
| **History** | Nav → History | Search, open, delete; agreement trend |
| **Settings** | Nav → Settings | API key, model IDs, test connection |

**Keyboard:** `Ctrl+O` add images · `Enter` score · `Esc` cancel / back from Results

---

## Data flow diagram

```mermaid
flowchart TB
  subgraph input [Inputs]
    Files[Images or video frames]
    Brand[Brand kit colours / logo]
    Comp[Competitor URL scrape]
    Notes[Prompt notes + platform pack]
    Blind[Blind vote A–D]
  end

  subgraph local [Local services]
    ImgSvc[ImageService / VideoFrameService]
    Rules[RuleBasedChecks]
    Hist[HistoryService]
    Pdf[PdfExportService]
    Set[SettingsService DPAPI]
  end

  subgraph cloud [OpenRouter]
    Muse[Main vision model e.g. meta/muse-ember]
    Fall[Fallback VL model]
  end

  Files --> ImgSvc
  ImgSvc --> Rules
  ImgSvc --> Muse
  Brand --> Muse
  Comp --> Muse
  Notes --> Muse
  Blind --> Muse
  Muse -->|retry / unavailable| Fall
  Muse --> ResultsUI[Results UI]
  Fall --> ResultsUI
  Rules --> ResultsUI
  ResultsUI --> Hist
  ResultsUI --> Pdf
  Set --> Muse
```

**What leaves the PC:** creative JPEGs (and optional brand logo) only when you tap **Score my ads**, sent to OpenRouter and the chosen model provider. History and settings stay under LocalAppData.

---

## Screenshots

Captured from a local Debug launch of **AI Creatives** (window crop). Navigation automation could not reliably switch panes in this environment, so these frames primarily show the running shell / Test surface. Replace files under [`docs/screenshots/`](docs/screenshots/) with sharper per-screen grabs anytime.

| | |
|--|--|
| App window | ![App window](docs/screenshots/test.png) |
| Branding | ![Store logo](AdCreativeTester/Assets/StoreLogo.png) |

Additional captures: [`history.png`](docs/screenshots/history.png), [`settings.png`](docs/screenshots/settings.png), [`results.png`](docs/screenshots/results.png). **Results** is only fully populated after a successful score.

---

## Usage

### Requirements

- Windows 10 (1809+) / 11  
- .NET 8 SDK (only if building from source)  
- Free [OpenRouter](https://openrouter.ai) API key  

### Download prebuilt (recommended)

1. Open the [v1.0.0 release](https://github.com/vinit-oza/AI-Ad-Creatives/releases/tag/v1.0.0).
2. Download **`AI-Creatives-v1.0.0-win-x64.zip`**.
3. Extract the folder and run **`AICreatives.exe`**.

### Build and run from source

```powershell
dotnet restore AdCreativeTester.sln
dotnet build AdCreativeTester\AdCreativeTester.csproj -c Debug -p:Platform=x64
dotnet run --project AdCreativeTester\AdCreativeTester.csproj -c Debug -p:Platform=x64 --no-build
```

### First-time setup

1. Open **Settings** → paste OpenRouter key → **Save** → **Test connection**.
2. Go to **Test** → add 2–4 creatives → optional brand / competitor / platform / notes / blind vote.
3. Tap **Score my ads** → review **Results** → **Export PDF one-pager** or **Copy summary** if needed.
4. Later, log real CTR or cost per result on Results; check **History** for agreement rate.

### Self-contained publish

```powershell
dotnet publish AdCreativeTester\AdCreativeTester.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:WindowsAppSDKSelfContained=true -p:PublishReadyToRun=true -o .\publish\win-x64
```

---

## Project layout

```
AdCreativeTester/
  Views/          Test, Results, History, Settings
  ViewModels/     MVVM (CommunityToolkit.Mvvm)
  Services/       Image, Scoring, History, Settings, PDF, brand/competitor/video
  Models/         Scores, settings, history, feature models
  Helpers/        Navigation, animations
  Assets/         App icons
docs/             PLAN, PRD, CASE_STUDY, screenshots
```

---

## Privacy

- API key: DPAPI-protected in `%LOCALAPPDATA%\AdCreativeTester\settings.json` (gitignored).
- No secrets in this repository.
- Scores are **AI estimates** only.

---

## License

MIT — see [LICENSE](LICENSE). Built as a portfolio WinUI demo for pre-launch creative review workflows.
