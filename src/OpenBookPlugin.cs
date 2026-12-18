using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenBook
{
    public static class R
    {
        static readonly Dictionary<string, FieldInfo> _fc = new Dictionary<string, FieldInfo>();
        static readonly Dictionary<string, MethodInfo> _mc = new Dictionary<string, MethodInfo>();
        public static object GetRaw(object obj, string name)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            string k = t.FullName + "|" + name;
            if (!_fc.TryGetValue(k, out FieldInfo fi))
            {
                Type tt = t;
                while (tt != null)
                {
                    fi = tt.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (fi != null) break;
                    tt = tt.BaseType;
                }
                _fc[k] = fi;
            }
            return fi == null ? null : fi.GetValue(obj);
        }
        public static T Get<T>(object obj, string name)
        {
            object v = GetRaw(obj, name);
            if (v == null) return default(T);
            return (T)v;
        }
        public static object Call(object obj, string name, params object[] args)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            string k = t.FullName + "|" + name + "|" + args.Length;
            if (!_mc.TryGetValue(k, out MethodInfo mi))
            {
                Type tt = t;
                while (tt != null && mi == null)
                {
                    foreach (var m in tt.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (m.Name == name && m.GetParameters().Length == args.Length) { mi = m; break; }
                    tt = tt.BaseType;
                }
                _mc[k] = mi;
            }
            if (mi == null) throw new Exception("method not found: " + name);
            return mi.Invoke(obj, args);
        }
        public static void SetRaw(object obj, string name, object val)
        {
            if (obj == null) return;
            Type t = obj.GetType();
            string k = t.FullName + "|" + name;
            if (!_fc.TryGetValue(k, out FieldInfo fi))
            {
                Type tt = t;
                while (tt != null)
                {
                    fi = tt.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (fi != null) break;
                    tt = tt.BaseType;
                }
                _fc[k] = fi;
            }
            if (fi == null) throw new Exception("field not found: " + name);
            fi.SetValue(obj, val);
        }
        public static object GetStaticRaw(string typeName, string member)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(typeName, false);
                if (t == null) continue;
                var p = t.GetProperty(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null) return p.GetValue(null);
                var f = t.GetField(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) return f.GetValue(null);
            }
            return null;
        }
        public static string S(object o) { return o == null ? "" : o.ToString(); }
    }

    public class BookEntry
    {
        public string Key;
        public string Title;
        public string Body;
        public float Updated;
        public Func<bool> Alive;
        public GameBase Owner;
    }

    public static class Book
    {
        public static readonly List<BookEntry> Entries = new List<BookEntry>();
        public static void Set(string key, string title, string body, Func<bool> alive = null, GameBase owner = null)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Key == key)
                {
                    Entries[i].Title = title; Entries[i].Body = body; Entries[i].Updated = Time.unscaledTime; Entries[i].Alive = alive; Entries[i].Owner = owner;
                    return;
                }
            }
            Entries.Add(new BookEntry { Key = key, Title = title, Body = body, Updated = Time.unscaledTime, Alive = alive, Owner = owner });
        }
        public static void Clear(string key) { Entries.RemoveAll(e => e.Key == key); }
        public static void ClearWhere(Func<BookEntry, bool> pred) { Entries.RemoveAll(e => pred(e)); }
        public static void Prune()
        {
            Entries.RemoveAll(e => (e.Owner != null && !e.Owner.isPlaying) || (e.Alive != null && !e.Alive()));
        }
    }

    public static class Hooks
    {
        public static System.Random SeedRng(GameBase gb, int ctx = 0)
        {
            return (System.Random)R.Call(gb, "GetSeededRandom", ctx);
        }
        public static double EV(GameBase gb)
        {
            var p = typeof(GameBase).GetProperty("EstimatedValue", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (p == null) return 1.0;
            return Convert.ToDouble(p.GetValue(gb));
        }
        public static string Cards(IEnumerable<CardData> cs) { return string.Join(" ", cs.Select(c => c.GetDisplayString()).ToArray()); }
        public static int BjValue(IList<CardData> hand)
        {
            int num = 0, aces = 0;
            foreach (var c in hand) { if (c.Rank == Rank.Ace) { aces++; num += 11; } else num += c.GetBlackjackValue(); }
            while (num > 21 && aces > 0) { num -= 10; aces--; }
            return num;
        }
        public static int PokerRank(IList<CardData> hand)
        {
            if (hand.Count != 5) return 0;
            var values = hand.Select(c => (int)c.Rank).ToList();
            var suits = hand.Select(c => (int)c.Suit).ToList();
            bool flush = suits.All(s => s == suits[0]);
            bool straight = IsStraight(values);
            if (straight && flush) return 8;
            var groups = values.GroupBy(v => v).Select(g => g.Count()).OrderByDescending(x => x).ToArray();
            if (groups[0] == 4) return 7;
            if (groups[0] == 3 && groups.Length > 1 && groups[1] == 2) return 6;
            if (flush) return 5;
            if (straight) return 4;
            if (groups[0] == 3) return 3;
            if (groups.Length >= 2 && groups[0] == 2 && groups[1] == 2) return 2;
            if (groups[0] == 2) return 1;
            return 0;
        }
        static bool IsStraight(List<int> values)
        {
            if (values.Distinct().Count() != 5) return false;
            var s = values.OrderBy(v => v).ToList();
            if (Consec(s)) return true;
            if (s.Contains(1))
            {
                var a = s.Select(v => v == 1 ? 14 : v).OrderBy(v => v).ToList();
                if (Consec(a)) return true;
            }
            return false;
        }
        static bool Consec(List<int> s) { for (int i = 1; i < s.Count; i++) if (s[i] != s[i - 1] + 1) return false; return true; }
        public static int PokerMult(int rank)
        {
            switch (rank) { case 8: return 50; case 7: return 25; case 6: return 9; case 5: return 6; case 4: return 4; case 3: return 3; case 2: return 2; case 1: return 1; default: return 0; }
        }
        public static string PokerName(int rank)
        {
            switch (rank) { case 8: return "同花顺"; case 7: return "四条"; case 6: return "葫芦"; case 5: return "同花"; case 4: return "顺子"; case 3: return "三条"; case 2: return "两对"; case 1: return "一对"; default: return "高牌"; }
        }
        public static List<CardData> ToCards(object o)
        {
            var l = new List<CardData>();
            if (o is IEnumerable e) foreach (var x in e) if (x is CardData c) l.Add(c);
            return l;
        }
        // Mirrors CrossyRoad.GetCrashChanceForStep(step) exactly (EV cancels in the ratio, but keep the source formula).
        public static float CrossyChance(CrossyRoad cr, int step)
        {
            double[] mult = R.GetRaw(cr, "stepMultipliers") as double[];
            if (mult == null || mult.Length == 0) return 0f;
            int maxSteps = R.Get<int>(cr, "maxSteps");
            int maxPlay = Mathf.Max(0, Mathf.Min(maxSteps, mult.Length - 1));
            if (step < 0) return 0f;
            if (step >= maxPlay) return 1f;
            double m0 = mult[Mathf.Clamp(step, 0, mult.Length - 1)];
            double m1 = mult[Mathf.Clamp(step + 1, 0, mult.Length - 1)];
            double ev = EV(cr);
            double num = ev / m0;
            double num2 = ev / m1 / num;
            return Mathf.Clamp01((float)(1.0 - num2));
        }
        // ---- pre-bet prediction helpers ----
        public static List<int> PredMines(Minesweeper m)
        {
            var result = new List<int>();
            var tiles = R.GetRaw(m, "tiles") as ICollection;
            if (tiles == null) return result;
            int count = tiles.Count;
            int mine = Mathf.Clamp(R.Get<int>(m, "_currentMineCount"), 1, count - 1);
            var rng = SeedRng(m, 0);
            int[] arr = new int[count];
            for (int i = 0; i < count; i++) arr[i] = i;
            for (int j = 0; j < mine; j++)
            {
                int num = rng.Next(j, count);
                int t = arr[j]; arr[j] = arr[num]; arr[num] = t;
                result.Add(arr[j]);
            }
            result.Sort();
            return result;
        }
        public static List<int> PredTower(DragonTower tw)
        {
            var result = new List<int>();
            var floors = R.GetRaw(tw, "floors") as IEnumerable;
            if (floors == null) return result;
            var rng = SeedRng(tw, 0);
            foreach (var f in floors) result.Add(rng.Next(0, 4));
            return result;
        }
        // Mirrors DuckRaceDuck.DuckRaceRoutine. Valid only together with Patch_DuckQuackRoutine,
        // which stops the quack coroutine from consuming the shared race RNG.
        public static double[] DuckTimes(DuckRace d)
        {
            var ducks = R.GetRaw(d, "ducks") as IList;
            if (ducks == null) return new double[0];
            float startZ = d.startPoint.localPosition.z;
            float endZ = d.endPoint.localPosition.z;
            var times = new double[ducks.Count];
            for (int i = 0; i < ducks.Count; i++)
            {
                object duck = ducks[i];
                float minD = R.Get<float>(duck, "minStepDistance"), maxD = R.Get<float>(duck, "maxStepDistance");
                float minW = R.Get<float>(duck, "minStepDelay"), maxW = R.Get<float>(duck, "maxStepDelay");
                float tween = R.Get<float>(duck, "stepTweenDuration");
                var rng = SeedRng(d, i * 999);
                float z = startZ; double t = 0; int guard = 0;
                while (guard++ < 100000)
                {
                    float step = Mathf.Lerp(minD, maxD, (float)rng.NextDouble());
                    z = Mathf.Min(z + step, endZ);
                    t += tween;
                    if (Mathf.Approximately(z, endZ)) break;
                    float wait = Mathf.Lerp(minW, maxW, (float)rng.NextDouble());
                    t += wait;
                }
                times[i] = t;
            }
            return times;
        }
        // Top cards of the LIVE deck (already shuffled). An empty deck is reshuffled inside
        // DrawCardFromDeck on the first draw; that fresh shuffle is simulated here too.
        public static string NextCards(GameBase g, int n)
        {
            var deck = R.GetRaw(g, "deck") as IList;
            if (deck == null) return "?";
            var list = new List<CardData>();
            foreach (var o in deck) list.Add((CardData)o);
            if (list.Count == 0)
            {
                int decks = R.Get<int>(g, "numberOfDecks");
                for (int d = 0; d < decks; d++)
                    foreach (Suit s in Enum.GetValues(typeof(Suit)))
                        for (int r = 1; r <= 13; r++) list.Add(new CardData(s, (Rank)r));
                var rng = SeedRng(g, list.Count * 10000);
                for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(0, i + 1); var tmp = list[i]; list[i] = list[j]; list[j] = tmp; }
            }
            else if (list.Count < n) return "(牌堆剩 " + list.Count + " 张, 不足 " + n + " 张, 中途会重洗, 略)";
            var outp = new List<string>();
            for (int i = 0; i < n; i++) outp.Add(list[i].GetDisplayString());
            return string.Join(" ", outp.ToArray());
        }
        // ---- pre-bet prediction helpers (part 2) ----
        public static System.Random SeedRngAt(GameBase gb, int ctx, int turnOffset)
        {
            if (turnOffset == 0) return SeedRng(gb, ctx);
            var mgr = Object.FindObjectOfType<SeededRandomManager>();
            var gm = Object.FindObjectOfType<GameManager>();
            if (mgr == null || gm == null) return null;
            int currentSeed = mgr.CurrentSeed;
            int daysPassed = gm.daysPassed;
            int gameTurn = R.Get<int>(gb, "gameTurn") + turnOffset;
            Vector3 position = gb.transform.position;
            long num = (((((currentSeed * 2654435761u + daysPassed) ^ (gameTurn * 2246822519u)) * 2654435761u + (int)(position.x * 1000f)) ^ ((int)(position.y * 1000f) * 2246822519u)) * 2654435761u + (int)(position.z * 1000f)) ^ (ctx * 2246822519u);
            long num2 = (num ^ (num >> 32)) * 2246822507u;
            long num3 = (num2 ^ (num2 >> 16)) * 3266489917u;
            return new System.Random((int)(num3 ^ (num3 >> 13)));
        }
        static WheelResult[] WheelResults(Wheel w)
        {
            try { var r = R.Call(w, "get_Results") as WheelResult[]; if (r != null) return r; } catch { }
            Transform rp = R.GetRaw(w, "resultsParent") as Transform;
            return rp != null ? rp.GetComponentsInChildren<WheelResult>() : new WheelResult[0];
        }
        static string AncestorPath(Transform t)
        {
            var parts = new List<string>();
            int guard = 0;
            while (t != null && guard++ < 8) { parts.Add(t.name); t = t.parent; }
            return string.Join("/", parts.ToArray());
        }
        static readonly HashSet<int> _wheelLogged = new HashSet<int>();
        // Simulates where the wheel (and, for roulette, the ball wheel) ends up after the DOTween spin,
        // then mirrors Wheel.FindResult: the result marker nearest to resultSelector wins.
        public static string SimWheel(Wheel w, System.Random rng, out int idx)
        {
            idx = -1;
            if (w == null || rng == null) return null;
            bool roulette = w is RouletteWheel;
            float wheelZ = 0f, ballZ = 0f;
            bool dir = R.Get<bool>(w, "spinDirection");
            float minTurn = Convert.ToSingle(R.GetRaw(w, "minTurnAmount"));
            if (roulette)
            {
                float num = 9.72973f;
                float a = (float)rng.Next(0, 37) * num;
                float b = (float)rng.Next(0, 37) * num;
                float fa = minTurn * 360f + a;
                float angle = minTurn * 360f + b;
                if (dir) fa *= -1f;
                wheelZ = -fa;
                ballZ = -angle;
            }
            else
            {
                float num = (float)(rng.NextDouble() * 360.0);
                float f = minTurn * 360f + num;
                if (dir) f *= -1f;
                wheelZ = -f;
            }
            Transform wt = R.GetRaw(w, "wheelTransform") as Transform;
            Transform bw = roulette ? (R.GetRaw(w, "ballWheel") as Transform) : null;
            Transform sel = R.GetRaw(w, "resultSelector") as Transform;
            var res = WheelResults(w);
            if (wt == null || sel == null || res == null || res.Length == 0) return null;
            if (_wheelLogged.Add(w.GetInstanceID()))
            {
                OpenBookPlugin.Log("wheel geom " + w.GetType().Name + " " + w.name + " n=" + res.Length + " wt=" + wt.name + " wtZ=" + wt.localEulerAngles.z.ToString("0.0") + " bw=" + (bw != null ? bw.name : "null") + " res0=" + AncestorPath(res[0].transform) + " sel=" + AncestorPath(sel) + " selPos=" + sel.position.ToString("0.00"));
            }
            Vector3 sp = sel.position;
            float best = float.MaxValue; int bi = -1;
            for (int i = 0; i < res.Length; i++)
            {
                if (res[i] == null) continue;
                Transform rt = res[i].transform;
                Transform anc = null; float z = 0f;
                if (bw != null && rt.IsChildOf(bw)) { anc = bw; z = ballZ; }
                else if (rt.IsChildOf(wt) || rt == wt) { anc = wt; z = wheelZ; }
                Vector3 pos;
                if (anc != null && anc.parent != null)
                {
                    Vector3 lp = anc.InverseTransformPoint(rt.position);
                    pos = anc.parent.TransformPoint(Quaternion.Euler(0f, 0f, z) * Vector3.Scale(lp, anc.localScale));
                }
                else pos = rt.position;
                float d2 = (pos - sp).sqrMagnitude;
                if (d2 < best) { best = d2; bi = i; }
            }
            idx = bi;
            return bi >= 0 ? res[bi].result : null;
        }
        static int SlotsHash(int seed, int num2, int i)
        {
            unchecked
            {
                int num4 = (seed * 31 + num2) * 31 + i;
                int num5 = (num4 ^ (num4 >> 16)) * 2146121005;
                int num6 = (num5 ^ (num5 >> 15)) * -2073254261;
                return (num6 ^ (num6 >> 16)) & 0x7FFFFFFF;
            }
        }
        // Mirrors SlotReel.RpcStartScrolling/UpdateReel/GetResult + Slots.GetWinningPatterns.
        // The sprite of a visible cell is the one written when that symbol wrapped in its previous cycle.
        public static string PredSlots(Slots slots)
        {
            var reels = R.GetRaw(slots, "reels") as IList;
            if (reels == null || reels.Count == 0) return "?";
            float spinDuration = Convert.ToSingle(R.GetRaw(slots, "spinDuration"));
            int spinCount = Convert.ToInt32(R.GetRaw(slots, "spinCount"));
            float delay = Convert.ToSingle(R.GetRaw(slots, "delayBetweenReels"));
            var all = new List<int>();
            var cols = new List<string>();
            var dg = new List<string>();
            for (int ri = 0; ri < reels.Count; ri++)
            {
                object reel = reels[ri];
                var syms = R.GetRaw(reel, "symbols") as Image[];
                var atlas = R.GetRaw(reel, "atlas") as Sprite[];
                if (syms == null || syms.Length < 2 || atlas == null || atlas.Length == 0) return "?";
                float[] posY = syms.OrderByDescending(s => s.rectTransform.anchoredPosition.y).Select(s => s.rectTransform.anchoredPosition.y).ToArray();
                int n = posY.Length;
                float step = Mathf.Abs(posY[0] - posY[1]);
                float L = Mathf.Abs(posY[0] - posY[n - 1]);
                float botY = posY[n - 1];
                float M = L + step;
                if (M <= 0f) return "?";
                float dur = spinDuration + ri * delay;
                int turnCount = spinCount + Mathf.RoundToInt((float)ri * dur / spinDuration);
                var srng = SeedRng(slots, ri * 10000);
                if (srng == null) return "?";
                int seed = srng.Next(int.MinValue, int.MaxValue);
                int cs = new System.Random(seed).Next();
                float F = L * (float)turnCount;
                float rem = F % M;
                int C = Mathf.FloorToInt(F / M);
                var rows = new List<KeyValuePair<float, int>>();
                for (int i = 0; i < n; i++)
                {
                    float num3 = posY[i] - rem;
                    bool wrapped = false;
                    while (num3 < botY) { num3 += M; wrapped = true; }
                    int c = wrapped ? C : C - 1;
                    if (c < 0) c = 0;
                    int idx = SlotsHash(cs, c, i) % atlas.Length;
                    rows.Add(new KeyValuePair<float, int>(num3, idx));
                }
                rows.Sort((p, q) => q.Key.CompareTo(p.Key));
                var col = new List<int>();
                for (int r = 0; r < rows.Count - 1; r++) { col.Add(rows[r].Value); all.Add(rows[r].Value); }
                cols.Add(string.Join("", col.Select(v => v.ToString()).ToArray()));
                dg.Add("r" + ri + "{cs=" + cs + " seed=" + seed + " turns=" + turnCount + " dur=" + dur.ToString("0.###") + " F=" + F.ToString("0.###") + " rem=" + rem.ToString("0.###") + " C=" + C + " pos=[" + string.Join(",", posY.Select(v => v.ToString("0.###")).ToArray()) + "] step=" + step.ToString("0.###") + " L=" + L.ToString("0.###") + " M=" + M.ToString("0.###") + " bot=" + botY.ToString("0.###") + " raw=" + string.Join(",", rows.Select(p => p.Key.ToString("0.###") + ":" + p.Value).ToArray()) + "}");
            }
            var pats = R.GetRaw(slots, "patterns") as IList;
            double total = 0.0; var hits = new List<string>();
            if (pats != null)
            {
                foreach (var pat in pats)
                {
                    float pm = Convert.ToSingle(R.GetRaw(pat, "multiplier"));
                    object grid = R.GetRaw(pat, "grid");
                    bool[] vals = grid != null ? R.GetRaw(grid, "values") as bool[] : null;
                    if (vals == null) continue;
                    var idxs = new List<int>();
                    for (int i = 0; i < vals.Length && i < all.Count; i++) if (vals[i]) idxs.Add(i);
                    if (idxs.Count == 0) continue;
                    int first = all[idxs[0]]; bool same = true;
                    foreach (int k in idxs) if (all[k] != first) { same = false; break; }
                    if (!same) continue;
                    float weight = 1f - ((float)first - 1.5f) * 0.5f;
                    total += pm * weight;
                    string nm = pat is Object ? ((Object)pat).name : "pattern";
                    hits.Add(nm + " " + pm.ToString("0.##") + "x*" + weight.ToString("0.##") + "=" + (pm * weight).ToString("0.##") + "x");
                }
            }
            total *= EV(slots);
            string hs = hits.Count > 0 ? string.Join(", ", hits.ToArray()) : "无中奖线";
            try
            {
                int sid = slots.GetInstanceID();
                LastSlotsCols[sid] = string.Join("|", cols.ToArray());
                LastSlotsTotal[sid] = total;
                LastSlotsDiag[sid] = string.Join(" ", dg.ToArray());
            }
            catch { }
            return "预测转出(每列=一个卷轴, 自上而下符号atlas索引): " + string.Join(" | ", cols.ToArray()) + " → " + (total > 0 ? ("预计中奖 " + total.ToString("0.###") + "x [" + hs + "]") : "预计不中 (0x)");
        }
        static System.Random CloneRandomFields(System.Random r)
        {
            if (r == null) return null;
            try
            {
                var t = typeof(System.Random);
                FieldInfo fa = null, fi = null, fp = null;
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                {
                    if (f.FieldType == typeof(int[])) { if (fa == null) fa = f; }
                    else if (f.FieldType == typeof(int))
                    {
                        string ln = f.Name.ToLowerInvariant();
                        if (ln.Contains("inextp")) fp = f;
                        else if (ln.Contains("inext")) fi = f;
                    }
                }
                if (fa == null || fi == null || fp == null) return null;
                var clone = new System.Random(0);
                fa.SetValue(clone, ((int[])fa.GetValue(r)).Clone());
                fi.SetValue(clone, fi.GetValue(r));
                fp.SetValue(clone, fp.GetValue(r));
                return clone;
            }
            catch { return null; }
        }
        // Keno draws from the GLOBAL SeededRandomManager stream; clone its Random state and replay the shuffle.
        public static readonly Dictionary<int, string> LastSlotsCols = new Dictionary<int, string>();
        public static readonly Dictionary<int, double> LastSlotsTotal = new Dictionary<int, double>();
        public static readonly Dictionary<int, string> LastSlotsDiag = new Dictionary<int, string>();
        public static List<int> LastKenoPred = null;
        public static List<int> PredKeno(Keno k)
        {
            try
            {
                var mgr = Object.FindObjectOfType<SeededRandomManager>();
                var r = CloneRandomFields(R.GetRaw(mgr, "_random") as System.Random);
                if (r == null) return null;
                int n = 0;
                try { var arr = R.Call(k, "get_Buttons") as Array; if (arr != null) n = arr.Length; } catch { }
                if (n == 0) { Transform bp = R.GetRaw(k, "buttonsParent") as Transform; if (bp != null) n = bp.childCount; }
                if (n <= 0) return null;
                int dc = Convert.ToInt32(R.GetRaw(k, "diamondCount"));
                var list = new List<int>();
                for (int i = 0; i < n; i++) list.Add(i);
                for (int num2 = list.Count - 1; num2 > 0; num2--)
                {
                    int num3 = r.Next(0, num2 + 1);
                    int tmp = list[num2]; list[num2] = list[num3]; list[num3] = tmp;
                }
                var res = list.GetRange(0, Mathf.Min(dc, list.Count));
                LastKenoPred = res;
                return res;
            }
            catch (Exception e) { OpenBookPlugin.Log("keno pred: " + e.Message); return null; }
        }
        public static void RememberWheel(Wheel w, List<string> chain)
        {
            try
            {
                var q = new Queue<string>();
                foreach (var s in chain) q.Enqueue(s);
                Hints.WheelPredQueue[w.GetInstanceID()] = q;
            }
            catch { }
        }
        // Top cards of the live deck; an empty deck is reshuffled inside DrawCardFromDeck on first draw (simulated).
        public static List<CardData> NextCardList(GameBase g, int n)
        {
            var res = new List<CardData>();
            var deck = R.GetRaw(g, "deck") as IList;
            if (deck == null) return res;
            var list = new List<CardData>();
            foreach (var o in deck) list.Add((CardData)o);
            if (list.Count == 0)
            {
                int decks = Convert.ToInt32(R.GetRaw(g, "numberOfDecks"));
                for (int d = 0; d < decks; d++)
                    foreach (Suit s in Enum.GetValues(typeof(Suit)))
                        for (int r = 1; r <= 13; r++) list.Add(new CardData(s, (Rank)r));
                var rng = SeedRng(g, list.Count * 10000);
                if (rng == null) return res;
                for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(0, i + 1); var tmp = list[i]; list[i] = list[j]; list[j] = tmp; }
            }
            for (int i = 0; i < n && i < list.Count; i++) res.Add(list[i]);
            return res;
        }
    }

    // ---------------- Patches ----------------

    [HarmonyPatch(typeof(HiLoGame), "RollDice")]
    static class Patch_HiLo_RollDice
    {
        static void Prefix(HiLoGame __instance)
        {
            try
            {
                float roll = (float)Hooks.SeedRng(__instance, 0).NextDouble();
                bool isOver = R.Get<bool>(__instance, "_isOver");
                var slider = R.GetRaw(__instance, "hiLoSlider") as HiLoSlider;
                float cur = slider != null ? slider.currentValue : 0.5f;
                bool win = isOver ? roll >= cur : roll <= cur;
                string dir = isOver ? "猜大 HIGH" : "猜小 LOW";
                string body = "点数=" + (roll * 100f).ToString("0.00") + "%  阈值=" + (cur * 100f).ToString("0.0") + "%  你押: " + dir + "\n=> " + (win ? "【赢】" : "【输】") + "  赔率≈" + (isOver ? (1.0 / (1.0 - cur)) : (1.0 / cur)).ToString("0.00") + "x";
                Book.Set("hilo", "HiLo 骰子", body, () => __instance.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("HiLo patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(Crash), "SetCrashPoint")]
    static class Patch_Crash_SetCrashPoint
    {
        static void Prefix(Crash __instance)
        {
            try
            {
                var rng = Hooks.SeedRng(__instance, 0);
                float inst = R.Get<float>(__instance, "instantCrashChance");
                float num = (float)rng.NextDouble();
                float crashPoint = 1.01f;
                if (num > inst) crashPoint = (float)R.Call(__instance, "GetRandomCrashPoint", (float)rng.NextDouble());
                Book.Set("crash", "Crash 爆点", "本轮爆点 = " + crashPoint.ToString("0.000") + "x" + (num <= inst ? "  (瞬间爆)" : "") + "\n在它之前兑现即可", () => __instance.isPlaying);
                OpenBookPlugin.Log("Crash predicted: " + crashPoint);
            }
            catch (Exception e) { OpenBookPlugin.Log("Crash patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(Minesweeper), "SetMines")]
    static class Patch_Mines_SetMines
    {
        static void Postfix(Minesweeper __instance)
        {
            try
            {
                var set = R.GetRaw(__instance, "_mineIndexes") as HashSet<int>;
                var tiles = R.GetRaw(__instance, "tiles") as ICollection;
                int count = tiles != null ? tiles.Count : 0;
                var arr = set != null ? set.OrderBy(x => x).ToArray() : new int[0];
                Book.Set("mines", "扫雷 Minesweeper", "共 " + count + " 格，地雷 " + arr.Length + " 颗\n雷格索引: " + string.Join(", ", arr.Select(x => x.ToString()).ToArray()) + "\n其余格安全", () => __instance.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("Mines patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(DragonTower), "SetEggs")]
    static class Patch_Tower_SetEggs
    {
        static void Postfix(DragonTower __instance)
        {
            try
            {
                var floors = R.GetRaw(__instance, "floors") as IEnumerable;
                var sb = new StringBuilder();
                int i = 0;
                foreach (var f in floors)
                {
                    int egg = Convert.ToInt32(R.GetRaw(f, "eggIndex"));
                    var btns = R.GetRaw(f, "buttons") as ICollection;
                    int n = btns != null ? btns.Count : 4;
                    sb.AppendLine("第" + (i + 1) + "层: 龙蛋在 [" + egg + "] -> 按其余 " + (n - 1) + " 个按钮安全");
                    i++;
                }
                Book.Set("tower", "DragonTower 龙蛋位置", sb.ToString().TrimEnd(), () => __instance.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("Tower patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(CrossyRoad), "StartGame")]
    static class Patch_Crossy_StartGame
    {
        static void Postfix(CrossyRoad __instance)
        {
            try
            {
                double[] mult = R.GetRaw(__instance, "stepMultipliers") as double[];
                int maxSteps = R.Get<int>(__instance, "maxSteps");
                if (mult == null || mult.Length == 0) return;
                int maxPlay = Mathf.Max(0, Mathf.Min(maxSteps, mult.Length - 1));
                var sb = new StringBuilder();
                int crashAt = -1;
                for (int s = 0; s < maxPlay; s++)
                {
                    double m0 = mult[Mathf.Clamp(s, 0, mult.Length - 1)];
                    double m1 = mult[Mathf.Clamp(s + 1, 0, mult.Length - 1)];
                    float chance = Hooks.CrossyChance(__instance, s);
                    float r = (float)Hooks.SeedRng(__instance, s * 9999).NextDouble();
                    bool crash = r < chance;
                    sb.AppendLine("步" + (s + 1) + ": r=" + r.ToString("0.0000") + " 风险=" + (chance * 100f).ToString("0.0") + "% " + (crash ? "=> 摔死" : "=> 安全 倍率" + m1.ToString("0.00") + "x"));
                    if (crash) { crashAt = s + 1; break; }
                }
                sb.Append("=> 最多安全走 " + (crashAt > 0 ? crashAt - 1 : maxPlay) + " 步" + (crashAt > 0 ? "，第 " + crashAt + " 步会摔" : "，走满可在终步兑现"));
                Book.Set("crossy", "Crossy Road 企鹅", sb.ToString(), () => __instance.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("Crossy patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(FathF), "GetUniqueRandomNumbers")]
    static class Patch_FathF_Unique
    {
        static void Postfix(int count, int min, int max, bool shuffle, List<int> __result)
        {
            try
            {
                if (!shuffle || __result == null) return;
                Book.Set("keno", "Keno 钻石位置", "将被揭示的钻石(按钮索引, 按揭示顺序): " + string.Join(", ", __result.Select(x => x.ToString()).ToArray()), null);
                var kp = Hooks.LastKenoPred;
                bool km = kp != null && kp.Count == __result.Count;
                if (km) for (int i = 0; i < kp.Count; i++) if (kp[i] != __result[i]) { km = false; break; }
                OpenBookPlugin.Log("VERIFY keno pred=[" + (kp != null ? string.Join(",", kp.Select(x => x.ToString()).ToArray()) : "?") + "] actual=[" + string.Join(",", __result.Select(x => x.ToString()).ToArray()) + "] match=" + km);
            }
            catch (Exception e) { OpenBookPlugin.Log("Keno patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(Slots), "GetWinningPatterns")]
    static class Patch_Slots_Winning
    {
        static void Postfix(Slots __instance, object __result)
        {
            try
            {
                if (__result == null) return;
                var sb = new StringBuilder();
                double total = 0;
                foreach (var w in (IEnumerable)__result)
                {
                    object pat = R.GetRaw(w, "Pattern");
                    float mult = R.Get<float>(w, "Multiplier");
                    float pm = pat != null ? R.Get<float>(pat, "multiplier") : 1f;
                    string nm = pat is Object ? ((Object)pat).name : "pattern";
                    total += pm * mult;
                    sb.AppendLine(nm + "  线倍=" + pm.ToString("0.00") + "  权重=" + mult.ToString("0.000") + " => " + (pm * mult).ToString("0.00") + "x");
                }
                sb.Append("合计 " + total.ToString("0.000") + "x * EV=" + Hooks.EV(__instance).ToString("0.00") + " => " + (total * Hooks.EV(__instance)).ToString("0.000"));
                Book.Set("slots", "Slots 中奖线", sb.ToString(), () => __instance.isPlaying);
                try
                {
                    var reels = R.GetRaw(__instance, "reels") as IList;
                    var acts = new List<string>();
                    if (reels != null)
                    {
                        foreach (var reel in reels)
                        {
                            var rr = R.Call(reel, "GetResult") as IList;
                            var sb2 = new StringBuilder();
                            if (rr != null) foreach (var v in rr) sb2.Append(Convert.ToInt32(v));
                            acts.Add(sb2.ToString());
                        }
                    }
                    string ap = string.Join("|", acts.ToArray());
                    string pp; Hooks.LastSlotsCols.TryGetValue(__instance.GetInstanceID(), out pp);
                    double pt; Hooks.LastSlotsTotal.TryGetValue(__instance.GetInstanceID(), out pt);
                    double at = total * Hooks.EV(__instance);
                    OpenBookPlugin.Log("VERIFY slots actual=[" + ap + "] pred=[" + (pp ?? "?") + "] matchCols=" + (pp == ap) + " actualPayout=" + at.ToString("0.###") + " predPayout=" + pt.ToString("0.###"));
                    if (reels != null)
                    {
                        var dsb = new StringBuilder();
                        foreach (var reel in reels)
                        {
                            int csA = R.Get<int>(reel, "_currentSeed");
                            var py = R.GetRaw(reel, "_symbolPosY") as float[];
                            var atlasA = R.GetRaw(reel, "atlas") as Sprite[];
                            var imgs = R.GetRaw(reel, "symbols") as Image[];
                            dsb.Append(" {actSeed=" + csA + " p=[" + (py != null ? string.Join(",", py.Select(v => v.ToString("0.###")).ToArray()) : "?") + "] step=" + R.Get<float>(reel, "_step").ToString("0.###") + " L=" + R.Get<float>(reel, "_reelLenght").ToString("0.###") + " bot=" + R.Get<float>(reel, "_botY").ToString("0.###"));
                            if (imgs != null && atlasA != null)
                            {
                                dsb.Append(" y=[" + string.Join(",", imgs.Select(im => im.rectTransform.anchoredPosition.y.ToString("0.###")).ToArray()) + "] spr=[" + string.Join(",", imgs.Select(im => Array.IndexOf(atlasA, im.sprite).ToString()).ToArray()) + "]");
                            }
                            dsb.Append("}");
                        }
                        OpenBookPlugin.Log("VERIFY slots actualFields:" + dsb.ToString());
                        string dg; Hooks.LastSlotsDiag.TryGetValue(__instance.GetInstanceID(), out dg);
                        OpenBookPlugin.Log("VERIFY slots predDiag: " + dg);
                    }
                }
                catch (Exception ve) { OpenBookPlugin.Log("VERIFY slots err " + ve.Message); }
            }
            catch (Exception e) { OpenBookPlugin.Log("Slots patch: " + e); }
        }
    }

    // DuckRaceDuck.ServerStartRace hands the SAME rng to DuckRaceRoutine and DuckQuackRoutine.
    // The quack coroutine only decides quack SFX timing, but every NextDouble() it takes advances
    // the shared stream and steals a value the race routine expected -> winner is timing dependent.
    // Replace it with an independent-rng quack loop so the race consumes a pure d,d,w,d,d,w,... stream.
    [HarmonyPatch(typeof(DuckRaceDuck), "DuckQuackRoutine")]
    static class Patch_Duck_QuackRoutine
    {
        static bool Prefix(DuckRaceDuck __instance, ref IEnumerator __result)
        {
            try
            {
                __result = QuackLoop(__instance, new System.Random(__instance.GetInstanceID() * 7919 + 13));
                return false;
            }
            catch (Exception e) { OpenBookPlugin.Log("Duck quack patch: " + e); return true; }
        }
        static IEnumerator QuackLoop(DuckRaceDuck duck, System.Random rng)
        {
            var dr = R.GetRaw(duck, "duckRace") as DuckRace;
            while (!(dr != null && dr.hasEnded))
            {
                float seconds = Mathf.Lerp(0.3f, 1f, (float)rng.NextDouble());
                try { R.Call(duck, "RpcDuckQuack"); } catch { }
                yield return new WaitForSeconds(seconds);
            }
        }
    }

    [HarmonyPatch(typeof(Wheel), "FindResult")]
    static class Patch_Wheel_FindResult
    {
        static void Postfix(Wheel __instance, string __result)
        {
            try
            {
                Book.Set("wheel@" + __instance.GetInstanceID(), "转盘结果 " + __instance.name, "结果 = " + __result, null);
                string pred = null;
                Queue<string> q;
                if (Hints.WheelPredQueue.TryGetValue(__instance.GetInstanceID(), out q) && q.Count > 0) pred = q.Dequeue();
                OpenBookPlugin.Log("VERIFY wheel " + __instance.name + "(" + __instance.GetType().Name + ") pred=" + (pred ?? "?") + " actual=" + __result + " match=" + (pred == __result));
            }
            catch (Exception e) { OpenBookPlugin.Log("Wheel patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(DuckRace), "OnDuckFinish")]
    static class Patch_Duck_Finish
    {
        static void Postfix(DuckRace __instance, DuckRaceDuck duck)
        {
            try
            {
                var ducks = R.GetRaw(__instance, "ducks") as IList;
                int idx = ducks != null ? ducks.IndexOf(duck) : -1;
                int bet = R.Get<int>(__instance, "_placedBetIndex");
                Book.Set("duck", "Duck Race 鸭子赛跑", "冠军鸭子索引 = " + idx + "  你押 = " + bet + " => " + (idx == bet ? "【押中】" : "【没押中】"), null);
                var dt2 = Hooks.DuckTimes(__instance);
                int pw = -1; double bt = double.MaxValue;
                for (int i = 0; i < dt2.Length; i++) if (dt2[i] < bt) { bt = dt2[i]; pw = i; }
                OpenBookPlugin.Log("VERIFY duck actual=" + idx + " pred=" + pw + " times=[" + string.Join(",", dt2.Select(x => x.ToString("0.00")).ToArray()) + "] match=" + (idx == pw && pw >= 0));
            }
            catch (Exception e) { OpenBookPlugin.Log("Duck patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(CoinFlip), "DecideWinner")]
    static class Patch_CoinFlip_Decide
    {
        static void Prefix(CoinFlip __instance)
        {
            try
            {
                Rigidbody coin = R.GetRaw(__instance, "coin") as Rigidbody;
                if (coin == null) return;
                float ang = Vector3.Angle(coin.transform.up, Vector3.up);
                Book.Set("coinflip", "CoinFlip 抛硬币", "当前夹角=" + ang.ToString("0.0") + "° => " + (ang > 90f ? "正面 WIN" : "反面 LOSE") + " (物理结果, 仅供参考)", null);
            }
            catch (Exception e) { OpenBookPlugin.Log("CoinFlip patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(Plinko), "OnPuckEnteredPocket")]
    static class Patch_Plinko_Pocket
    {
        static void Postfix(Plinko __instance, int slotIndex)
        {
            try
            {
                double[] sm = R.GetRaw(__instance, "slotMultipliers") as double[];
                double m = (sm != null && slotIndex >= 0 && slotIndex < sm.Length) ? sm[slotIndex] : 0;
                Book.Set("plinko", "Plinko 落槽", "落槽索引 = " + slotIndex + "  倍率 = " + m.ToString("0.00") + "x", null);
            }
            catch (Exception e) { OpenBookPlugin.Log("Plinko patch: " + e); }
        }
    }

    [HarmonyPatch(typeof(Craps), "HandleDiceRolled")]
    static class Patch_Craps_Rolled
    {
        static void Postfix(Craps __instance, int result)
        {
            try
            {
                bool point = R.Get<bool>(__instance, "_isPointPhase");
                int pv = R.Get<int>(__instance, "_pointValue");
                int throws = R.Get<int>(__instance, "_pointPhaseThrows");
                Book.Set("craps", "Craps 骰子", "点数 = " + result + (point ? "  (Point阶段 目标=" + pv + " 已掷=" + throws + ")" : "  (首掷 7/11 赢, 2/3/12 输)"), () => __instance.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("Craps patch: " + e); }
        }
    }

    // ---------------- Betting hints ----------------

    public static class Hints
    {
        public static readonly Dictionary<int, Queue<string>> WheelPredQueue = new Dictionary<int, Queue<string>>();
        static double D(object o) { try { return o == null ? 0.0 : Convert.ToDouble(R.Call(o, "ToDouble")); } catch { return 0.0; } }
        static string Num(double d) { return d.ToString("0.##"); }
        static string Limits(GameBase g)
        {
            try { return "下注范围 $" + Num(D(R.Call(g, "get_MinBet"))) + "~$" + Num(D(R.Call(g, "get_MaxBet"))); } catch { return ""; }
        }
        static string PredCrash(Crash c)
        {
            try
            {
                var rng = Hooks.SeedRng(c, 0);
                float inst = R.Get<float>(c, "instantCrashChance");
                float num = (float)rng.NextDouble();
                float cp = 1.01f;
                if (num > inst) cp = (float)R.Call(c, "GetRandomCrashPoint", (float)rng.NextDouble());
                return cp.ToString("0.000") + "x";
            }
            catch { return "?"; }
        }
        static string PredCrossy(CrossyRoad cr)
        {
            try
            {
                double[] mult = R.GetRaw(cr, "stepMultipliers") as double[];
                if (mult == null || mult.Length == 0) return "?";
                int maxSteps = R.Get<int>(cr, "maxSteps");
                int maxPlay = Mathf.Max(0, Mathf.Min(maxSteps, mult.Length - 1));
                int safe = 0; bool crashed = false;
                for (int s = 0; s < maxPlay; s++)
                {
                    float chance = Hooks.CrossyChance(cr, s);
                    float r = (float)Hooks.SeedRng(cr, s * 9999).NextDouble();
                    if (r < chance) { crashed = true; break; }
                    safe++;
                }
                if (!crashed) return "预测可安全走满 " + safe + " 步（到顶自动兑现）";
                return "预测最多安全 " + safe + " 步（第 " + (safe + 1) + " 步会摔，别走上去）";
            }
            catch { return "?"; }
        }
        static string WheelChain(Wheel w, int maxSpins)
        {
            try
            {
                if (w == null) return "(找不到 wheel)";
                GameBase owner = w.GetComponentInParent<GameBase>();
                if (owner == null) return "(找不到所属机器)";
                bool wof = owner is WheelOfFortune;
                int turns = wof ? maxSpins : 1;
                var list = new List<string>();
                for (int t = 0; t < turns; t++)
                {
                    int idx;
                    var rng = Hooks.SeedRngAt(owner, 0, t);
                    string r = Hooks.SimWheel(w, rng, out idx);
                    if (r == null) return "(该转盘几何未取样)";
                    list.Add(r);
                    if (!wof || r != "Spin") break;
                }
                Hooks.RememberWheel(w, list);
                if (wof)
                {
                    var parts = new List<string>();
                    for (int i = 0; i < list.Count; i++) parts.Add("第" + (i + 1) + "转=" + (list[i] == "Spin" ? "Spin(重转)" : list[i]));
                    return string.Join(" → ", parts.ToArray());
                }
                return string.Join(" → ", list.ToArray());
            }
            catch (Exception e) { return "(err " + e.Message + ")"; }
        }
        public static string Line(GameBase g)
        {
            string nm = g.GetType().Name;
            string lim = Limits(g);
            string tail = lim.Length > 0 ? " (" + lim + ")" : "";
            try
            {
                if (g is HiLoGame)
                {
                    float roll = (float)Hooks.SeedRng(g, 0).NextDouble();
                    var slider = R.GetRaw(g, "hiLoSlider") as HiLoSlider;
                    float cur = slider != null ? slider.currentValue : 0.5f;
                    string rec = roll >= cur ? "押大(HIGH / 滑块右侧)" : "押小(LOW / 滑块左侧)";
                    return "【HiLo 骰子】" + tail + " 先设置滑块阈值与大小，再下注开始。本轮点数=" + (roll * 100f).ToString("0.00") + "%，阈值=" + (cur * 100f).ToString("0.0") + "% → 应" + rec;
                }
                if (g is Crash) return "【Crash】" + tail + " 先下注再开始，倍率上升时手动点 CASH OUT 兑现。本轮预测爆点=" + PredCrash((Crash)g) + "，在此之前兑现。";
                if (g is CrossyRoad) return "【Crossy Road 企鹅】" + tail + " 下注开始后每按一次前进一步，风险递增；随时点 CASH OUT 兑现。" + PredCrossy((CrossyRoad)g) + "，安全步数内兑现。";
                if (g is Minesweeper)
                {
                    int mine = R.Get<int>(g, "_currentMineCount");
                    var tiles = R.GetRaw(g, "tiles") as ICollection;
                    if (!g.isPlaying)
                    {
                        var mm = Hooks.PredMines((Minesweeper)g);
                        return "【扫雷】" + tail + " 下注前可用 +/- 调雷数（当前 " + mine + " 颗 / " + (tiles != null ? tiles.Count : 0) + " 格）。按当前雷数预测下一局雷格索引: " + (mm.Count > 0 ? string.Join(", ", mm.Select(x => x.ToString()).ToArray()) : "?") + " → 开局后点其余安全格、随时 CASH OUT。";
                    }
                    return "【扫雷】" + tail + " 进行中，雷格索引见上面实时条目。";
                }
                if (g is DragonTower)
                {
                    var floors = R.GetRaw(g, "floors") as ICollection;
                    if (!g.isPlaying)
                    {
                        var eggs = Hooks.PredTower((DragonTower)g);
                        var sbT = new StringBuilder();
                        for (int fi = 0; fi < eggs.Count; fi++) sbT.Append("第" + (fi + 1) + "层按[" + (eggs[fi] == 0 ? 1 : 0) + "] ");
                        return "【龙蛋塔】" + tail + " 共 " + (floors != null ? floors.Count : 0) + " 层，4 个按钮索引 0~3。下注前预测每层安全按法(选了一个非龙蛋按钮): " + sbT.ToString().TrimEnd() + " → 下注开局后逐层按，随时 CASH OUT。";
                    }
                    return "【龙蛋塔】" + tail + " 进行中，逐层龙蛋位置见上面实时条目。";
                }
                if (g is Keno)
                {
                    int dc = R.Get<int>(g, "diamondCount"); int mc = R.Get<int>(g, "maxSelectionCount");
                    if (!g.isPlaying)
                    {
                        var kd = Hooks.PredKeno((Keno)g);
                        string kpre = "【Keno 基诺】" + tail + " 先在号码板点选号码（最多 " + mc + " 个），再下注开始。" + dc + " 颗钻石。";
                        if (kd == null) return kpre + "预测不可用（全局随机流尚未初始化）。";
                        string s = kpre + "下注前预测将揭示的按钮索引(按顺序): " + string.Join(", ", kd.Select(x => x.ToString()).ToArray());
                        try
                        {
                            var buttons = R.Call(g, "get_Buttons") as Array;
                            var sel = R.GetRaw(g, "_selectedButtons") as IList;
                            int selCount = sel != null ? sel.Count : 0;
                            if (buttons == null || sel == null || selCount == 0)
                            {
                                int pick = Mathf.Min(dc, mc);
                                if (pick <= 0) pick = kd.Count;
                                s += " → 你还没选号，暂无命中/派彩可算。建议先点选这些按钮(索引即按钮顺序): " + string.Join(", ", kd.Take(pick).Select(x => x.ToString()).ToArray()) + "，选满 " + pick + " 个即可全中，再下注开始。";
                            }
                            else
                            {
                                int hits = 0;
                                var chosen = new List<string>();
                                foreach (var x in kd)
                                {
                                    object btn = buttons.GetValue(x);
                                    if (sel.Contains(btn)) { hits++; chosen.Add(x.ToString()); }
                                }
                                double mult = Convert.ToDouble(R.Call(g, "GetMultiplier", hits));
                                string ms = (double.IsNaN(mult) || double.IsInfinity(mult)) ? "—" : mult.ToString("0.###") + "x";
                                s += " → 你已选中的号码中将被揭示: [" + string.Join(",", chosen.ToArray()) + "] 共命中 " + hits + " 个（已选 " + selCount + " 个号码），预计派彩 " + ms + "。";
                            }
                        }
                        catch (Exception ke) { s += " (hits err " + ke.Message + ")"; }
                        return s + " 注意: 预测读取的是全局随机流当前状态，下注前别再触发别的消耗全局随机的事件。";
                    }
                    return "【Keno 基诺】" + tail + " 进行中，揭示顺序见上面实时条目。";
                }
                if (g is Slots)
                {
                    if (!g.isPlaying)
                    {
                        string ps = Hooks.PredSlots((Slots)g);
                        return "【Slots 老虎机】" + tail + " 没有下注选项，下注后直接开转。" + ps;
                    }
                    return "【Slots 老虎机】" + tail + " 转动中，中奖结果见上面实时条目。";
                }
                if (g is WheelOfFortune)
                {
                    var w = R.GetRaw(g, "wheel") as Wheel;
                    if (!g.isPlaying) return "【命运轮盘】" + tail + " 没有下注选项：下注开转。下注前预测停格结果: " + WheelChain(w, 20) + "（出 Spin 表示该转空转、会再转一次）。";
                    return "【命运轮盘】" + tail + " 转动中，结果见上面实时条目。";
                }
                if (g is MoneyWheel)
                {
                    string curOpt = R.S(R.GetRaw(g, "_currentBettingOption"));
                    if (!g.isPlaying)
                    {
                        var w = R.GetRaw(g, "wheel") as Wheel;
                        string pr = WheelChain(w, 1);
                        string rec = (pr == "Green" || pr == "Blue" || pr == "Red" || pr == "Orange") ? (" → 应选颜色 " + pr + "（" + (pr == "Green" ? "2x" : pr == "Blue" ? "3x" : pr == "Red" ? "5x" : "10x") + "）") : "";
                        return "【金钱轮盘】" + tail + " 开始前在机器上选颜色：Green 2x / Blue 3x / Red 5x / Orange 10x，再下注开转。下注前预测定格=" + pr + rec + "（当前所选=" + curOpt + "）。";
                    }
                    return "【金钱轮盘】" + tail + " 转动中，结果见上面实时条目。";
                }
                if (g is Roulette)
                {
                    if (!g.isPlaying)
                    {
                        var w = R.GetRaw(g, "wheel") as Wheel;
                        string mv = WheelChain(w, 1);
                        string rec = "";
                        if (mv != null)
                        {
                            if (mv == "0") rec = " → 押 0 单号(36x) 或任何都会输（0 通吃其他）。";
                            else
                            {
                                int n2;
                                if (int.TryParse(mv, out n2))
                                {
                                    bool red = n2 % 2 == 1 && n2 <= 10 || n2 >= 19 && n2 <= 28;
                                    string col = red ? "Red" : "Black";
                                    string dozen = n2 <= 12 ? "Dozen1" : (n2 <= 24 ? "Dozen2" : "Dozen3");
                                    int colIdx = ((n2 - 1) % 3) + 1;
                                    rec = " → 押单号 " + n2 + " (36x)；稳押: " + col + "、Odd/Even=" + (n2 % 2 == 1 ? "Odd" : "Even") + "、Low/High=" + (n2 <= 18 ? "Low" : "High") + "、" + dozen + "、Column" + colIdx + " (各 2x/3x)。押其对立面则输。";
                                }
                            }
                        }
                        return "【Roulette 轮盘】" + tail + " 开始在桌上押注（可多押）：单号 36x；Red/Black、Odd/Even、Low(1-18)/High(19-36) 2x；Dozen1-3、Column1-3 3x；0 通吃其他。下注前预测出号=" + mv + rec;
                    }
                    return "【Roulette 轮盘】" + tail + " 转动中，结果见上面实时条目。";
                }
                if (g is DuckRace)
                {
                    if (!g.isPlaying)
                    {
                        var dt = Hooks.DuckTimes((DuckRace)g);
                        if (dt.Length == 0) return "【Duck Race 鸭子赛跑】" + tail + " 开始前先点选一只鸭子（押中 4x）。预测不可用。";
                        int best = 0;
                        for (int i = 1; i < dt.Length; i++) if (dt[i] < dt[best]) best = i;
                        var parts = new List<string>();
                        for (int i = 0; i < dt.Length; i++) parts.Add("鸭" + i + " " + dt[i].ToString("0.00") + "s");
                        return "【Duck Race 鸭子赛跑】" + tail + " 下注前先点选一只鸭子（押中 4x）再下注开始。预测到达时间: " + string.Join(", ", parts.ToArray()) + " → 应押鸭子索引 [" + best + "]（冠军，最新到终点）。";
                    }
                    return "【Duck Race 鸭子赛跑】" + tail + " 比赛中，冠军与押注结果见上面实时条目。";
                }
                if (g is Blackjack) return "【Blackjack 21点】" + tail + " 下注开始发牌：HIT 要牌 / STAND 停牌 / DOUBLE 加倍(再押同额) / SPLIT 分牌(对子再押同额)。要牌/停牌/分牌后最优动作看上面条目里的牌堆与结果提示。";
                if (g is Poker) return "【Poker 扑克】" + tail + " 发 5 张后点击要保留的牌再确认换牌；保留哪几张看上面条目的“最优换牌”。";
                if (g is Baccarat) return "【Baccarat 百家乐】" + tail + " 先选 Player(闲)/Banker(庄)/Tie(和) 再下注：闲/庄 2x，和 10x；结果见上面条目。";
                if (g is Plinko) return "【Plinko】" + tail + " 下注后放球，物理落槽；槽倍率见上面条目。";
                if (g is Craps) return "【Craps 骰子】" + tail + " 下注开始掷骰：首掷 7/11 赢 2x，2/3/12 输；其余进 Point 阶段，掷出点数赢 4x、7 输，超时退注。物理骰子。";
                return "【" + nm + "】" + tail;
            }
            catch (Exception e) { return "【" + nm + "】" + tail + " (hint err " + e.Message + ")"; }
        }
        public static string Build()
        {
            var gs = Object.FindObjectsOfType<GameBase>();
            var list = new List<GameBase>();
            foreach (var g in gs) if (g != null) list.Add(g);
            list.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.GetType().Name, b.GetType().Name);
                if (c != 0) return c;
                Vector3 pa = a.transform.position, pb = b.transform.position;
                c = pa.x.CompareTo(pb.x); if (c != 0) return c;
                c = pa.z.CompareTo(pb.z); if (c != 0) return c;
                return a.GetInstanceID().CompareTo(b.GetInstanceID());
            });
            var totals = new Dictionary<string, int>();
            foreach (var g in list) { string tt = g.GetType().Name; int n; totals.TryGetValue(tt, out n); totals[tt] = n + 1; }
            var idxs = new Dictionary<string, int>();
            var sb = new StringBuilder();
            foreach (var g in list)
            {
                string t = g.GetType().Name;
                int idx; idxs.TryGetValue(t, out idx); idx++; idxs[t] = idx;
                string line = Line(g);
                if (totals[t] > 1)
                {
                    string disp = (g.name ?? "").Replace(" CasinoGame(Clone)", "").Replace("(Clone)", "").Trim();
                    Vector3 p = g.transform.position;
                    line = "〔" + t + " #" + idx + (disp.Length > 0 && disp != t ? "「" + disp + "」" : "") + " x=" + p.x.ToString("0.#") + " z=" + p.z.ToString("0.#") + "〕 " + line;
                }
                sb.AppendLine(line);
            }
            return sb.ToString().TrimEnd();
        }
    }

    // ---------------- Overlay ----------------

    public class OpenBookOverlay : MonoBehaviour
    {
        public static bool Visible = false; // legacy IMGUI overlay hidden by default; web UI is the main panel
        Rect winRect = new Rect(20, 620, 620, 300);
        GUIStyle titleStyle, bodyStyle, headStyle;
        Texture2D bg;
        float pollTimer = 0f;
        bool stylesReady = false;
        string hintsText = "";
        Vector2 scroll = Vector2.zero;
        public static bool ShowHints = true;

        void Update()
        {
            pollTimer += Time.unscaledDeltaTime;
            if (pollTimer > 0.25f)
            {
                pollTimer = 0f;
                try { PollCards(); } catch (Exception e) { OpenBookPlugin.Log("poll: " + e); }
                try { hintsText = Hints.Build(); } catch (Exception e) { OpenBookPlugin.Log("hints: " + e); }
                try { Book.Prune(); } catch (Exception) { }
                try { WebUi.Publish(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, hintsText); } catch (Exception we) { OpenBookPlugin.Log("WEBUI publish: " + we.Message); }
                try { if (WebUi.TakeExportRequest()) Exporter.Export(); } catch (Exception xe) { OpenBookPlugin.Log("export(web): " + xe.Message); }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame) Visible = !Visible;
            if (kb != null && kb.f7Key.wasPressedThisFrame) ShowHints = !ShowHints;
            if (kb != null && kb.f9Key.wasPressedThisFrame) { try { Exporter.Export(); } catch (Exception e) { OpenBookPlugin.Log("export: " + e); } }
        }


        void PollCards()
        {
            foreach (var bj in Object.FindObjectsOfType<Blackjack>()) UpdateBlackjack(bj);
            foreach (var pk in Object.FindObjectsOfType<Poker>()) UpdatePoker(pk);
            foreach (var bc in Object.FindObjectsOfType<Baccarat>()) UpdateBaccarat(bc);
        }

        void UpdateBlackjack(Blackjack bj)
        {
            if (!bj.isPlaying) { Book.Clear("bj@" + bj.GetInstanceID()); return; }
            try
            {
                var deck = R.GetRaw(bj, "deck") as IList;
                var player = Hooks.ToCards(R.GetRaw(bj, "playerHand"));
                var dealer = Hooks.ToCards(R.GetRaw(bj, "dealerHand"));
                int state = Convert.ToInt32(R.GetRaw(bj, "gameState"));
                int hidden = R.Get<int>(bj, "hiddenDealerCardIndex");
                bool split = R.Get<bool>(bj, "hasSplitThisRound");
                var sb = new StringBuilder();
                sb.AppendLine("状态=" + StateBj(state) + "  玩家手牌: " + Hooks.Cards(player) + " (" + Hooks.BjValue(player) + ")" + (split ? "  已分牌" : ""));
                string ds = "";
                for (int i = 0; i < dealer.Count; i++) ds += (i == hidden ? "[暗] " : dealer[i].GetDisplayString() + " ");
                sb.AppendLine("庄家: " + ds + (hidden >= 0 ? "(明牌 " + Hooks.BjValue(dealer.Where((c, i) => i != hidden).ToList()) + ")" : "(" + Hooks.BjValue(dealer) + ")"));
                var next = new List<string>();
                int idx = 0;
                while (deck != null && idx < deck.Count && idx < 8) { next.Add(((CardData)deck[idx]).GetDisplayString()); idx++; }
                sb.AppendLine("牌堆前8张: " + string.Join(" ", next.ToArray()) + "   余" + (deck != null ? deck.Count : 0) + "张");
                if (state == 1 && hidden >= 0)
                {
                    var d = new List<CardData>(dealer);
                    int di = 0;
                    while (Hooks.BjValue(d) < 17 && deck != null && di < deck.Count) d.Add((CardData)deck[di++]);
                    int dv = Hooks.BjValue(d);
                    int pv = Hooks.BjValue(player);
                    string res = dv > 21 ? "庄家爆牌 -> 你赢" : (pv > 21 ? "你爆牌" : (pv > dv ? "你赢" : (pv == dv ? "平局" : "你输")));
                    sb.AppendLine("若现在停牌: 庄家最终 " + dv + " (补" + di + "张)  => " + res);
                }
                if ((state == 0 || state == 1) && Hooks.BjValue(player) < 21)
                {
                    var bjNext = Hooks.NextCardList(bj, 1);
                    if (bjNext.Count > 0) sb.AppendLine("预测下一张要到的牌(牌堆顶): " + bjNext[0].GetDisplayString());
                    if (state == 0 && bjNext.Count > 0)
                    {
                        int p1 = Hooks.BjValue(player), p2 = p1 + bjNext[0].GetBlackjackValue();
                        if (p1 <= 11 && bjNext[0].Rank == Rank.Ace) p2 = p1 + 11;
                        sb.AppendLine("预测首两张: 你起手 " + p1 + " + " + bjNext[0].GetDisplayString() + " ≈ " + Math.Min(21, p2) + " 点" + (p2 == 21 ? " (Blackjack!)" : ""));
                    }
                }
                Book.Set("bj@" + bj.GetInstanceID(), "Blackjack", sb.ToString().TrimEnd(), () => bj.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("bj poll: " + e); }
        }
        static string StateBj(int s) { switch (s) { case 0: return "等待下注"; case 1: return "玩家回合"; case 2: return "庄家回合"; default: return "结算"; } }

        void UpdatePoker(Poker pk)
        {
            if (!pk.isPlaying) { Book.Clear("pk@" + pk.GetInstanceID()); return; }
            try
            {
                var deck = R.GetRaw(pk, "deck") as IList;
                var hand = Hooks.ToCards(R.GetRaw(pk, "playerHand"));
                int state = Convert.ToInt32(R.GetRaw(pk, "gameState"));
                var sb = new StringBuilder();
                sb.AppendLine("状态=" + StatePk(state) + "  手牌: " + Hooks.Cards(hand));
                if (hand.Count == 5 && deck != null && deck.Count >= 5)
                {
                    int bestMask = 0, bestRank = -1;
                    string bestDesc = "";
                    for (int mask = 0; mask < 32; mask++)
                    {
                        var kept = new List<CardData>();
                        for (int i = 0; i < 5; i++) if ((mask & (1 << i)) != 0) kept.Add(hand[i]);
                        int need = 5 - kept.Count;
                        var full = new List<CardData>(kept);
                        for (int i = 0; i < need; i++) full.Add((CardData)deck[i]);
                        int r = Hooks.PokerRank(full);
                        int mult = Hooks.PokerMult(r);
                        if (mult > bestRank)  // actually want max mult, rank order consistent
                        {
                            bestRank = mult;
                            bestMask = mask;
                            bestDesc = Hooks.Cards(kept) + "  (换 " + need + " 张: " + string.Join(" ", Enumerable.Range(0, need).Select(i => ((CardData)deck[i]).GetDisplayString()).ToArray()) + ") -> " + Hooks.PokerName(r) + " " + Hooks.Cards(full) + " x" + mult;
                        }
                    }
                    sb.AppendLine("最优换牌: " + bestDesc);
                    sb.AppendLine("手牌×EV: " + (bestRank * Hooks.EV(pk)).ToString("0.00") + "x");
                    sb.AppendLine("牌堆前5张: " + string.Join(" ", Enumerable.Range(0, 5).Select(i => ((CardData)deck[i]).GetDisplayString()).ToArray()));
                    sb.AppendLine("结果: " + (bestRank > 0 ? ("赢 " + (bestRank * Hooks.EV(pk)).ToString("0.00") + "x") : "无对 -> 输"));
                }
                Book.Set("pk@" + pk.GetInstanceID(), "Poker 扑克", sb.ToString().TrimEnd(), () => pk.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("pk poll: " + e); }
        }
        static string StatePk(int s) { switch (s) { case 0: return "等待下注"; case 1: return "发牌中"; case 2: return "选择保留"; case 3: return "换牌中"; default: return "结算"; } }

        void UpdateBaccarat(Baccarat bc)
        {
            if (!bc.isPlaying) { Book.Clear("bc@" + bc.GetInstanceID()); return; }
            try
            {
                var deck = R.GetRaw(bc, "deck") as IList;
                var player = Hooks.ToCards(R.GetRaw(bc, "playerHand"));
                var dealer = Hooks.ToCards(R.GetRaw(bc, "dealerHand"));
                var sb = new StringBuilder();
                var p = new List<CardData>(player); var d = new List<CardData>(dealer);
                int di = 0;
                while (deck != null && (p.Count < 2 || d.Count < 2) && di < deck.Count)
                {
                    bool nextIsPlayer = p.Count == d.Count;
                    if (nextIsPlayer && p.Count < 2) p.Add((CardData)deck[di++]);
                    else if (!nextIsPlayer && d.Count < 2) d.Add((CardData)deck[di++]);
                    else if (p.Count < 2) p.Add((CardData)deck[di++]);
                    else d.Add((CardData)deck[di++]);
                }
                if (p.Count < 2 || d.Count < 2) { Book.Set("bc@" + bc.GetInstanceID(), "Baccarat 百家乐", "发牌中...", () => bc.isPlaying); return; }
                int pv = p.Sum(c => c.GetBaccaratValue()) % 10;
                int dv = d.Sum(c => c.GetBaccaratValue()) % 10;
                string res2 = pv > dv ? "Player" : (dv > pv ? "Banker" : "Tie");
                sb.AppendLine("闲: " + Hooks.Cards(p) + " = " + pv + "   庄: " + Hooks.Cards(d) + " = " + dv);
                sb.AppendLine("=> 结果: " + res2 + "   (你的押注 " + R.S(R.GetRaw(bc, "currentBetType")) + ")");
                Book.Set("bc@" + bc.GetInstanceID(), "Baccarat 百家乐", sb.ToString().TrimEnd(), () => bc.isPlaying);
            }
            catch (Exception e) { OpenBookPlugin.Log("bc poll: " + e); }
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun" }, 15);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, font = font, wordWrap = true, richText = false };
            titleStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, font = font, wordWrap = true, richText = false };
            bodyStyle.normal.textColor = new Color(0.9f, 0.95f, 1f);
            headStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, font = font };
            headStyle.normal.textColor = new Color(0.6f, 1f, 0.7f);
            bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.12f, 0.88f));
            bg.Apply();
        }

        void OnGUI()
        {
            if (!Visible) return;
            EnsureStyles();
            try { Book.Prune(); } catch (Exception) { }
            float Measure(string t) { return bodyStyle.CalcHeight(new GUIContent(t), 560f) * 1.25f + 16f; }
            float h = 44f;
            string hintBody = (ShowHints && hintsText.Length > 0) ? hintsText : "";
            if (hintBody.Length > 0) h += 28f + Measure(hintBody);
            foreach (var e in Book.Entries) { h += 28f + Measure(e.Body); }
            h = Mathf.Min(h, Screen.height - 40);
            winRect.x = Mathf.Min(winRect.x, Screen.width - 640f);
            winRect.width = 620f;
            winRect.height = h;
            winRect.y = Mathf.Clamp(Mathf.Min(winRect.y, Screen.height - 40f), 0f, Mathf.Max(0f, Screen.height - h));
            GUI.DrawTexture(new Rect(winRect.x, winRect.y, winRect.width, winRect.height), bg);
            GUILayout.BeginArea(new Rect(winRect.x + 10, winRect.y + 6, winRect.width - 20, winRect.height - 12));
            GUILayout.Label("OpenBook 开卷考  (F8 开关 / F7 下注指南 / F9 导出配置)", headStyle);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (hintBody.Length > 0)
            {
                GUILayout.Label("【下注指南】", titleStyle);
                GUILayout.Label(hintBody, bodyStyle);
            }
            foreach (var e in Book.Entries)
            {
                GUILayout.Label("【" + e.Title + "】", titleStyle);
                GUILayout.Label(e.Body, bodyStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }

    public static class Exporter
    {
        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", ""); }
        public static void Export()
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"exportedAt\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\",");
            sb.AppendLine("  \"machines\": [");
            var bases = Object.FindObjectsOfType<GameBase>();
            for (int i = 0; i < bases.Length; i++)
            {
                var g = bases[i];
                var parts = new List<string>();
                parts.Add("\"type\": \"" + Esc(g.GetType().Name) + "\"");
                parts.Add("\"name\": \"" + Esc(g.name) + "\"");
                parts.Add("\"gameType\": \"" + g.GameType + "\"");
                parts.Add("\"pos\": [" + g.transform.position.x.ToString("0.00") + "," + g.transform.position.y.ToString("0.00") + "," + g.transform.position.z.ToString("0.00") + "]");
                parts.Add("\"gameTurn\": " + R.Get<int>(g, "gameTurn"));
                parts.Add("\"casinoLevel\": " + g.casinoLevel);
                parts.Add("\"estimatedValue\": " + Hooks.EV(g).ToString("0.###"));
                try { AddExtras(g, parts); } catch (Exception e) { parts.Add("\"err\": \"" + Esc(e.Message) + "\""); }
                sb.Append("    {" + string.Join(", ", parts.ToArray()) + "}" + (i < bases.Length - 1 ? "," : "") + "\n");
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            string dir = System.IO.Path.Combine(Paths.ConfigPath ?? ".", "openbook");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, "prefab_params.json");
            System.IO.File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            OpenBookPlugin.Log("Exported prefab params to " + path);
            Book.Set("export", "导出", "已导出 " + bases.Length + " 台机器参数 -> " + path, null);
        }
        static void AddExtras(GameBase g, List<string> parts)
        {
            if (g is Blackjack) parts.Add("\"numberOfDecks\": " + R.Get<int>(g, "numberOfDecks") + ", \"deckCount\": " + ((IList)R.GetRaw(g, "deck")).Count);
            else if (g is Poker) parts.Add("\"numberOfDecks\": " + R.Get<int>(g, "numberOfDecks") + ", \"deckCount\": " + ((IList)R.GetRaw(g, "deck")).Count);
            else if (g is Baccarat) parts.Add("\"numberOfDecks\": " + R.Get<int>(g, "numberOfDecks") + ", \"deckCount\": " + ((IList)R.GetRaw(g, "deck")).Count);
            else if (g is CrossyRoad)
            {
                var mult = R.GetRaw(g, "stepMultipliers") as double[];
                parts.Add("\"maxSteps\": " + R.Get<int>(g, "maxSteps") + ", \"stepTweenDuration\": " + R.Get<float>(g, "stepTweenDuration"));
                parts.Add("\"stepMultipliers\": [" + (mult == null ? "" : string.Join(", ", mult.Select(x => x.ToString("0.####")).ToArray())) + "]");
            }
            else if (g is Crash) parts.Add("\"instantCrashChance\": " + R.Get<float>(g, "instantCrashChance") + ", \"maxPoint\": " + R.Get<float>(g, "maxPoint") + ", \"raiseSpeed\": " + R.Get<float>(g, "raiseSpeed"));
            else if (g is Minesweeper) parts.Add("\"minMines\": " + R.Get<int>(g, "minMines") + ", \"maxMines\": " + R.Get<int>(g, "maxMines") + ", \"currentMineCount\": " + R.Get<int>(g, "_currentMineCount") + ", \"tileCount\": " + ((IList)R.GetRaw(g, "tiles")).Count);
            else if (g is DragonTower) parts.Add("\"floorCount\": " + ((IList)R.GetRaw(g, "floors")).Count);
            else if (g is Keno) parts.Add("\"diamondCount\": " + R.Get<int>(g, "diamondCount") + ", \"maxSelectionCount\": " + R.Get<int>(g, "maxSelectionCount") + ", \"riskRewardRatio\": " + R.Get<float>(g, "riskRewardRatio"));
            else if (g is Slots)
            {
                var reels = R.GetRaw(g, "reels") as IList;
                var pats = R.GetRaw(g, "patterns") as IList;
                parts.Add("\"spinDuration\": " + R.Get<float>(g, "spinDuration") + ", \"spinCount\": " + R.Get<int>(g, "spinCount") + ", \"delayBetweenReels\": " + R.Get<float>(g, "delayBetweenReels"));
                var sb = new StringBuilder("[");
                if (reels != null)
                {
                    for (int i = 0; i < reels.Count; i++)
                    {
                        var r = reels[i];
                        int ns = ((Array)R.GetRaw(r, "symbols")).Length;
                        int na = ((Array)R.GetRaw(r, "atlas")).Length;
                        sb.Append("{\"symbols\": " + ns + ", \"atlas\": " + na + "}" + (i < reels.Count - 1 ? ", " : ""));
                    }
                }
                sb.Append("]");
                parts.Add("\"reels\": " + sb);
                var ps = new StringBuilder("[");
                if (pats != null)
                {
                    for (int i = 0; i < pats.Count; i++)
                    {
                        var p = pats[i];
                        float pm = R.Get<float>(p, "multiplier");
                        object grid = R.GetRaw(p, "grid");
                        bool[] vals = grid != null ? R.GetRaw(grid, "values") as bool[] : null;
                        ps.Append("{\"name\": \"" + Esc(((Object)p).name) + "\", \"multiplier\": " + pm.ToString("0.###") + ", \"grid\": [" + (vals == null ? "" : string.Join(",", vals.Select(v => v ? "1" : "0").ToArray())) + "]}" + (i < pats.Count - 1 ? ", " : ""));
                    }
                }
                ps.Append("]");
                parts.Add("\"patterns\": " + ps);
            }
            else if (g is MoneyWheel) parts.Add("\"bettingOption\": \"" + Esc(R.S(R.GetRaw(g, "_currentBettingOption"))) + "\"");
            else if (g is Craps) parts.Add("\"maxPointPhaseThrows\": " + R.Get<int>(g, "maxPointPhaseThrows"));
            else if (g is Plinko)
            {
                var sm = R.GetRaw(g, "slotMultipliers") as double[];
                parts.Add("\"slotMultipliers\": [" + (sm == null ? "" : string.Join(", ", sm.Select(x => x.ToString("0.###")).ToArray())) + "]");
            }
            else if (g is DuckRace) parts.Add("\"duckCount\": " + ((IList)R.GetRaw(g, "ducks")).Count);
            else if (g is Roulette || g is WheelOfFortune || g is MoneyWheel)
            {
                var w = R.GetRaw(g, "wheel") as Component;
                if (w != null)
                {
                    var rs = R.GetRaw(w, "_results") as Array;
                    if (rs == null)
                    {
                        Transform rp = R.GetRaw(w, "resultsParent") as Transform;
                        if (rp != null) rs = rp.GetComponentsInChildren<WheelResult>();
                    }
                    if (rs != null)
                    {
                        var list = new List<string>();
                        foreach (var o in rs) { var wr = o as WheelResult; if (wr != null) list.Add("\"" + Esc(wr.result) + "\""); }
                        parts.Add("\"wheelResults\": [" + string.Join(", ", list.ToArray()) + "]");
                    }
                }
            }
        }
    }

    // ---------------- Local web UI (replaces the blurry IMGUI overlay) ----------------
    public static class WebUi
    {
        static System.Net.Sockets.TcpListener listener;
        static System.Threading.Thread acceptThread;
        static volatile bool running = false;
        static volatile string snapshot = "{\"ready\":false,\"scene\":\"\",\"hints\":\"\",\"entries\":[],\"seq\":0,\"time\":\"--:--:--\"}";
        static long seq = 0;
        static int exportRequested = 0;
        public static string Url = "";
        public static string HtmlPath = "";

        static string Esc(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 32) sb.Append(' '); else sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static void Start()
        {
            if (running) return;
            try
            {
                HtmlPath = System.IO.Path.Combine(Paths.ConfigPath ?? ".", "openbook", "index.html");
                for (int port = 18765; port < 18775; port++)
                {
                    try
                    {
                        var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
                        l.Start();
                        listener = l; Url = "http://127.0.0.1:" + port + "/"; break;
                    }
                    catch { }
                }
                if (listener == null) { OpenBookPlugin.Log("WEBUI failed: no free port in 18765-18774"); return; }
                running = true;
                acceptThread = new System.Threading.Thread(AcceptLoop) { IsBackground = true, Name = "OpenBookWeb" };
                acceptThread.Start();
                OpenBookPlugin.Log("WEBUI listening at " + Url + " page=" + (System.IO.File.Exists(HtmlPath) ? "file" : "inline"));
            }
            catch (Exception e) { OpenBookPlugin.Log("WEBUI start err " + e); }
        }

        public static void Stop()
        {
            running = false;
            try { if (listener != null) listener.Stop(); } catch { }
        }

        static void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    var client = listener.AcceptTcpClient();
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate(object st) { Handle(st); }, client);
                }
                catch (Exception) { if (!running) return; try { System.Threading.Thread.Sleep(50); } catch { } }
            }
        }

        static void Handle(object state)
        {
            var client = (System.Net.Sockets.TcpClient)state;
            try
            {
                client.ReceiveTimeout = 2000; client.SendTimeout = 3000;
                var stream = client.GetStream();
                stream.ReadTimeout = 2000;
                var buf = new byte[8192]; int len = 0; bool done = false;
                while (len < buf.Length && !done)
                {
                    int n = stream.Read(buf, len, buf.Length - len);
                    if (n <= 0) break;
                    len += n;
                    for (int i = Math.Max(0, len - n - 3); i <= len - 4; i++)
                        if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10) { done = true; break; }
                }
                string head = Encoding.ASCII.GetString(buf, 0, len);
                int eol = head.IndexOf("\r\n"); string first = eol > 0 ? head.Substring(0, eol) : head;
                var parts = first.Split(' ');
                string method = parts.Length > 0 ? parts[0] : "GET";
                string path = parts.Length > 1 ? parts[1] : "/";
                int qm = path.IndexOf('?'); if (qm >= 0) path = path.Substring(0, qm);

                if (method == "POST" && path == "/api/export")
                {
                    System.Threading.Interlocked.Exchange(ref exportRequested, 1);
                    Send(stream, 200, "OK", "application/json; charset=utf-8", "{\"ok\":true}");
                    return;
                }
                if (path == "/api/state")
                {
                    Send(stream, 200, "OK", "application/json; charset=utf-8", snapshot);
                    return;
                }
                if (path == "/" || path == "/index.html")
                {
                    string html = null;
                    try { if (System.IO.File.Exists(HtmlPath)) html = System.IO.File.ReadAllText(HtmlPath, Encoding.UTF8); } catch { }
                    if (html == null) html = "<!doctype html><meta charset=utf-8><title>OpenBook</title><body style='background:#0b1020;color:#e5edff;font:18px Microsoft YaHei;padding:40px'><h1>OpenBook 开卷考 · 网页版</h1><p>界面文件缺失：请把 index.html 放到 <code>" + Esc(HtmlPath) + "</code></p><pre id=s></pre><script>setInterval(async()=>{try{s.textContent=JSON.stringify(await (await fetch('/api/state')).json(),null,2)}catch(e){s.textContent='未连接'}},800)</script>";
                    Send(stream, 200, "OK", "text/html; charset=utf-8", html);
                    return;
                }
                if (path == "/favicon.ico") { Send(stream, 204, "No Content", "text/plain", ""); return; }
                Send(stream, 404, "Not Found", "text/plain; charset=utf-8", "not found");
            }
            catch (Exception) { }
            finally { try { client.Close(); } catch { } }
        }

        static void Send(System.Net.Sockets.NetworkStream stream, int code, string reason, string type, string body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
            string h = "HTTP/1.1 " + code + " " + reason + "\r\nContent-Type: " + type + "\r\nContent-Length: " + bytes.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(h);
            stream.Write(hb, 0, hb.Length);
            if (bytes.Length > 0) stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        public static void Publish(string scene, string hints)
        {
            try
            {
                seq++;
                var sb = new StringBuilder();
                sb.Append("{\"seq\":").Append(seq).Append(",\"ready\":").Append(scene == "CasinoScene" ? "true" : "false");
                sb.Append(",\"scene\":\"").Append(Esc(scene)).Append("\",\"time\":\"").Append(DateTime.Now.ToString("HH:mm:ss")).Append("\",\"hints\":\"").Append(Esc(hints ?? "")).Append("\",\"entries\":[");
                bool first = true;
                for (int i = 0; i < Book.Entries.Count; i++)
                {
                    var e = Book.Entries[i]; if (e == null) continue;
                    if (!first) sb.Append(","); first = false;
                    sb.Append("{\"key\":\"").Append(Esc(e.Key ?? "")).Append("\",\"title\":\"").Append(Esc(e.Title ?? "")).Append("\",\"body\":\"").Append(Esc(e.Body ?? "")).Append("\"}");
                }
                sb.Append("]}");
                snapshot = sb.ToString();
            }
            catch (Exception e) { OpenBookPlugin.Log("WEBUI publish err " + e.Message); }
        }

        public static bool TakeExportRequest()
        {
            return System.Threading.Interlocked.Exchange(ref exportRequested, 0) == 1;
        }
    }

    [BepInPlugin("com.openbook.gwyf", "OpenBook", "1.0.0")]
    public class OpenBookPlugin : BaseUnityPlugin
    {
        public static OpenBookPlugin Instance;
        public static ManualLogSource L;
        public static void Log(string s) { if (L != null) L.LogInfo(s); }
        void Awake()
        {
            Instance = this; L = Logger;
            Logger.LogInfo("OpenBook 开卷考 loading...");
            var h = new Harmony("com.openbook.gwyf");
            int ok = 0, fail = 0;
            foreach (var t in typeof(OpenBookPlugin).Assembly.GetTypes())
            {
                if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { h.CreateClassProcessor(t).Patch(); ok++; }
                catch (Exception e) { fail++; Logger.LogError("patch " + t.Name + " failed: " + e); }
            }
            Logger.LogInfo("OpenBook patches applied: " + ok + " ok, " + fail + " failed");
            WebUi.Start();
            var go = new GameObject("OpenBookOverlay");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<OpenBookOverlay>();
        }
    }
}
