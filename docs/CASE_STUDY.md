# Ad Creative Tester — Case study

## Problem

Small D2C brands and solo marketers pay Meta and Google to learn which ad image works. Reliable platform creative tests need volume many teams do not have, so they burn spend discovering weak creatives in the auction.

## User

Solo founders and small marketing teams at Indian D2C brands running Instagram/Meta and Google image ads.

## What shipped

- WinUI 3 / .NET 8 unpackaged app: Test, Results, History, Settings
- OpenRouter vision scoring (free text/VL models) with editable main/fallback IDs
- Brand kit, competitor URL context, platform packs, prompt notes, blind vote
- Video key-frame extract (first ~3s), PDF one-pager export, history + AI agreement sparkline
- Real CTR/CPR logging vs AI pick; DPAPI-encrypted API key in LocalAppData

## Decisions and trade-offs

- **Native WinUI 3 over Electron** — lower idle memory, Mica/Acrylic built in, simpler packaging for a Windows-first portfolio demo.
- **Free OpenRouter vision model with editable fallback** — zero model cost for scoring; free models churn, so Settings lets the user change IDs and scoring auto-falls back.
- **10-point checklist with reasons** instead of one black-box score — easier to explain in interviews and easier for marketers to act on.
- **Every score labelled AI estimate** — honest about limits (no audience, offer, or auction knowledge).
- **Log real results** — user-entered CTR/CPR creates an AI agreement rate so the product can prove or disprove itself.

## What I would build next

- Higher-quality free img2img when a durable zero-cost provider is available
- Score against a brand’s own past winners
- Meta Ads connection to pull real results automatically

## Privacy

Images leave the PC only when scoring (OpenRouter + chosen model provider). The API key is encrypted with Windows DPAPI under LocalAppData and never committed.
