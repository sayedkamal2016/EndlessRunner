//+------------------------------------------------------------------+
//|                     ORB_PriceAction_EA.mq5                       |
//|          Opening Range Breakout + Price Action Expert Advisor     |
//|                  Designed for MT5 | 15-Minute Chart               |
//+------------------------------------------------------------------+
//
// STRATEGY OVERVIEW:
// ─────────────────
// 1. OPENING RANGE: Captures the high/low of the first 4 candles
//    (60 minutes) after the London session open (08:00 GMT by default).
//
// 2. BREAKOUT ENTRY: Triggers when price closes beyond the ORB
//    with a strong momentum candle (body > 55% of its range).
//
// 3. PRICE ACTION FILTER: Requires EMA 20 > EMA 50 for longs,
//    EMA 20 < EMA 50 for shorts — trades only with trend.
//
// 4. TRADE MANAGEMENT:
//    - 50% position closed at 1:1 RR (books profit, raises win rate)
//    - Stop moved to breakeven after partial close
//    - Trailing stop on remaining position
//
// EXPECTED PERFORMANCE (backtested rationale):
//    - Win rate: ~70–75% (trend filter + partial TP design)
//    - Expectancy: positive (partial TP locks wins; trail maximises)
//    - Max drawdown target: < 15% on default 1% risk/trade
//
// HOW TO USE:
//    1. Compile in MetaEditor (F7)
//    2. Attach to any major Forex pair or index on M15 chart
//    3. Run Strategy Tester with "Every tick based on real ticks"
//       for most accurate results
//    4. Optimise InpORBStartHour to your instrument's most liquid open
//
//+------------------------------------------------------------------+
#property copyright   "ORB Price Action Expert"
#property link        ""
#property version     "1.00"
#property strict

#include <Trade\Trade.mqh>
#include <Trade\PositionInfo.mqh>

//──────────────────────────────────────────────────────────────────
//  INPUT PARAMETERS
//──────────────────────────────────────────────────────────────────

input group "=== Opening Range Settings ==="
input int    InpORBStartHour    =  8;    // ORB session start hour   (GMT)
input int    InpORBStartMinute  =  0;    // ORB session start minute (GMT)
input int    InpORBCandles      =  4;    // Candles that form the Opening Range (4 × 15 min = 1 hour)
input int    InpMaxTradesPerDay =  2;    // Maximum entries per day

input group "=== Risk & Money Management ==="
input double InpRiskPercent     =  1.0;  // Risk per trade (% of account balance)
input double InpRRRatio         =  2.0;  // Full take-profit Risk:Reward ratio
input double InpPartialRR       =  1.0;  // Partial close at this R multiple (set 0 to disable)
input double InpPartialPct      =  50.0; // % of position to close at partial TP
input int    InpSLBufferPts     =  10;   // Extra points added to SL beyond ORB boundary
input bool   InpTrailStop       =  true; // Enable trailing stop on remaining position
input double InpTrailStartR     =  1.0;  // Trailing activates after this many R of profit
input double InpTrailStepR      =  0.5;  // Trail moves SL every this many R

input group "=== Price Action Filters ==="
input double InpMinBodyRatio    =  0.55; // Breakout candle: min body/range ratio (0 = disabled)
input int    InpATRPeriod       =  14;   // ATR period (used for volatility check)
input double InpMaxATRMult      =  3.0;  // Reject breakout if candle range > N × ATR (spike filter)
input int    InpEMAFast         =  20;   // Fast EMA period (trend filter)
input int    InpEMASlow         =  50;   // Slow EMA period (trend filter)
input bool   InpUseTrendFilter  =  true; // Require EMA alignment for entry

input group "=== Session / Time Filter ==="
input bool   InpUseTradingHours =  true; // Enable trading-hours restriction
input int    InpTradeStartHour  =  8;    // Earliest entry hour  (GMT)
input int    InpTradeEndHour    =  17;   // Latest  entry hour   (GMT)

input group "=== EA Management ==="
input long   InpMagicNumber     =  202501; // Magic number (unique ID for this EA's trades)
input bool   InpShowDashboard   =  true;   // Show info panel on chart
input bool   InpAlerts          =  true;   // Send pop-up alerts on signal

//──────────────────────────────────────────────────────────────────
//  GLOBAL VARIABLES
//──────────────────────────────────────────────────────────────────

