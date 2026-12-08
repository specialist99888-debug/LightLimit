// Play-mode campaign verification. Uses production balance, saves, input and offline commands.
using System;
using System.IO;
using System.Text;
using System.Reflection;
using LightLimit;
using UnityEngine;
public static class GalaxyReview
{
    static string Folder => Path.GetFullPath("Artifacts/Galaxies");
    static void Check(bool success,string op){if(!success)throw new Exception(op);}
    static void Snapshot(GameSession game,string id){Check(new SaveStore(Path.Combine(Folder,id),game.Balance).Write(game.State),id);}
    static void Invest(GameSession game,long utc)
    {
        BuyMode mode=BuyMode.One;string best=null;double score=0;
        foreach(var g in game.Balance.generators)
            foreach(var m in new[]{BuyMode.One,BuyMode.Ten,BuyMode.Max})
            {
                var q=game.Economy.Quote(game.State,g.id,m);
                if(q.allowed && q.gain/q.price>score){best=g.id;score=q.gain/q.price;mode=m;}
            }
        var amp=game.Economy.Quote(game.State,"amplifier",BuyMode.One);
        if(amp.allowed && amp.gain*4/amp.price>score){best="amplifier";mode=BuyMode.One;}
        if(best!=null)Check(game.Buy(best,mode,utc),best);
    }
    public static string Run()
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();var balance=root.balance;
        var store=new SaveStore(Path.Combine(Folder,"Campaign-"+Guid.NewGuid().ToString("N")),balance);
        long origin=GameRoot.Utc;double time=0,nextBuy=6;
        var game=new GameSession(balance,store);game.Load(origin);Snapshot(game,"Dust");
        var log=new StringBuilder("First scale in 0.25s active steps, four pulses/second. From the disk, six-hour absences with a minute of active play between visits.\n");
        bool forming=false,spiral=false,readyWorld=false;
        for(int i=0;i<22000;i++)
        {
            bool late=game.State.form>=5;
            if(late)
            {
                long before=(long)(origin+time);game.Save(before);time+=21600;
                game=new GameSession(balance,store);Check(game.Load((long)(origin+time))==LoadKind.Primary,"reload");
                game.Resume((long)(origin+time));
            }
            double step=late?60:.25;time+=step;
            long utc=origin+(long)time;
            game.Advance(step,origin+time);
            if(!late)game.Pulse(time);
            var s=game.State;
            if(!forming && s.seed>0 && s.Accretion>=.44 && s.Accretion<=.7){Snapshot(game,"Forming");forming=true;}
            if(s.seed>0 && s.Accretion>=1)
            {
                if(!readyWorld){Snapshot(game,"ReadyWorld");readyWorld=true;}
                game.SettleWorld(s.seed-1,utc);
            }
            if(game.State.seed==0)
            {
                for(int w=0;w<balance.worlds.Length;w++)
                {
                    var p=balance.worlds[w];
                    if(!game.State.HasWorld(w)&&game.State.form>=p.form && game.State.wallet>=p.seedPrice)
                    {Check(game.SeedWorld(w,utc),"seed "+w);break;}
                }
            }
            if(game.State.HasWorld(2)&&!game.State.autoOrbit)game.Command(n=>{n.autoOrbit=true;return true;},utc);
            if(game.State.HasWorld(3)&&!game.State.autoDischarge)game.Command(n=>{n.autoDischarge=true;return true;},utc);
            if(game.State.form>=2 && string.IsNullOrEmpty(game.State.activeProject))
                foreach(var p in balance.projects)
                    if(!game.State.completedProjects.Contains(p.id) && game.State.wallet>=p.price){game.StartProject(p.id,utc);break;}
            if(game.State.form>=3 && game.State.channel!=2)game.SetChannel(2,utc);
            if(game.State.form>=4 && game.State.charge>=balance.chargeMax)game.Discharge(utc);
            if(game.State.form==9 && !spiral && game.State.earned>=balance.forms[9].earnedRequired*1.25)
            {Snapshot(game,"Spiral");spiral=true;}
            if(game.Evolution.CanEvolve(game.State))
            {
                Check(game.Evolve(game.State.form,utc),"evolve");
                log.AppendLine($"form={balance.forms[game.State.form].id} minutes={time/60:F2} worlds={game.State.WorldCount}");
                Snapshot(game,"Scale"+game.State.form);
            }
            if(time>=nextBuy)
            {
                nextBuy=time+6;
                bool reserve=game.State.form+1<balance.forms.Length &&
                    game.State.earned>=balance.forms[game.State.form+1].earnedRequired*.8;
                if(!reserve)Invest(game,utc);
            }
            if(game.State.form==10 && game.State.earned>=balance.finalMass)
            {
                Snapshot(game,"Group");log.AppendLine($"horizonDays={time/86400:F2} worlds={game.State.WorldCount}");
                File.WriteAllText(Path.Combine(Folder,"campaign.txt"),log.ToString());
                return log.ToString();
            }
        }
        throw new TimeoutException(log.ToString()+" final="+game.State.form+" earned="+game.State.earned);
    }
    public static async System.Threading.Tasks.Task<string> Frame(string checkpoint,string screen,string file)
    {
        Show(checkpoint);
        await System.Threading.Tasks.Task.Delay(300);
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        if (screen=="hero" || screen=="system")
        {
            string target=screen=="hero"?"Tab0":"Tab6";
            GameObject.Find(target).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        }
        else if (screen=="scope") GameObject.Find("TelescopeButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        else if (screen=="planet")
        {
            GameObject.Find("Tab6").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            await System.Threading.Tasks.Task.Delay(200);
            GameObject.Find("InspectPlanet").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        }
        await System.Threading.Tasks.Task.Delay(350);
        Canvas.ForceUpdateCanvases();
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder,file+".png"));
        await System.Threading.Tasks.Task.Delay(250);
        return $"form={root.Session.State.form}, modal={root.UI.HasModal}, screen={Screen.width}x{Screen.height}";
    }
    public static async System.Threading.Tasks.Task<string> OrbitFromInterface()
    {
        Show("ReadyWorld");await System.Threading.Tasks.Task.Delay(250);
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        int planet=root.Session.State.seed-1;
        Check(planet>=0,"ready seed");
        GameObject.Find("Tab6").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        await System.Threading.Tasks.Task.Delay(220);
        GameObject.Find("World"+planet).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        var action=GameObject.Find("WorldCommand").GetComponent<UnityEngine.UI.Button>();
        Check(action.interactable,"settle control");action.onClick.Invoke();
        await System.Threading.Tasks.Task.Delay(180);
        Check(root.Session.State.HasWorld(planet) && root.Session.State.seed==0,"world on orbit");
        GameObject.Find("InspectPlanet").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        await System.Threading.Tasks.Task.Delay(220);
        Check(GameObject.Find("FocusInput")==null && GameObject.Find("ZoomIn")==null,"stationary telescope");
        await System.Threading.Tasks.Task.Delay(140);
        var renderer=GameObject.Find("AccretingSphere").GetComponent<CanvasRenderer>();
        Check(renderer.GetMesh()!=null && renderer.GetMesh().vertexCount>=4 &&
            renderer.GetMaterial().shader.name=="LightLimit/Accreting surface","rendered material");
        return $"settled={planet} vertices={renderer.GetMesh().vertexCount}";
    }
    public static bool Show(string checkpoint)
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        var source=new SaveStore(Path.Combine(Folder,checkpoint),root.balance);
        Check(source.Load(out var state)==LoadKind.Primary,checkpoint);
        var copy=new SaveStore(Path.Combine(Folder,"View-"+Guid.NewGuid().ToString("N")),root.balance);Check(copy.Write(state),"view");
        var game=new GameSession(root.balance,copy);game.Load(GameRoot.Utc);
        if(root.UI.HasModal)root.UI.Back();
        typeof(GameRoot).GetProperty("Session").GetSetMethod(true).Invoke(root,new object[]{game});
        game.Changed+=root.UI.Refresh;game.Pulsed+=root.UI.OnPulse;game.Built+=root.UI.OnBuilt;
        typeof(GameUI).GetMethod("Rebuild",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(root.UI,null);
        return true;
    }
}
