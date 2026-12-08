// Editor-only playtest tools, kept outside Assets. No currency grants or state setters in the run.
using System;
using System.IO;
using System.Text;
using System.Reflection;
using LightLimit;
using UnityEngine;
using UnityEngine.UI;

public static class ShipyardReview
{
    static string Folder => Path.GetFullPath("Artifacts/Shipyard");
    public static object Run()
    {
        var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        if (root == null || !Application.isPlaying) throw new InvalidOperationException("Run the Main scene first");
        string path = Path.Combine(Folder, "Run-" + Guid.NewGuid().ToString("N"));
        var game = new GameSession(root.balance, new SaveStore(path, root.balance));
        long start = GameRoot.Utc;
        game.Load(start);
        var log = new StringBuilder("Accelerated game clock; clean isolated save, four pulses/second, budget decisions every six seconds.\n");
        double lastCycle = 0;
        for (int tick = 1; tick <= 4 * 18000; tick++)
        {
            double elapsed = tick / 4.0, now = start + elapsed;
            long utc = (long)now;
            game.Advance(.25, now);
            game.Pulse(elapsed);
            if (game.Evolution.CanEvolve(game.State))
            {
                game.Evolve(game.State.form, utc);
                log.AppendLine($"t={elapsed} form={game.State.form} cycle={game.State.imprints+1}");
            }
            if (tick % 24 == 0)
            {
                for (int branch = 0; branch < 3; branch++)
                {
                    if (game.ModuleRequirement(game.State, branch, game.State.Modules(branch)) != "") continue;
                    if (!game.InstallModule(branch, game.State.Modules(branch), utc)) throw new IOException("Module transaction");
                    log.AppendLine($"t={elapsed} branch={branch} part={game.State.Modules(branch)}");
                    if (branch == 0 && game.State.habitat == 1) Snapshot("Frame", game);
                    if (branch == 0 && game.State.habitat == 3) Snapshot("Habitat", game);
                }
                Purchase(game, utc);
            }
            var s = game.State;
            if (s.form >= 2 && string.IsNullOrEmpty(s.activeProject))
                foreach (var p in root.balance.projects)
                    if (!s.completedProjects.Contains(p.id) && s.wallet >= p.price)
                    { game.StartProject(p.id, now); break; }
            if (game.State.form >= 3 && game.State.channel != 2) game.SetChannel(2, utc);
            if (game.State.form == 4 && game.State.charge >= root.balance.chargeMax) game.Discharge(utc);
            if (game.Evolution.CanImprint(game.State))
            {
                if (!game.Imprint(game.State.imprints, utc)) throw new IOException("Imprint transaction");
                log.AppendLine($"imprint={game.State.imprints} minutes={(elapsed-lastCycle)/60:F2} modules={game.State.habitat+game.State.solar+game.State.dock}");
                lastCycle = elapsed;
                if (game.State.imprints == 1) Snapshot("Restart",game);
            }
            if (game.State.dock == 3 && game.State.solar == 3)
            {
                Snapshot("Complete",game);
                for (int route = 0; route < root.balance.surveySeconds.Length; route++)
                {
                    if (!game.DispatchSurvey(route,utc)) throw new InvalidOperationException("Dispatch " + route);
                    long arrival = game.State.surveyArrivalUtc;
                    var reopened = new GameSession(root.balance, new SaveStore(path,root.balance));
                    if (reopened.Load(arrival) != LoadKind.Primary) throw new IOException("Flight save");
                    reopened.Resume(arrival);
                    if (!reopened.ReceiveSurvey(route,arrival)) throw new InvalidOperationException("Return " + route);
                    game = reopened;
                    log.AppendLine($"route={route+1} elapsedSeconds={arrival-utc} discoveries={game.State.discoveries}");
                    utc = arrival;
                }
                Snapshot("Charted",game);
                File.WriteAllText(Path.Combine(Folder,"cycles.txt"), log.ToString());
                return log.ToString();
            }
        }
        throw new TimeoutException(log.ToString());
    }
    static void Purchase(GameSession game, long utc)
    {
        double score = 0;
        string best = null;
        BuyMode mode = BuyMode.One;
        foreach (var g in game.Balance.generators)
            foreach (var m in new[] { BuyMode.One, BuyMode.Ten, BuyMode.Max })
            {
                var quote = game.Economy.Quote(game.State, g.id, m);
                if (quote.allowed && quote.gain / quote.price > score)
                { score = quote.gain / quote.price; best = g.id; mode = m; }
            }
        var amp = game.Economy.Quote(game.State,"amplifier",BuyMode.One);
        if (amp.allowed && amp.gain * 4 / amp.price > score)
        { best = "amplifier"; mode = BuyMode.One; }
        if (best != null && !game.Buy(best,mode,utc)) throw new IOException("Purchase transaction");
    }
    static void Snapshot(string name, GameSession game)
    {
        if (!new SaveStore(Path.Combine(Folder,name),game.Balance).Write(game.State)) throw new IOException(name);
    }
    public static async System.Threading.Tasks.Task<string> FreshInterface()
    {
        var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        string checkpoint = "UiStart-" + Guid.NewGuid().ToString("N");
        var fresh = new GameSession(root.balance, new SaveStore(Path.Combine(Folder,checkpoint),root.balance));
        fresh.Load(GameRoot.Utc);
        if (!fresh.Save(GameRoot.Utc)) throw new IOException("Fresh profile");
        Replay(checkpoint);
        await System.Threading.Tasks.Task.Delay(160);
        if (root.UI.HasModal) root.UI.Back();
        var input = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        var target = GameObject.Find("Pulse").GetComponent<PulseTarget>();
        for (int i = 0; i < 80 && root.Session.State.wallet < root.balance.modulePrices[0]; i++)
        {
            target.OnPointerDown(input);
            target.OnPointerUp(input);
            target.OnPointerClick(input);
            await System.Threading.Tasks.Task.Delay(160);
        }
        GameObject.Find("Tab4").GetComponent<Button>().onClick.Invoke();
        await System.Threading.Tasks.Task.Delay(220);
        var build = GameObject.Find("InstallModule").GetComponent<Button>();
        if (!build.interactable) throw new Exception("Install action unavailable");
        build.onClick.Invoke();
        await System.Threading.Tasks.Task.Delay(200);
        if (root.Session.State.habitat != 1 || build.interactable) throw new Exception("Installation not reflected in panel");
        return $"HUD purchase verified, habitat={root.Session.State.habitat} wallet={root.Session.State.wallet}";
    }
    // A replay of an actual checkpoint. Rebind the view in Play Mode only; exit restores the scene.
    public static void Replay(string name)
    {
        var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        var store = new SaveStore(Path.Combine(Folder,name),root.balance);
        var game = new GameSession(root.balance,store);
        if(game.Load(GameRoot.Utc) != LoadKind.Primary) throw new IOException(name);
        string viewDir = Path.Combine(Folder, "View-" + Guid.NewGuid().ToString("N"));
        if(!new SaveStore(viewDir,root.balance).Write(game.State)) throw new IOException(viewDir);
        game = new GameSession(root.balance,new SaveStore(viewDir,root.balance));
        game.Load(GameRoot.Utc);
        typeof(GameRoot).GetProperty("Session").GetSetMethod(true).Invoke(root,new object[] {game});
        game.Changed += root.UI.Refresh;
        game.Pulsed += root.UI.OnPulse;
        game.Built += root.UI.OnBuilt;
        root.UI.Back();
        typeof(GameUI).GetMethod("Rebuild",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(root.UI,null);
    }
}