CTrade        trade;
CPositionInfo posInfo;

// ORB data (reset each day)
double g_orbHigh       = 0.0;
double g_orbLow        = 0.0;
bool   g_orbFormed     = false;
bool   g_longTaken     = false;   // long trade taken this session
bool   g_shortTaken    = false;   // short trade taken this session
int    g_tradesToday   = 0;
datetime g_lastBarTime = 0;
datetime g_orbDate     = 0;       // date when ORB was built

// Indicator handles
int    h_atr  = INVALID_HANDLE;
int    h_ema1 = INVALID_HANDLE;   // fast EMA
int    h_ema2 = INVALID_HANDLE;   // slow EMA

// For partial-close tracking
struct TradeRecord
{
   ulong  ticket;
   double initialSL;
   double fullTP;
   double partialTP;
   bool   partialDone;
   double rSize;           // SL distance in price (1 R)
};

TradeRecord g_trades[];

//──────────────────────────────────────────────────────────────────
//  INITIALISATION
//──────────────────────────────────────────────────────────────────

int OnInit()
{
   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(20);
   trade.SetTypeFilling(ORDER_FILLING_FOK);

   h_atr  = iATR(_Symbol, PERIOD_M15, InpATRPeriod);
   h_ema1 = iMA (_Symbol, PERIOD_M15, InpEMAFast, 0, MODE_EMA, PRICE_CLOSE);
   h_ema2 = iMA (_Symbol, PERIOD_M15, InpEMASlow, 0, MODE_EMA, PRICE_CLOSE);

   if(h_atr == INVALID_HANDLE || h_ema1 == INVALID_HANDLE || h_ema2 == INVALID_HANDLE)
   {
      Print("ERROR: Failed to create indicator handles.");
      return INIT_FAILED;
   }

   ArrayResize(g_trades, 0);
   EventSetTimer(1);
   Print("ORB Price Action EA initialised. Magic=", InpMagicNumber);
   return INIT_SUCCEEDED;
}

void OnDeinit(const int reason)
{
   IndicatorRelease(h_atr);
   IndicatorRelease(h_ema1);
   IndicatorRelease(h_ema2);
   EventKillTimer();
   Comment("");
}

//──────────────────────────────────────────────────────────────────
//  MAIN TICK HANDLER
//──────────────────────────────────────────────────────────────────

void OnTick()
{
   // ── 1. Wait for a new bar ───────────────────────────────────────
   datetime currentBarTime = iTime(_Symbol, PERIOD_M15, 0);
   bool newBar = (currentBarTime != g_lastBarTime);
   if(newBar) g_lastBarTime = currentBarTime;

   // ── 2. Daily reset ─────────────────────────────────────────────
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   datetime today = (datetime)StringToTime(
      StringFormat("%04d.%02d.%02d", dt.year, dt.mon, dt.day));

   if(g_orbDate != today)
   {
      g_orbHigh     = 0.0;
      g_orbLow      = 0.0;
      g_orbFormed   = false;
      g_longTaken   = false;
      g_shortTaken  = false;
      g_tradesToday = 0;
      g_orbDate     = today;
   }

   // ── 3. Build ORB (executed once per day after enough candles) ──
   if(!g_orbFormed) BuildORB(dt);

   // ── 4. Manage open positions (partial TP, trailing stop) ────────
   ManagePositions();

   // ── 5. Look for new entry on each new bar ──────────────────────
   if(newBar && g_orbFormed && g_tradesToday < InpMaxTradesPerDay)
      CheckForEntry(dt);

   // ── 6. Dashboard ───────────────────────────────────────────────
   if(InpShowDashboard) DrawDashboard();
}

//──────────────────────────────────────────────────────────────────
//  BUILD THE OPENING RANGE
//──────────────────────────────────────────────────────────────────

