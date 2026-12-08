using System;

namespace LightLimit
{
    public readonly struct OfflineResult
    {
        public readonly double elapsed, creditedSeconds, income; public readonly bool projectCompleted, clockBack;
        public OfflineResult(double elapsed, double seconds, double income, bool project, bool clockBack)
        { this.elapsed = elapsed; creditedSeconds = seconds; this.income = income; projectCompleted = project; this.clockBack = clockBack; }
    }
    public sealed class Offline
    {
        readonly BalanceConfig b;
        public Offline(BalanceConfig b) { this.b = b; }
        public OfflineResult Apply(GameState s, long now)
        {
            if (now < s.lastUtc) return new OfflineResult(0, 0, 0, false, true);
            double hours = b.offlineHours + (s.dock == 3 ? b.dockHours : 0) + (s.HasWorld(4) ? 4 : 0) + (s.discoveries >= 5 ? 2 : 0);
            double elapsed = now - s.lastUtc, seconds = Math.Min(elapsed, hours * 3600);
            bool active = !string.IsNullOrEmpty(s.activeProject);
            double split = active ? Math.Max(0, Math.Min(seconds, s.projectEndUtc - s.lastUtc)) : seconds;
            double reward = b.offlineEfficiency * (split * s.snapshot.passive + (seconds - split) * s.snapshot.afterProject);
            Economy.Credit(s, reward);
            bool done = active && now >= s.projectEndUtc;
            if (done) Complete(s);
            s.lastUtc = now;
            return new OfflineResult(elapsed, seconds, reward, done, false);
        }
        public static void Complete(GameState s)
        {
            if (!string.IsNullOrEmpty(s.activeProject) && !s.completedProjects.Contains(s.activeProject)) s.completedProjects.Add(s.activeProject);
            s.activeProject = ""; s.projectEndUtc = 0;
        }
    }
}
