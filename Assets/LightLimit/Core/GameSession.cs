using System;

namespace LightLimit
{
    // The only authority for state mutations. Durable commands operate on a copy;
    // the UI only receives the new state after the disk transaction succeeds.
    public sealed class GameSession
    {
        public GameState State { get; private set; }
        public Economy Economy { get; }
        public Evolution Evolution { get; }
        public BalanceConfig Balance { get; }
        readonly SaveStore store;
        public event Action Changed;
        public event Action<string> Failed;
        public event Action<double> Pulsed;
        public event Action<int> Evolved;
        public event Action Discharged;
        public event Action<string> Built;
        double lastPulse = -100, autosave, investmentClock; GameState pendingResume;
        public const int BurstPulses = 8;
        public const double BurstDuration = 12, RecoveryDuration = 18;
        public int ResonatorRank => State.tunedSeries>=120?3:State.tunedSeries>=30?2:State.tunedSeries>=5?1:0;
        public int NextTuning => ResonatorRank==0?5:ResonatorRank==1?30:120;
        public double BurstSeconds => BurstDuration+(ResonatorRank==3?4:ResonatorRank);
        public int Streak { get; private set; }
        public double BurstLeft { get; private set; }
        public double RecoveryLeft { get; private set; }
        public double CurrentIncome => Economy.Passive(State) * (BurstLeft > 0 ? 2 : 1);
        public void EndPulseSeries()
        {
            Streak=0;BurstLeft=0;RecoveryLeft=0;lastPulse=-100;
        }
        public bool Ready { get; private set; }
        public GameSession(BalanceConfig b, SaveStore store)
        { Balance = b; this.store = store; Economy = new Economy(b); Evolution = new Evolution(b); }
        public LoadKind Load(long utc)
        {
            var kind = store.Load(out var state);
            State = state ?? GameState.Fresh(Balance, utc);
            Ready = kind == LoadKind.Primary || kind == LoadKind.Fresh;
            return kind;
        }
        public bool AcceptRecovery(long utc)
        {
            // Restore the verified snapshot verbatim; Resume consumes its saved
            // formula before creating a snapshot for the current balance revision.
            var n = State.Copy();
            if (!store.Write(n)) { Ready = false; Failed?.Invoke(store.LastError); return false; }
            State = n; Ready = true; return true;
        }
        public bool RetrySave(long utc)
        {
            if (pendingResume == null) return Ready ? Save(utc) : AcceptRecovery(utc);
            if (!Persist(pendingResume, utc)) return false;
            State = pendingResume; pendingResume = null; Ready = true; Changed?.Invoke(); return true;
        }
        public bool ResetProfile(long utc)
        {
            var n = GameState.Fresh(Balance, utc);
            if (!Persist(n, utc)) return false;
            EndPulseSeries(); State = n; pendingResume = null; Ready = true; Changed?.Invoke(); return true;
        }
        bool Persist(GameState n, long utc)
        {
            n.lastUtc = Math.Max(n.lastUtc, utc); n.snapshot = Economy.Snapshot(n);
            if (store.Write(n)) return true;
            Failed?.Invoke(store.LastError); return false;
        }
        public bool Save(long utc)
        {
            if (!Ready) return false;
            var n = State.Copy();
            if (!Persist(n, utc)) { pendingResume = n; Ready = false; return false; }
            State = n; pendingResume = null; return true;
        }
        public bool Command(Func<GameState, bool> action, long utc)
        {
            if (!Ready) return false;
            var n = State.Copy();
            if (!action(n) || !Persist(n, utc)) return false;
            State = n; Changed?.Invoke(); return true;
        }
        public OfflineResult Resume(long utc)
        {
            if (!Ready) return default;
            var n = State.Copy(); var result = new Offline(Balance).Apply(n, utc);
            if (Persist(n, utc)) { State = n; Changed?.Invoke(); }
            else { pendingResume = n; Ready = false; } // Retry commits this exact award.
            return result;
        }
        public void Advance(double seconds, double utc)
        {
            if (!Ready || seconds <= 0 || !StateValidation.Finite(seconds)) return;
            double boosted=Math.Min(seconds,BurstLeft);
            BurstLeft=Math.Max(0,BurstLeft-seconds);
            RecoveryLeft=Math.Max(0,RecoveryLeft-(seconds-boosted));
            if (Streak > 0 && secondsSincePulse + seconds > .75) Streak=0;
            secondsSincePulse+=seconds;
            if (!string.IsNullOrEmpty(State.activeProject) && utc >= State.projectEndUtc)
            {
                double before = Math.Max(0, Math.Min(seconds, State.projectEndUtc - (utc - seconds)));
                Economy.Credit(State, Economy.Passive(State) * (before+Math.Min(before,boosted)));
                Offline.Complete(State);
                Economy.Credit(State, Economy.Passive(State) * (seconds-before+Math.Max(0,boosted-before)));
                Save((long)utc); Changed?.Invoke();
            }
            else Economy.Credit(State, Economy.Passive(State) * (seconds+boosted));
            if (State.form >= 4) State.charge = Math.Min(Balance.chargeMax, State.charge + seconds * Balance.chargePerSecond);
            if (Ready && State.autoOrbit && State.HasWorld(2) && State.Accretion >= 1)
                SettleWorld(State.seed-1,(long)utc);
            if (Ready && State.autoDischarge && State.HasWorld(3) && State.charge >= Balance.chargeMax)
                Discharge((long)utc);
            if (Ready && State.autoInvest && State.form>=7)
            {
                investmentClock+=seconds;
                if(investmentClock>=30){investmentClock=0;InvestSurplus((long)utc);}
            }
            autosave += seconds;
            if (autosave >= Balance.autosaveSeconds) { autosave = 0; Save((long)utc); }
        }
        double secondsSincePulse;
        public bool Pulse(double monotonic)
        {
            if (!Ready || monotonic - lastPulse + 1e-8 < 1 / Balance.maxPulsesPerSecond) return false;
            if (Economy.Passive(State)>0 && BurstLeft<=0 && RecoveryLeft<=0)
            {
                Streak=monotonic-lastPulse<=.75 ? Streak+1 : 1;
                if(Streak>=BurstPulses)
                {
                    Streak=0;State.tunedSeries=Math.Min(120,State.tunedSeries+1);
                    BurstLeft=BurstSeconds;RecoveryLeft=RecoveryDuration;
                }
            }
            secondsSincePulse=0;
            lastPulse = monotonic;
            double amount = Economy.Tap(State); Economy.Credit(State, amount);
            if (State.form >= 4) State.charge = Math.Min(Balance.chargeMax, State.charge + Balance.chargePerTap);
            Pulsed?.Invoke(amount); return true;
        }
        public bool Buy(string id, BuyMode mode, long utc)
        {
            if (!Command(s => Economy.Buy(s, id, mode), utc)) return false;
            Built?.Invoke(id); return true;
        }
        public bool Evolve(int expectedForm, long utc)
        {
            if (!Command(s => Evolution.Evolve(s, expectedForm, utc), utc)) return false;
            Evolved?.Invoke(State.form); return true;
        }
        public bool SetOrbit(int orbit, long utc) => Command(s => { if (s.form < 1 || orbit < 0 || orbit > 1 || s.orbit == orbit) return false; s.orbit = orbit; return true; }, utc);
        public bool SetChannel(int channel, long utc) => Command(s => { if (s.form < 3 || channel < 0 || channel > 2 || s.channel == channel) return false; s.channel = channel; return true; }, utc);
        public bool StartProject(string id, double utc) => Command(s =>
        {
            var p = Array.Find(Balance.projects, x => x.id == id);
            if (s.form < 2 || p == null || !string.IsNullOrEmpty(s.activeProject) || s.completedProjects.Contains(id) || s.wallet < p.price) return false;
            s.wallet -= p.price; s.activeProject = id; s.projectEndUtc = Math.Max(utc, s.lastUtc) + p.seconds; return true;
        }, (long)utc);
        public string ModuleRequirement(GameState state, int branch, int stage)
        {
            if (branch < 0 || branch >= 3 || stage < 0 || stage >= 3 || state.Modules(branch) != stage) return "ship.complete";
            if (branch > 0 && state.habitat < 3) return "ship.needHub";
            int index = branch * 3 + stage;
            if (state.imprints < Balance.moduleImprints[index]) return "ship.needImprints";
            if (state.form < Balance.moduleForms[index]) return "ship.needForm";
            return state.wallet < Balance.modulePrices[index] ? "ship.needMatter" : "";
        }
        public bool InstallModule(int branch, int expectedStage, long utc)
        {
            if (!Command(s =>
            {
                if (ModuleRequirement(s, branch, expectedStage) != "") return false;
                s.wallet -= Balance.modulePrices[branch * 3 + expectedStage];
                if (branch == 0) s.habitat++;
                else if (branch == 1) s.solar++;
                else s.dock++;
                return true;
            }, utc)) return false;
            Built?.Invoke("station");
            return true;
        }
        public bool SeedWorld(int index,long utc) => Command(s =>
        {
            if(index < 0 || index >= Balance.worlds.Length || s.seed != 0 || s.HasWorld(index)) return false;
            var world=Balance.worlds[index];
            if(s.form < world.form || s.wallet < world.seedPrice) return false;
            s.wallet -= world.seedPrice;
            s.seed=index+1; s.seedStart=s.earned; s.seedMass=world.mass;
            return true;
        },utc);
        public bool SettleWorld(int index,long utc)
        {
            if (!Command(s =>
            {
                if(index < 0 || s.seed != index+1 || s.Accretion < 1) return false;
                s.worldMask |= 1 << index;
                s.seed=0; s.seedMass=0; s.seedStart=0;
                return true;
            },utc)) return false;
            Built?.Invoke("world");
            return true;
        }
        public bool InvestSurplus(long utc)
        {
            if (!Ready || State.form<7 || !State.autoInvest) return false;
            double reserve=State.form+1<Balance.forms.Length?Balance.forms[State.form+1].price:0;
            double budget=(State.wallet-reserve)*.2;
            if (budget<=0) return false;
            string best=null;double bestYield=0;
            foreach(var g in Balance.generators)
            {
                var quote=Economy.Quote(State,g.id,BuyMode.One);
                if(!quote.allowed || quote.price>budget || quote.gain/quote.price<=bestYield)continue;
                best=g.id;bestYield=quote.gain/quote.price;
            }
            return best!=null && Buy(best,BuyMode.One,utc);
        }
        public bool DispatchSurvey(int route, long utc) => Command(s =>
        {
            if (s.dock != 3 || route != s.discoveries || route >= Balance.surveySeconds.Length || s.surveyArrivalUtc != 0) return false;
            s.surveyArrivalUtc = Math.Max(utc, s.lastUtc) + Balance.surveySeconds[route];
            return true;
        }, utc);
        public bool ReceiveSurvey(int route, long utc) => Command(s =>
        {
            if (route != s.discoveries || s.surveyArrivalUtc == 0 || Math.Max(utc, s.lastUtc) < s.surveyArrivalUtc) return false;
            s.discoveries++;
            s.surveyArrivalUtc = 0;
            return true;
        }, utc);
        public bool Discharge(long utc)
        {
            if (!Command(s => { if (s.form < 4 || s.charge < Balance.chargeMax) return false;
                Economy.Credit(s, Economy.DischargeYield(s)); s.charge = 0; return true; }, utc)) return false;
            Discharged?.Invoke(); return true;
        }
        public bool Imprint(int expectedImprints, long utc)
        {
            if (!Ready) return false;
            var n = Evolution.Imprint(State.Copy(), expectedImprints, utc);
            if (n == null || !Persist(n, utc)) return false;
            State = n; EndPulseSeries(); Changed?.Invoke(); Evolved?.Invoke(0); return true;
        }
    }
}