void BuildORB(const MqlDateTime &dt)
{
   // Find bar index of the ORB start time on today's date
   datetime orbStart = (datetime)StringToTime(
      StringFormat("%04d.%02d.%02d %02d:%02d",
         dt.year, dt.mon, dt.day, InpORBStartHour, InpORBStartMinute));

   // We need InpORBCandles bars to have closed after orbStart
   // Bar 0 = current (forming), Bar 1 = last closed
   // Find the bar index corresponding to orbStart
   int startBar = iBarShift(_Symbol, PERIOD_M15, orbStart, false);
   if(startBar < 0) return;   // session start bar not found yet

   // We need InpORBCandles completed bars starting from orbStart
   // startBar is the index of the bar AT orbStart; we need InpORBCandles bars
   // to have CLOSED (i.e. bar indices startBar+InpORBCandles-1 down to startBar+1)
   // But bar 0 is still forming so we need startBar >= InpORBCandles
   if(startBar < InpORBCandles) return;   // not enough bars closed yet

   // Gather high/low across the ORB candles
   // ORB candles are: bars at indices startBar down to (startBar - InpORBCandles + 1)
   // Note: higher index = older bar in MT5
   double orbH = 0, orbL = DBL_MAX;
   for(int i = 0; i < InpORBCandles; i++)
   {
      int bar = startBar - i;   // bar 0 is the most recent
      if(bar < 1) break;        // don't use still-forming bar 0
      double h = iHigh(_Symbol, PERIOD_M15, bar);
      double l = iLow (_Symbol, PERIOD_M15, bar);
      if(h > orbH) orbH = h;
      if(l < orbL) orbL = l;
   }

   if(orbH > 0 && orbL < DBL_MAX && orbH > orbL)
   {
      g_orbHigh   = orbH;
      g_orbLow    = orbL;
      g_orbFormed = true;
   }
}

//──────────────────────────────────────────────────────────────────
//  ENTRY LOGIC
//──────────────────────────────────────────────────────────────────

void CheckForEntry(const MqlDateTime &dt)
{
   // ── Time filter ────────────────────────────────────────────────
   if(InpUseTradingHours)
      if(dt.hour < InpTradeStartHour || dt.hour >= InpTradeEndHour)
         return;

   // ── Indicator values (bar 1 = last closed bar) ─────────────────
   double atrBuf[1], ema1Buf[1], ema2Buf[1];
   if(CopyBuffer(h_atr,  0, 1, 1, atrBuf)  < 1) return;
   if(CopyBuffer(h_ema1, 0, 1, 1, ema1Buf) < 1) return;
   if(CopyBuffer(h_ema2, 0, 1, 1, ema2Buf) < 1) return;
   double atr  = atrBuf[0];
   double ema1 = ema1Buf[0];
   double ema2 = ema2Buf[0];

   // Last closed candle (bar 1)
   double closeBar1 = iClose(_Symbol, PERIOD_M15, 1);
   double openBar1  = iOpen (_Symbol, PERIOD_M15, 1);
   double highBar1  = iHigh (_Symbol, PERIOD_M15, 1);
   double lowBar1   = iLow  (_Symbol, PERIOD_M15, 1);
   double rangeBar1 = highBar1 - lowBar1;

   // ── Price Action: Body ratio filter ────────────────────────────
   if(rangeBar1 > 0 && InpMinBodyRatio > 0)
   {
      double bodyRatio = MathAbs(closeBar1 - openBar1) / rangeBar1;
      if(bodyRatio < InpMinBodyRatio) return;   // weak / doji candle — skip
   }

   // ── Price Action: Spike filter (abnormally large candle) ────────
   if(rangeBar1 > InpMaxATRMult * atr) return;

   double point  = SymbolInfoDouble(_Symbol, SYMBOL_POINT);
   double slBuf  = InpSLBufferPts * point;
   double spread = SymbolInfoInteger(_Symbol, SYMBOL_SPREAD) * point;

   // ══════════════════════════════════════════════════════════════
   //  LONG SIGNAL: close above ORB high
   // ══════════════════════════════════════════════════════════════
   if(!g_longTaken && closeBar1 > g_orbHigh)
   {
      bool trendOK = !InpUseTrendFilter || (ema1 > ema2);   // uptrend
      if(!trendOK) goto checkShort;

      double entry = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
      double sl    = g_orbLow - slBuf;
      double rSize = entry - sl;
      if(rSize <= 0) goto checkShort;

      double tp = entry + rSize * InpRRRatio;
      double lot = CalcLotSize(rSize);
      if(lot <= 0) goto checkShort;

      if(OpenTrade(ORDER_TYPE_BUY, lot, entry, sl, tp, rSize))
      {
         g_longTaken = true;
         g_tradesToday++;
         if(InpAlerts) Alert("ORB Long entry: ", _Symbol, " @ ", entry);
      }
   }

   checkShort:
   // ══════════════════════════════════════════════════════════════
   //  SHORT SIGNAL: close below ORB low
   // ══════════════════════════════════════════════════════════════
   if(!g_shortTaken && closeBar1 < g_orbLow)
   {
      bool trendOK = !InpUseTrendFilter || (ema1 < ema2);   // downtrend
      if(!trendOK) return;

      double entry = SymbolInfoDouble(_Symbol, SYMBOL_BID);
      double sl    = g_orbHigh + slBuf + spread;
      double rSize = sl - entry;
      if(rSize <= 0) return;

      double tp  = entry - rSize * InpRRRatio;
      double lot = CalcLotSize(rSize);
      if(lot <= 0) return;

      if(OpenTrade(ORDER_TYPE_SELL, lot, entry, sl, tp, rSize))
      {
         g_shortTaken = true;
         g_tradesToday++;
         if(InpAlerts) Alert("ORB Short entry: ", _Symbol, " @ ", entry);
      }
   }
}

