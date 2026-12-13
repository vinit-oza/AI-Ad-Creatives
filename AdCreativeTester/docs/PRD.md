# Ad Creative Tester — PRD

## Problem

Small brands and D2C sellers spend money on Meta and Google ads to learn which creative works. Platform creative tests often need meaningful volume (e.g. roughly ~50 results a week as a rule of thumb) before results are reliable. Solo marketers and small Indian D2C teams rarely have that budget or traffic, so they burn spend discovering weak images in the auction.

## Target user

Solo founders and small marketing teams at Indian D2C brands running Instagram/Meta and Google image ads who need a fast, cheap first filter before a real A/B test.

## Why now

Free multimodal models on OpenRouter can review images against a clear creative checklist at zero model cost. Existing pre-launch tools are expensive (roughly $31–$999/month) and often focus on attention prediction or brand-rule checks rather than a transparent, interviewable checklist plus a way to measure whether AI picks matched real winners.

## MVP scope

**In**

- Drop or pick 2–4 ad images (PNG/JPG/JPEG/WEBP)
- Score each image 0–10 on a fixed 10-point creative checklist with one-line reasons
- Overall score, ranking, strengths, fixes, confidence, and an honest caveat
- Separate rule-based checks (aspect fit, resolution, brightness/contrast)
- Local Settings with encrypted OpenRouter key; editable main and fallback models
- History of past tests with thumbnails; open past Results
- “Log real results” (user-entered CTR or cost per result) and an AI agreement rate
- Native Windows desktop app (WinUI 3), glass UI, no Electron

**Out**

- Video ads
- Live Meta Ads API sync for automatic results
- Paid models as the default path
- Accounts, cloud sync, or a website
- Claiming measured CTR, ROAS, or auction outcomes

## How scoring works (and its limits)

A vision model acts as a performance-marketing creative reviewer. It scores each image on: hook/stopping power, focal point, product visibility, text legibility, offer clarity, CTA clarity, brand visibility, contrast/colour pop, emotion/human presence, and platform fit for the detected aspect ratio. Results are always labelled **AI estimate** — creative best-practice judgment only, not audience, offer, or auction performance. A fixed footer reminds the user to confirm with a small real A/B test. Rule-based checks stay visually separate from AI scores.

## Success metrics

- Time from upload to answer under 30 seconds (typical laptop, free model)
- Share of tests where the user runs the top-ranked ad in a real campaign
- AI agreement rate from logged real results (matched / logged) — the number that proves or disproves the product

## Risks

| Risk | Mitigation |
|------|------------|
| Free models disappear or change | Editable model IDs + automatic fallback |
| Daily rate limits on free tiers | Clear errors; retry then fallback |
| Invalid or partial JSON from the model | Validate; one “JSON only” retry |
| Privacy concerns | Images leave the PC only to OpenRouter and the chosen model provider; key never in source or git |
| Users treat scores as measured performance | Persistent disclaimer + caveat + confidence |
