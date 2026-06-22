# Tool 1 — Footprint Imbalance Signal Indicator
**Platform:** NinjaTrader 8  
**Namespace:** `NinjaTrader.NinjaScript.Indicators.Cooz`  
**File location:** `Documents\NinjaTrader 8\bin\Custom\Indicators\Cooz\`  
**Instrument:** MES Futures  

---

## Purpose

A background indicator that computes bid/ask delta and imbalance per bar using `OnMarketData()`. No custom footprint rendering. The goal is to detect absorption/anomaly conditions from order flow data and output a signal or alert — feeding discretionary decision-making rather than replacing it.

---

## What It Does NOT Do

- No `OnRender()` override
- No custom GDI+ drawing or footprint grid visualization
- No price-level bid/ask breakdown rendering inside candles

---

## Core Logic

### Data Collection
- Use `OnMarketData()` to capture each tick
- Separate ticks by `MarketDataType.Last` and check `IsAsk` / `IsBid` to classify each trade as buyer- or seller-initiated
- Accumulate per-bar:
  - `bidVolume` — volume traded at bid (seller-initiated)
  - `askVolume` — volume traded at ask (buyer-initiated)
  - `delta` = askVolume − bidVolume (positive = net buying, negative = net selling)

### Imbalance Detection
- `imbalanceRatio` = larger side / smaller side
- Imbalance threshold: configurable, default **1.5x** (one side is 1.5× the other)
- Flag directional imbalance:
  - **Buy imbalance:** askVolume ≥ bidVolume × threshold
  - **Sell imbalance:** bidVolume ≥ askVolume × threshold

### Absorption Signal Logic
Absorption is flagged when the following sequence is detected:

1. Prior bar(s) showed a **sell imbalance** (sellers aggressive)
2. Current bar shows a **buy imbalance or near-neutral delta** despite seller pressure
3. Price did not move meaningfully lower (effort without result)

Signal recency window: **2–3 bars** — absorption signals older than this should not be treated as active.

### Output
- Plot or alert when absorption condition is met
- Signal should indicate direction: **bullish absorption** (sellers absorbed) or **bearish absorption** (buyers absorbed)
- Alert fires on bar close only (confirmed bar)

---

## Configurable Properties (NT8 Properties Panel)
| Property | Default | Description |
|---|---|---|
| ImbalanceThreshold | 1.5 | Ratio required to flag a directional imbalance |
| AbsorptionLookback | 3 | Number of bars to look back for prior imbalance |
| EnableAlerts | true | Fire NT8 alert on absorption signal |

---

## Key NinjaScript Notes
- Requires `Calculate = Calculate.OnEachTick` or `OnBarClose` with tick-level data subscription
- Must enable **Tick Replay** in the data series for historical order flow accuracy
- `AddDataSeries()` not required — operates on the primary instrument
- Store running bid/ask totals as instance variables, reset on `OnBarUpdate()` when `IsFirstTickOfBar`

---

## Context / Nuance to Preserve
- **Low-volume sell imbalance** can mean either lack of fuel OR completed absorption — the prior candle's volume sequence determines which interpretation applies. The indicator should not conflate these.
- The signal is an **attention aid**, not an entry trigger — it surfaces what the footprint chart already shows, faster than visual scanning under live conditions.
- This tool is **complementary** to a visual footprint chart (e.g., Hameral Footprint PRO), not a replacement for it.
