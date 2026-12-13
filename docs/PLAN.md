# Ad Creative Tester — Plan

## Screens and navigation

| Screen | Role |
|--------|------|
| **Test** | Drop or pick 2–4 ad images, optional labels, run scoring |
| **Results** | Ranked cards, criteria detail, disclaimer, Test again / Copy summary |
| **History** | Past tests, search, delete, open Results, log real CTR/CPR |
| **Settings** | OpenRouter API key, main/fallback model IDs, Test connection |

Navigation: slim left `NavigationView` (compact) with **Test**, **History**, **Settings**.

**Results** is not a nav item. It opens after a successful score from Test, or when opening a past test from History. **Test again** returns to Test.

```
MainWindow
  └── NavigationView
        ├── Test ──(after score)──► Results
        ├── History ──(open past)──► Results
        └── Settings
Results ──(Test again)──► Test
```

## Folder and project structure

```
AdCreativeTester/                 # solution + WinUI 3 project (.NET 8, unpackaged)
  Views/          # TestPage, ResultsPage, HistoryPage, SettingsPage
  ViewModels/     # MVVM via CommunityToolkit.Mvvm
  Services/       # Image, Settings, Scoring, History
  Models/         # Creative, ScoreResult, HistoryRecord, AppSettings
  Helpers/        # AnimationHelper, path/image helpers
  Assets/
  docs/           # PLAN.md, PRD.md, later CASE_STUDY.md
```

- Unpackaged desktop app (`WindowsPackageType = None`).
- Local data only under `%LOCALAPPDATA%\AdCreativeTester\` (settings, history, thumbnails).

## Main classes

| Type | One-line role |
|------|----------------|
| `MainWindow` | Mica shell, custom title bar, NavigationView host |
| `TestViewModel` | Image list, validation, start/cancel scoring |
| `ResultsViewModel` | Ranked creatives, expand criteria, copy summary |
| `HistoryViewModel` | List/search/delete, open past test, log real results, agreement rate |
| `SettingsViewModel` | API key and models, test connection |
| `ImageService` | Off-UI load; 256 px thumb + 1024 px JPEG @85; size and aspect |
| `SettingsService` | DPAPI-encrypt key to `settings.json`; never log the key |
| `ScoringService` | OpenRouter multimodal call; retry then fallback; validate JSON |
| `HistoryService` | Async writes: `history.json` index + folder per test |
| `RuleBasedChecks` | Aspect, resolution, brightness/contrast — separate from AI scores |
| `AnimationHelper` | Shared springs/fades; fades only when Windows animations are off |

## Data flow (drop → ranked history)

1. User drops or picks 2–4 images on Test.
2. `ImageService` builds display thumbnails and upload-sized JPEGs off the UI thread.
3. User taps **Score my ads** (enabled only for 2–4 valid images).
4. `ScoringService` sends one OpenRouter request (all images as base64 data URLs + checklist prompt); retries once, then switches to the fallback model; records which model was used.
5. App validates the JSON result; on parse failure, asks once more for valid JSON only.
6. Local rule-based checks run in parallel (or immediately after) and stay labelled separately.
7. `HistoryService` saves the record (scores, ranking, model, 256 px thumbs) under the local history folder.
8. UI navigates to Results with ranked cards and the always-visible AI-estimate disclaimer.

## Phase map

| Phase | What it builds |
|-------|----------------|
| **0** | This plan + PRD (no app code) |
| **1** | Solution skeleton, folders, `.gitignore`, README stub, empty MainWindow |
| **2** | Glass UI shell, nav, shared styles, `AnimationHelper`, placeholder pages |
| **3** | Test page upload/preview + `ImageService` |
| **4** | Settings + encrypted key + `ScoringService` + rule-based checks |
| **5** | Results screen, scoring UX (shimmer/cancel), disclaimer |
| **6** | History + log real results + AI agreement rate |
| **7** | Polish, a11y, perf budget, self-contained publish, CASE_STUDY |

## Tech defaults (fixed unless you say otherwise)

- C# / .NET 8 / WinUI 3 (Windows App SDK 1.x), CommunityToolkit.Mvvm
- OpenRouter: `google/gemma-4-31b-it:free` (main), `nvidia/nemotron-3.5-super-vl:free` (fallback); both editable in Settings
- Accent: Windows system accent; fallback teal `#0F766E` if needed
- Design: Mica window, Acrylic cards, Segoe UI Variable, light/dark follow Windows
