// Editor-only replay. Checkpoints use production income and purchases in a fresh profile.
using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using LightLimit;
using UnityEngine;
using UnityEngine.UI;

public static class AccretionReview
{
    static string Folder => Path.GetFullPath("Artifacts/Accretion");
    static void Check(bool success,string action){if(!success)throw new Exception(action);}
    public static string Run()
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();var b=root.balance;
        var store=new SaveStore(Path.Combine(Folder,"Run-"+Guid.NewGuid().ToString("N")),b);
        var game=new GameSession(b,store);long start=GameRoot.Utc;
        game.Load(start);
        double[] milestones={0,180,850,1750,10000,40000,800000};
        double[] planetMilestones={0,.22,.52,.85,1};
        int primary=0,world=0;double previousRadius=0;
        var log=new System.Text.StringBuilder();
        void Save(string key)
        {
            Check(new SaveStore(Path.Combine(Folder,key),b).Write(game.State),key);
            log.AppendLine($"{key} form={game.State.form} earned={game.State.earned:F1} seed={game.State.Accretion:F3} mass={AccretionSurface.PrimaryMass(game):F3}");
        }
        for(int i=0;i<80000;i++)
        {
            double t=i*.25;long utc=start+(long)t;
            game.Advance(.25,start+t); if(i>0) game.Pulse(t);
            if(game.State.form<3)
            {
                double radius=AccretionSurface.Radius(1,AccretionSurface.PrimaryMass(game));
                Check(radius>=previousRadius-1e-6,"Primary radius decreased");
                previousRadius=radius;
            }
            if(primary<milestones.Length && game.State.earned>=milestones[primary]){Save("Primary"+primary);primary++;}
            if(game.State.seed==0 && !game.State.HasWorld(0) && game.State.wallet>=b.worlds[0].seedPrice)
                Check(game.SeedWorld(0,utc),"seed");
            if(world<planetMilestones.Length && game.State.seed==1 && game.State.Accretion>=planetMilestones[world])
            {
                Save("Planet"+world);world++;
                if(world==planetMilestones.Length)Check(game.SettleWorld(0,utc),"settle");
            }
            if(game.Evolution.CanEvolve(game.State))game.Evolve(game.State.form,utc);
            if(i%20==0)
            {
                string best=null;double score=0;
                foreach(var g in b.generators)
                {
                    var q=game.Economy.Quote(game.State,g.id,BuyMode.One);
                    if(q.allowed && q.gain/q.price>score){best=g.id;score=q.gain/q.price;}
                }
                var amp=game.Economy.Quote(game.State,"amplifier",BuyMode.One);
                if(amp.allowed && 4*amp.gain/amp.price>score)best="amplifier";
                if(best!=null && (world>0 || t%12<6))game.Buy(best,BuyMode.One,utc);
            }
            if(primary==milestones.Length && world==planetMilestones.Length)
            {
                File.WriteAllText(Path.Combine(Folder,"run.txt"),log.ToString());
                return log.ToString();
            }
        }
        throw new TimeoutException(log.ToString());
    }
    public static async Task<string> Frame(string checkpoint,bool planet,string file)
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        if(root.UI.HasModal)root.UI.Back();
        var input=new SaveStore(Path.Combine(Folder,checkpoint),root.balance);
        Check(input.Load(out var state)==LoadKind.Primary,checkpoint);
        var copy=new SaveStore(Path.Combine(Folder,"View-"+Guid.NewGuid().ToString("N")),root.balance);
        Check(copy.Write(state),"copy");
        var game=new GameSession(root.balance,copy);game.Load(GameRoot.Utc);
        typeof(GameRoot).GetProperty("Session").GetSetMethod(true).Invoke(root,new object[]{game});
        game.Changed+=root.UI.Refresh;game.Pulsed+=root.UI.OnPulse;
        typeof(GameUI).GetMethod("Rebuild",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(root.UI,null);
        await Task.Delay(150);
        if(planet)
        {
            GameObject.Find("Tab6").GetComponent<Button>().onClick.Invoke();await Task.Delay(150);
            GameObject.Find("InspectPlanet").GetComponent<Button>().onClick.Invoke();
        }
        else
        {
            GameObject.Find("Tab0").GetComponent<Button>().onClick.Invoke();await Task.Delay(150);
            GameObject.Find("TelescopeButton").GetComponent<Button>().onClick.Invoke();
        }
        await Task.Delay(220);
        if(!root.UI.HasModal)throw new Exception("Lens");
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder,file+".png"));await Task.Delay(250);
        return $"{Screen.width}x{Screen.height} mass={AccretionSurface.PrimaryMass(game)}";
    }
}