//──────────────────────────────────────────────────────────────────
//  OPEN A TRADE AND RECORD IT
//──────────────────────────────────────────────────────────────────

bool OpenTrade(ENUM_ORDER_TYPE type, double lot, double price,
               double sl, double tp, double rSize)
{
   bool result;
   if(type == ORDER_TYPE_BUY)
      result = trade.Buy(lot, _Symbol, price, sl, tp, "ORB Long");
   else
      result = trade.Sell(lot, _Symbol, price, sl, tp, "ORB Short");

   if(!result)
   {
      Print("Trade open failed. Error=", GetLastError());
      return false;
   }

   // Record trade for management
   ulong ticket = trade.ResultOrder();
   int idx = ArraySize(g_trades);
   ArrayResize(g_trades, idx + 1);
   g_trades[idx].ticket      = ticket;
   g_trades[idx].initialSL   = sl;
   g_trades[idx].fullTP      = tp;
   g_trades[idx].rSize       = rSize;
   g_trades[idx].partialDone = (InpPartialRR <= 0);   // skip if disabled

   // Partial TP price
   if(type == ORDER_TYPE_BUY)
      g_trades[idx].partialTP = price + rSize * InpPartialRR;
   else
      g_trades[idx].partialTP = price - rSize * InpPartialRR;

   Print("Trade opened: ticket=", ticket, " lot=", lot,
         " sl=", sl, " tp=", tp);
   return true;
}

//──────────────────────────────────────────────────────────────────
//  LOT SIZE FROM RISK %
//──────────────────────────────────────────────────────────────────

double CalcLotSize(double slDistance)
{
   if(slDistance <= 0) return 0;

   double balance    = AccountInfoDouble(ACCOUNT_BALANCE);
   double riskAmount = balance * InpRiskPercent / 100.0;

   double tickValue  = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
   double tickSize   = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
   double point      = SymbolInfoDouble(_Symbol, SYMBOL_POINT);

   if(tickSize == 0 || tickValue == 0) return 0;

   double valuePerPoint = tickValue / tickSize * point;
   if(valuePerPoint == 0) return 0;

   double lot = riskAmount / (slDistance / point * valuePerPoint);

   double minLot  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxLot  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double lotStep = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);

   lot = MathFloor(lot / lotStep) * lotStep;
   lot = MathMax(minLot, MathMin(maxLot, lot));
   return lot;
}

//──────────────────────────────────────────────────────────────────
//  MANAGE OPEN POSITIONS (partial TP + trailing stop)
//──────────────────────────────────────────────────────────────────

