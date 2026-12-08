// Verification driver, outside Assets and excluded from every Player.
// Uses only public game commands at real time; never assigns wallet/levels/forms.
using System;
using System.IO;
using System.Reflection;
using LightLimit;
using UnityEditor;
using UnityEngine;

public static class Playthrough
{
    static GameRoot root;static double start,nextPulse,nextBuy,nextLog;static int lastForm;static string log;static bool finished;
    public static string Start()
    {
        root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        if(root==null||!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play mode first");
        root.Session.Save(GameRoot.Utc); // preserve the user's own profile
        string directory=Path.GetFullPath("Artifacts/Playthrough-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(directory);log=Path.Combine(directory,"run.txt");
        var game=new GameSession(root.balance,new SaveStore(directory,root.balance));game.Load(GameRoot.Utc);game.Resume(GameRoot.Utc);
        typeof(GameRoot).GetProperty("Session").GetSetMethod(true).Invoke(root,new object[]{game});
        game.Changed+=()=>{root.ApplySettings();root.UI.Refresh();};game.Pulsed+=a=>{root.UI.OnPulse(a);root.Audio.Tap();};game.Evolved+=f=>{root.UI.OnEvolved(f);root.Audio.Milestone();};game.Discharged+=root.UI.OnDischarged;
        game.Built += root.UI.OnBuilt;
        root.UI.Back();
        typeof(GameUI).GetMethod("Rebuild",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(root.UI,null);
        start=Time.realtimeSinceStartupAsDouble;nextPulse=start;nextBuy=start+6;nextLog=start+30;lastForm=0;finished=false;
        File.WriteAllText(log,"Real-time automated playthrough, clean isolated profile. No currency grants, no time scaling, 4 pulses/s, purchases every 6 s.\n");
        EditorApplication.update+=Tick;return directory;
    }
    static void Write(string message)=>File.AppendAllText(log,(Time.realtimeSinceStartupAsDouble-start).ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"s "+message+"\n");
    static void Tick()
    {
        if(finished)return;
        if(root==null||!EditorApplication.isPlaying){EditorApplication.update-=Tick;finished=true;return;}
        var game=root.Session;var s=game.State;var b=root.balance;double now=Time.realtimeSinceStartupAsDouble;
        if(now>=nextPulse){game.Pulse(Time.unscaledTimeAsDouble);nextPulse=now+.25;}
        if(game.Evolution.CanEvolve(s)){game.Evolve(s.form,GameRoot.Utc);Write("EVOLVED "+game.State.form+" earned="+game.State.earned);}
        s=game.State;
        if(s.form>=2&&string.IsNullOrEmpty(s.activeProject))foreach(var p in b.projects)if(!s.completedProjects.Contains(p.id)&&s.wallet>=p.price){game.StartProject(p.id,GameRoot.PreciseUtc);Write("PROJECT "+p.id);break;}
        if(s.form>=3&&s.channel!=2)game.SetChannel(2,GameRoot.Utc);
        if(s.form>=4&&s.charge>=b.chargeMax){game.Discharge(GameRoot.Utc);Write("DISCHARGE");}
        if(now>=nextBuy)
        {
            nextBuy=now+6;
            // Compare the marginal return of batches; do not hoard past evolution.
            string best=null;BuyMode mode=BuyMode.One;double bestScore=0;
            foreach(var g in b.generators)
            {
                foreach(var m in new[]{BuyMode.One,BuyMode.Ten,BuyMode.Max})
                {var q=game.Economy.Quote(game.State,g.id,m);if(q.allowed&&q.gain/q.price>bestScore){best=g.id;mode=m;bestScore=q.gain/q.price;}}
            }
            var amp=game.Economy.Quote(game.State,"amplifier",BuyMode.One);
            if(amp.allowed&&amp.gain*4/amp.price>bestScore){best="amplifier";mode=BuyMode.One;}
            if(best!=null){game.Buy(best,mode,GameRoot.Utc);Write("BUY "+best+" "+mode);}
        }
        if(now>=nextLog){nextLog=now+30;Write("STATE form="+game.State.form+" earned="+game.State.earned+" passive="+game.Economy.Passive(game.State));}
        if(game.State.form!=lastForm){lastForm=game.State.form;root.UI.Refresh();}
        if(game.Evolution.CanImprint(game.State))
        {
            if(!game.Imprint(game.State.imprints,GameRoot.Utc))throw new Exception("Imprint transaction failed");
            Write("COMPLETE imprint="+game.State.imprints+" freshForm="+game.State.form+" wallet="+game.State.wallet);
            EditorApplication.update-=Tick;finished=true;
        }
        if(now-start>5400){Write("TIMEOUT");EditorApplication.update-=Tick;finished=true;}
    }
}
