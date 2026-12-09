using System;

namespace LightLimit
{
    public enum BuyMode { One, Ten, Max }
    public readonly struct PurchaseQuote
    {
        public readonly int count; public readonly double price, gain; public readonly string reason;
        public bool allowed => count > 0 && string.IsNullOrEmpty(reason);
        public PurchaseQuote(int count, double price, double gain, string reason) { this.count = count; this.price = price; this.gain = gain; this.reason = reason; }
    }
    public sealed class Economy
    {
        public readonly BalanceConfig B;
        public Economy(BalanceConfig b) { B = b; }
        public double Permanent(GameState s) => 1 + B.imprintBonus * s.imprints;
        int ReachedMilestones(int level)
        {
            int index = Array.BinarySearch(B.milestoneLevels, level);
            return index >= 0 ? index + 1 : ~index;
        }
        public double Milestone(int level)
        {
            int count = ReachedMilestones(level);
            return count == 0 ? 1 : B.milestoneFactors[count - 1];
        }
        public int NextMilestone(int level)
        {
            int count = ReachedMilestones(level);
            return count < B.milestoneLevels.Length ? B.milestoneLevels[count] : 0;
        }
        public double DischargeYield(GameState s) => Passive(s) * B.dischargeSeconds * (s.discoveries >= 6 ? 1.25 : 1);
        double ProjectFactor(GameState s, bool tap)
        {
            double f = 1;
            foreach (var p in B.projects) if (s.completedProjects.Contains(p.id)) f *= tap ? p.tapMultiplier : p.passiveMultiplier;
            return f;
        }
        public double CategoryFactor(GameState s, bool tap) => B.forms[s.form].multiplier * Permanent(s) * ProjectFactor(s, tap) *
            (s.form >= 3 ? (tap ? B.channelTap[s.channel] : B.channelPassive[s.channel]) : 1) *
            (!tap && s.solar == 3 ? 1 + B.solarBonus : 1) *
            (tap && s.HasWorld(0) ? 1.15 : 1) * (!tap && s.HasWorld(1) ? 1.08 : 1) *
            (!tap && s.HasWorld(5) ? 1.25 : 1) * (!tap && s.discoveries >= 7 ? 1.10 : 1);
        public double GeneratorIncome(GameState s, GeneratorDefinition g, int level = -1, int? orbit = null)
        {
            if (level < 0) level = s.Level(g.id);
            return g.rate * level * Milestone(level) * (g.id == "drone" && (orbit ?? s.orbit) == 0 ? B.nearDroneBonus : 1) * CategoryFactor(s, false);
        }
        public double Passive(GameState s)
        {
            double rate = s.habitat == 3 ? B.habitatIncome : 0;
            foreach (var g in B.generators) rate += GeneratorIncome(s, g);
            return rate;
        }
        public double Tap(GameState s, int? orbit = null) => (B.baseTap + B.amplifierTap * s.amplifier) * CategoryFactor(s, true) * (s.form >= 1 && (orbit ?? s.orbit) == 1 ? B.outerTapBonus : 1);
        public double LevelPrice(string id, int level)
        {
            var g = Array.Find(B.generators, x => x.id == id);
            return Math.Ceiling(g == null ? B.amplifierPrice * Math.Pow(B.amplifierGrowth, level) : g.firstPrice * Math.Pow(B.generatorGrowth, level));
        }
        public PurchaseQuote Quote(GameState s, string id, BuyMode mode)
        {
            bool amp = id == "amplifier";
            var g = Array.Find(B.generators, x => x.id == id);
            if (!amp && g == null) return new PurchaseQuote(0, 0, 0, "unknown");
            int level = amp ? s.amplifier : s.Level(id), cap = amp ? B.amplifierCap : B.generatorCap;
            if (!amp && s.form < g.unlockForm) return new PurchaseQuote(0, 0, 0, "locked");
            if (level == cap) return new PurchaseQuote(0, 0, 0, "cap");
            int requested = mode == BuyMode.One ? 1 : mode == BuyMode.Ten ? 10 : cap - level;
            if (level + requested > cap) return new PurchaseQuote(0, 0, 0, "cap.batch");
            int count = 0; double price = 0;
            while (count < requested)
            {
                double next = LevelPrice(id, level + count);
                if (mode == BuyMode.Max && price + next > s.wallet) break;
                price += next; count++;
            }
            if (count == 0) return new PurchaseQuote(0, LevelPrice(id, level), 0, "funds");
            double gain = amp ? B.amplifierTap * count * CategoryFactor(s, true) * (s.form >= 1 && s.orbit == 1 ? B.outerTapBonus : 1) : GeneratorIncome(s, g, level + count) - GeneratorIncome(s, g, level);
            return new PurchaseQuote(count, price, gain, price > s.wallet ? "funds" : "");
        }
        public bool Buy(GameState s, string id, BuyMode mode)
        {
            var q = Quote(s, id, mode); if (!q.allowed) return false;
            s.wallet -= q.price;
            if (id == "amplifier") s.amplifier += q.count; else s.generators.Find(x => x.id == id).level += q.count;
            return true;
        }
        public static void Credit(GameState s, double amount)
        {
            if (!StateValidation.Finite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            s.wallet += amount; s.earned += amount;
        }
        public IncomeSnapshot Snapshot(GameState s)
        {
            double rate = Passive(s), after = rate;
            var p = Array.Find(B.projects, x => x.id == s.activeProject);
            if (p != null)
            {
                double habitat = s.habitat == 3 ? B.habitatIncome : 0;
                after = habitat + (rate - habitat) * p.passiveMultiplier;
            }
            return new IncomeSnapshot { balanceRevision = B.revision, passive = rate, afterProject = after };
        }
    }
    public sealed class Evolution
    {
        readonly BalanceConfig b;
        public Evolution(BalanceConfig b) { this.b = b; }
        public bool CanEvolve(GameState s) => s.form + 1 < b.forms.Length && s.WorldCount >= b.requiredWorlds[s.form+1] &&
            s.earned >= b.forms[s.form + 1].earnedRequired && s.wallet >= b.forms[s.form + 1].price;
        public bool Evolve(GameState s, int expectedForm, long utc)
        {
            if (s.form != expectedForm || !CanEvolve(s)) return false;
            s.form++; s.wallet -= b.forms[s.form].price;
            s.journal.Add(new JournalEntry { id = b.forms[s.form].id, cycle = s.imprints, utc = utc });
            return true;
        }
        public bool CanImprint(GameState s) => s.form >= 4 && s.earned >= b.imprintRequired;
        public GameState Imprint(GameState s, int expectedImprints, long utc)
        {
            if (s.imprints != expectedImprints || !CanImprint(s)) return null;
            var n = GameState.Fresh(b, Math.Max(utc, s.lastUtc));
            n.imprints = s.imprints + 1; n.settings = s.settings; n.journal = s.journal;
            n.tunedSeries = s.tunedSeries; n.habitat = s.habitat; n.solar = s.solar; n.dock = s.dock;
            n.discoveries = s.discoveries; n.surveyArrivalUtc = s.surveyArrivalUtc;
            n.worldMask=s.worldMask; n.autoOrbit=s.autoOrbit; n.autoDischarge=s.autoDischarge; n.autoInvest=s.autoInvest;
            n.journal.Add(new JournalEntry { id = "imprint", cycle = n.imprints, utc = utc });
            n.journal.Add(new JournalEntry { id = b.forms[0].id, cycle = n.imprints, utc = utc });
            return n;
        }
    }
}