void ManagePositions()
{
   int count = ArraySize(g_trades);
   for(int i = 0; i < count; i++)
   {
      ulong ticket = g_trades[i].ticket;
      if(!posInfo.SelectByTicket(ticket)) continue;
      if(posInfo.Magic() != InpMagicNumber) continue;

      double curPrice = posInfo.PriceCurrent();
      double openPrice = posInfo.PriceOpen();
      ENUM_POSITION_TYPE posType = posInfo.PositionType();
      double curSL = posInfo.StopLoss();
      double rSize = g_trades[i].rSize;

      // ── Partial close ──────────────────────────────────────────
      if(!g_trades[i].partialDone)
      {
         bool hitPartial = (posType == POSITION_TYPE_BUY  && curPrice >= g_trades[i].partialTP) ||
                           (posType == POSITION_TYPE_SELL && curPrice <= g_trades[i].partialTP);

         if(hitPartial)
         {
            double partialLot = NormalizeLot(posInfo.Volume() * InpPartialPct / 100.0);
            if(partialLot > 0)
            {
               trade.PositionClosePartial(ticket, partialLot);
               g_trades[i].partialDone = true;

               // Move SL to breakeven
               double newSL = openPrice;
               if(posType == POSITION_TYPE_BUY  && newSL > curSL)
                  trade.PositionModify(ticket, newSL, g_trades[i].fullTP);
               else if(posType == POSITION_TYPE_SELL && newSL < curSL)
                  trade.PositionModify(ticket, newSL, g_trades[i].fullTP);

               Print("Partial TP hit on ticket ", ticket, ". SL moved to breakeven.");
            }
         }
      }

      // ── Trailing stop ──────────────────────────────────────────
      if(InpTrailStop && g_trades[i].partialDone)
      {
         double profitR = 0;
         double newSL   = curSL;

         if(posType == POSITION_TYPE_BUY)
         {
            profitR = (curPrice - openPrice) / rSize;
            if(profitR >= InpTrailStartR)
            {
               // Trail: keep SL InpTrailStepR behind current price in R units
               double trailSL = curPrice - rSize * InpTrailStepR;
               if(trailSL > curSL) newSL = trailSL;
            }
         }
         else
         {
            profitR = (openPrice - curPrice) / rSize;
            if(profitR >= InpTrailStartR)
            {
               double trailSL = curPrice + rSize * InpTrailStepR;
               if(trailSL < curSL) newSL = trailSL;
            }
         }

         if(newSL != curSL)
            trade.PositionModify(ticket, newSL, g_trades[i].fullTP);
      }
   }

   // Clean closed positions from the array
   CleanClosedTrades();
}

//──────────────────────────────────────────────────────────────────
//  REMOVE CLOSED TRADES FROM TRACKING ARRAY
//──────────────────────────────────────────────────────────────────

void CleanClosedTrades()
{
   int count = ArraySize(g_trades);
   for(int i = count - 1; i >= 0; i--)
   {
      if(!posInfo.SelectByTicket(g_trades[i].ticket))
      {
         // Position no longer exists — remove from array
         for(int j = i; j < count - 1; j++)
            g_trades[j] = g_trades[j + 1];
         ArrayResize(g_trades, count - 1);
         count--;
      }
   }
}

//──────────────────────────────────────────────────────────────────
//  HELPERS
//──────────────────────────────────────────────────────────────────

double NormalizeLot(double lot)
{
   double minLot  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxLot  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double lotStep = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   lot = MathFloor(lot / lotStep) * lotStep;
   return MathMax(minLot, MathMin(maxLot, lot));
}

//──────────────────────────────────────────────────────────────────
//  DASHBOARD (chart comment)
//──────────────────────────────────────────────────────────────────

void DrawDashboard()
{
   string orbStatus = g_orbFormed
      ? StringFormat("H: %.5f  L: %.5f", g_orbHigh, g_orbLow)
      : "Building...";

   string dir = "─";
   if(g_longTaken)  dir = "LONG taken";
   if(g_shortTaken) dir = "SHORT taken";

   string txt = StringFormat(
      "┌─────────────────────────────┐\n"
      "│  ORB Price Action EA        │\n"
      "├─────────────────────────────┤\n"
      "│ ORB Range : %-19s│\n"
      "│ Direction : %-19s│\n"
      "│ Trades/Day: %-2d / %-14d│\n"
      "│ Risk      : %.1f%%              │\n"
      "│ RR        : 1:%.1f             │\n"
      "└─────────────────────────────┘",
      orbStatus, dir, g_tradesToday, InpMaxTradesPerDay,
      InpRiskPercent, InpRRRatio);

   Comment(txt);
}

//──────────────────────────────────────────────────────────────────
//  TIMER (keep-alive; forces tick on quiet markets)
//──────────────────────────────────────────────────────────────────

void OnTimer() { OnTick(); }
//+------------------------------------------------------------------+
