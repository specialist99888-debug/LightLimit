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
        double lastPulse = -100, autosave; GameState pendingResume;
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
            State = n; pendingResume = null; Ready = true; Changed?.Invoke(); return true;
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
            if (!string.IsNullOrEmpty(State.activeProject) && utc >= State.projectEndUtc)
            {
                double before = Math.Max(0, Math.Min(seconds, State.projectEndUtc - (utc - seconds)));
                Economy.Credit(State, Economy.Passive(State) * before);
                Offline.Complete(State);
                Economy.Credit(State, Economy.Passive(State) * (seconds - before));
                Save((long)utc); Changed?.Invoke();
            }
            else Economy.Credit(State, Economy.Passive(State) * seconds);
            if (State.form == Balance.forms.Length - 1) State.charge = Math.Min(Balance.chargeMax, State.charge + seconds * Balance.chargePerSecond);
            autosave += seconds;
            if (autosave >= Balance.autosaveSeconds) { autosave = 0; Save((long)utc); }
        }
        public bool Pulse(double monotonic)
        {
            if (!Ready || monotonic - lastPulse + 1e-8 < 1 / Balance.maxPulsesPerSecond) return false;
            lastPulse = monotonic;
            double amount = Economy.Tap(State); Economy.Credit(State, amount);
            if (State.form == Balance.forms.Length - 1) State.charge = Math.Min(Balance.chargeMax, State.charge + Balance.chargePerTap);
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
        public bool Discharge(long utc)
        {
            if (!Command(s => { if (s.form != Balance.forms.Length - 1 || s.charge < Balance.chargeMax) return false;
                Economy.Credit(s, Economy.Passive(s) * Balance.dischargeSeconds); s.charge = 0; return true; }, utc)) return false;
            Discharged?.Invoke(); return true;
        }
        public bool Imprint(int expectedImprints, long utc)
        {
            if (!Ready) return false;
            var n = Evolution.Imprint(State.Copy(), expectedImprints, utc);
            if (n == null || !Persist(n, utc)) return false;
            State = n; lastPulse = -100; Changed?.Invoke(); Evolved?.Invoke(0); return true;
        }
    }
}
