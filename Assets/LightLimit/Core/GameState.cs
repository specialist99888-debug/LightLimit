using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightLimit
{
    [Serializable] public sealed class GeneratorProgress { public string id; public int level; }
    [Serializable] public sealed class PlayerSettings
    {
        public bool reducedEffects, vibration = true, holdInput;
        public float musicVolume = .35f, soundVolume = .65f;
    }
    [Serializable] public sealed class IncomeSnapshot
    {
        public string balanceRevision;
        public double passive, afterProject;
    }
    [Serializable] public sealed class JournalEntry
    {
        public string id; public int cycle; public long utc;
    }
    [Serializable] public sealed class GameState
    {
        public int version = 1, form, amplifier, imprints, orbit, channel = 1;
        public int habitat, solar, dock, discoveries, tunedSeries;
        public long surveyArrivalUtc;
        // A seed is one-based. Profiles written before worlds existed deserialize as an empty system.
        public int worldMask, seed;
        public double seedStart, seedMass;
        public bool autoOrbit, autoDischarge, autoInvest;
        public bool HasWorld(int index) => (worldMask & (1 << index)) != 0;
        public int WorldCount { get { int count=0; for(int bits=worldMask;bits>0;bits>>=1) count+=bits&1; return count; } }
        public double Accretion => seed == 0 ? 0 : Math.Min(1,Math.Max(0,(earned-seedStart)/seedMass));
        public int Modules(int branch) => branch == 0 ? habitat : branch == 1 ? solar : dock;
        public double wallet, earned, charge;
        public long lastUtc;
        public string activeProject = "";
        public double projectEndUtc;
        public List<string> completedProjects = new List<string>();
        public List<GeneratorProgress> generators = new List<GeneratorProgress>();
        public List<JournalEntry> journal = new List<JournalEntry>();
        public PlayerSettings settings = new PlayerSettings();
        public IncomeSnapshot snapshot = new IncomeSnapshot();
        public static GameState Fresh(BalanceConfig b, long utc)
        {
            var s = new GameState { lastUtc = utc };
            foreach (var g in b.generators) s.generators.Add(new GeneratorProgress { id = g.id });
            s.journal.Add(new JournalEntry { id = b.forms[0].id, utc = utc });
            return s;
        }
        public int Level(string id) { var g = generators.Find(x => x.id == id); return g == null ? 0 : g.level; }
        public GameState Copy() => JsonUtility.FromJson<GameState>(JsonUtility.ToJson(this));
    }
    public static class StateValidation
    {
        public static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        public static bool Valid(GameState s, BalanceConfig b)
        {
            if (s == null || s.version != 1 || s.form < 0 || s.form >= b.forms.Length ||
                s.tunedSeries < 0 || s.tunedSeries > 120 || s.amplifier < 0 || s.amplifier > b.amplifierCap || s.imprints < 0 || s.imprints > 1000000 ||
                s.orbit < 0 || s.orbit > 1 || s.channel < 0 || s.channel > 2 || s.lastUtc <= 0 ||
                s.worldMask < 0 || s.worldMask >= (1 << b.worlds.Length) || s.seed < 0 || s.seed > b.worlds.Length ||
                !Finite(s.seedStart) || !Finite(s.seedMass) || s.seedStart < 0 || s.seedMass < 0 ||
                (s.seed > 0 && (s.seedMass == 0 || s.seedStart > s.earned || s.HasWorld(s.seed-1))) ||
                s.habitat < 0 || s.habitat > 3 || s.solar < 0 || s.solar > 3 || s.dock < 0 || s.dock > 3 ||
                ((s.solar > 0 || s.dock > 0) && s.habitat != 3) ||
                s.discoveries < 0 || s.discoveries > b.surveySeconds.Length || s.surveyArrivalUtc < 0 ||
                ((s.surveyArrivalUtc > 0 || s.discoveries > 0) && s.dock != 3) ||
                (s.discoveries == b.surveySeconds.Length && s.surveyArrivalUtc > 0) ||
                !Finite(s.wallet) || !Finite(s.earned) || s.wallet < 0 || s.earned < s.wallet ||
                !Finite(s.charge) || s.charge < 0 || s.charge > b.chargeMax ||
                !Finite(s.projectEndUtc) || s.projectEndUtc < 0 || s.settings == null || s.snapshot == null ||
                !Finite(s.snapshot.passive) || !Finite(s.snapshot.afterProject) || s.snapshot.passive < 0 || s.snapshot.afterProject < 0 ||
                !Finite(s.settings.musicVolume) || !Finite(s.settings.soundVolume) || s.settings.musicVolume < 0 || s.settings.musicVolume > 1 ||
                s.settings.soundVolume < 0 || s.settings.soundVolume > 1 || s.generators == null ||
                s.generators.Count != b.generators.Length || s.completedProjects == null || s.journal == null || s.journal.Count > 10000) return false;
            var seen = new HashSet<string>();
            foreach (var p in s.generators)
                if (p == null || Array.Find(b.generators, x => x.id == p.id) == null || !seen.Add(p.id) || p.level < 0 || p.level > b.generatorCap) return false;
            seen.Clear();
            foreach (var p in s.completedProjects)
                if (Array.Find(b.projects, x => x.id == p) == null || !seen.Add(p)) return false;
            if (!string.IsNullOrEmpty(s.activeProject) && (Array.Find(b.projects, x => x.id == s.activeProject) == null || seen.Contains(s.activeProject) || s.projectEndUtc <= 0)) return false;
            foreach (var j in s.journal)
                if (j == null || j.utc <= 0 || j.cycle < 0 || (j.id != "imprint" && Array.Find(b.forms, x => x.id == j.id) == null)) return false;
            return true;
        }
    }
}
