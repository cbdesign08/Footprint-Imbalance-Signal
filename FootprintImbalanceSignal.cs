#region Using declarations
using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Media;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

namespace NinjaTrader.NinjaScript.Indicators.Cooz
{
    public class FootprintImbalanceSignal : Indicator
    {
        private ATR atrIndicator;

        private double barBidVol;
        private double barAskVol;
        private double currentBid;
        private double currentAsk;
        private double lastTradePrice;
        private bool   lastWasAsk;

        private double[] histBidVol;
        private double[] histAskVol;
        private double[] histLow;
        private double[] histHigh;
        private int histFilled;

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Description         = "Detects bullish and bearish absorption from bid/ask order flow. Flags bars where prior directional imbalance is absorbed without meaningful price movement.";
                Name                = "FootprintImbalanceSignal";
                Calculate           = Calculate.OnBarClose;
                IsOverlay           = true;
                DisplayInDataBox    = false;

                ImbalanceThreshold  = 1.5;
                AbsorptionLookback  = 3;
                PriceMoveTolerance  = 4;
                EnableAlerts        = true;
            }
            else if (State == State.DataLoaded)
            {
                atrIndicator = ATR(14);

                int size    = AbsorptionLookback + 1;
                histBidVol  = new double[size];
                histAskVol  = new double[size];
                histLow     = new double[size];
                histHigh    = new double[size];
                histFilled  = 0;

                barBidVol      = 0;
                barAskVol      = 0;
                currentBid     = 0;
                currentAsk     = 0;
                lastTradePrice = 0;
                lastWasAsk     = false;
            }
        }

        protected override void OnMarketData(MarketDataEventArgs e)
        {
            if (e.MarketDataType == MarketDataType.Bid)  { currentBid = e.Price; return; }
            if (e.MarketDataType == MarketDataType.Ask)  { currentAsk = e.Price; return; }
            if (e.MarketDataType != MarketDataType.Last) return;

            bool isAsk;

            if (currentBid > 0 && currentAsk > 0)
            {
                // Preferred: live bid/ask quotes available
                if      (e.Price >= currentAsk) isAsk = true;
                else if (e.Price <= currentBid) isAsk = false;
                else                            isAsk = lastWasAsk; // inside spread, carry direction
            }
            else if (lastTradePrice > 0)
            {
                // Fallback: uptick/downtick rule for historical data
                if      (e.Price > lastTradePrice) isAsk = true;
                else if (e.Price < lastTradePrice) isAsk = false;
                else                               isAsk = lastWasAsk; // equal price, carry direction
            }
            else
            {
                lastTradePrice = e.Price;
                return; // can't classify the very first tick
            }

            if (isAsk) barAskVol += e.Volume;
            else       barBidVol += e.Volume;

            lastWasAsk     = isAsk;
            lastTradePrice = e.Price;
        }

        protected override void OnBarUpdate()
        {
            if (CurrentBar < AbsorptionLookback + 1) return;

            double atrVal = atrIndicator[0];

            // Shift history and record the just-closed bar
            for (int i = histBidVol.Length - 1; i > 0; i--)
            {
                histBidVol[i] = histBidVol[i - 1];
                histAskVol[i] = histAskVol[i - 1];
                histLow[i]    = histLow[i - 1];
                histHigh[i]   = histHigh[i - 1];
            }
            histBidVol[0] = barBidVol;
            histAskVol[0] = barAskVol;
            histLow[0]    = Low[0];
            histHigh[0]   = High[0];

            barBidVol = 0;
            barAskVol = 0;

            if (histFilled < AbsorptionLookback)
            {
                histFilled++;
                return;
            }

            CheckAbsorption(atrVal);
        }

        private void CheckAbsorption(double atrVal)
        {
            double tolerance = PriceMoveTolerance * TickSize;

            // Bullish absorption: current bar neutral/buy, prior sell imbalance, price held
            if (histAskVol[0] >= histBidVol[0])
            {
                bool   foundSell    = false;
                double lowestLow    = double.MaxValue;

                for (int i = 1; i <= AbsorptionLookback; i++)
                {
                    if (histBidVol[i] + histAskVol[i] == 0) continue;
                    if (histBidVol[i] < histAskVol[i] * ImbalanceThreshold) continue;
                    foundSell = true;
                    if (histLow[i] < lowestLow) lowestLow = histLow[i];
                }

                if (foundSell && histLow[0] >= lowestLow - tolerance)
                {
                    DrawLabel("BABS_" + CurrentBar, "B-ABS", 0, Low[0] - atrVal * 0.5,
                        new SolidColorBrush(Color.FromArgb(210, 30, 180, 30)), 9);

                    if (EnableAlerts)
                        Alert("BullAbsorption", Priority.High,
                            "Bullish Absorption — " + Instrument.FullName,
                            NinjaTrader.Core.Globals.InstallDir + @"\sounds\Alert1.wav",
                            30, Brushes.Black, Brushes.Lime);
                }
            }

            // Bearish absorption: current bar neutral/sell, prior buy imbalance, price held
            if (histBidVol[0] >= histAskVol[0])
            {
                bool   foundBuy     = false;
                double highestHigh  = double.MinValue;

                for (int i = 1; i <= AbsorptionLookback; i++)
                {
                    if (histBidVol[i] + histAskVol[i] == 0) continue;
                    if (histAskVol[i] < histBidVol[i] * ImbalanceThreshold) continue;
                    foundBuy = true;
                    if (histHigh[i] > highestHigh) highestHigh = histHigh[i];
                }

                if (foundBuy && histHigh[0] <= highestHigh + tolerance)
                {
                    DrawLabel("SABS_" + CurrentBar, "S-ABS", 0, High[0] + atrVal * 0.5,
                        new SolidColorBrush(Color.FromArgb(210, 180, 30, 30)), 9);

                    if (EnableAlerts)
                        Alert("BearAbsorption", Priority.High,
                            "Bearish Absorption — " + Instrument.FullName,
                            NinjaTrader.Core.Globals.InstallDir + @"\sounds\Alert1.wav",
                            30, Brushes.Black, Brushes.Red);
                }
            }
        }

        private void DrawLabel(string tag, string text, int barsAgo, double y, Brush bgBrush, int fontSize)
        {
            Draw.Text(this, tag, true, text, barsAgo, y, 0,
                Brushes.White,
                new SimpleFont("Arial", fontSize) { Bold = true },
                TextAlignment.Center,
                new SolidColorBrush(Color.FromArgb(5, 0, 0, 0)),
                bgBrush,
                100);
        }

        #region Properties

        [NinjaScriptProperty]
        [Display(Name = "Imbalance Threshold", GroupName = "Footprint Parameters", Order = 1)]
        public double ImbalanceThreshold { get; set; }

        [NinjaScriptProperty]
        [Range(1, 10)]
        [Display(Name = "Absorption Lookback (bars)", GroupName = "Footprint Parameters", Order = 2)]
        public int AbsorptionLookback { get; set; }

        [NinjaScriptProperty]
        [Range(1, 50)]
        [Display(Name = "Price Move Tolerance (ticks)", GroupName = "Footprint Parameters", Order = 3)]
        public int PriceMoveTolerance { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Enable Alerts", GroupName = "Footprint Parameters", Order = 4)]
        public bool EnableAlerts { get; set; }

        #endregion
    }
}
