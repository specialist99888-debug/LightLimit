using System;
using System.Collections.Generic;
using LightLimit;
using UnityEngine;

public static class BalanceModel
{
    public static object Run(double finalGoal,double pulseInterval)
    {
        var b=ScriptableObject.CreateInstance<BalanceConfig>();
        double[] thresholds={0,1800,42000,1700000,65000000};double[] prices={0,600,12000,440000,19000000};
        for(int i=0;i<5;i++){b.forms[i].earnedRequired=thresholds[i];b.forms[i].price=prices[i];}b.imprintRequired=finalGoal;
        var s=GameState.Fresh(b,100000);var e=new Economy(b);var v=new Evolution(b);var milestones=new List<string>();
        double nextPulse=0,nextBuy=6;int oldForm=0;
        for(double time=0;time<14400;time+=.25)
        {
            if(!string.IsNullOrEmpty(s.activeProject)&&100000+time>=s.projectEndUtc)Offline.Complete(s);
            Economy.Credit(s,e.Passive(s)*.25);
            if(time>=nextPulse){nextPulse=time+pulseInterval;Economy.Credit(s,e.Tap(s));if(s.form==4)s.charge=Math.Min(100,s.charge+b.chargePerTap);}
            if(s.form==4){s.charge=Math.Min(100,s.charge+b.chargePerSecond*.25);if(s.charge>=100){Economy.Credit(s,e.Passive(s)*b.dischargeSeconds);s.charge=0;}}
            if(v.CanEvolve(s))v.Evolve(s,s.form,100000+(long)time);
            if(s.form!=oldForm){oldForm=s.form;milestones.Add(s.form+":"+time);}
            if(s.form>=3)s.channel=2;
            if(s.form>=2&&string.IsNullOrEmpty(s.activeProject))foreach(var p in b.projects)if(!s.completedProjects.Contains(p.id)&&s.wallet>=p.price){s.wallet-=p.price;s.activeProject=p.id;s.projectEndUtc=100000+time+p.seconds;break;}
            if(time>=nextBuy)
            {
                nextBuy=time+6;string best=null;BuyMode mode=BuyMode.One;double score=0;
                foreach(var g in b.generators)foreach(var m in new[]{BuyMode.One,BuyMode.Ten,BuyMode.Max})
                {var q=e.Quote(s,g.id,m);if(q.allowed&&q.gain/q.price>score){best=g.id;mode=m;score=q.gain/q.price;}}
                var amp=e.Quote(s,"amplifier",BuyMode.One);if(amp.allowed&&amp.gain/pulseInterval/amp.price>score){best="amplifier";mode=BuyMode.One;}
                if(best!=null)e.Buy(s,best,mode);
            }
            if(v.CanImprint(s)){UnityEngine.Object.DestroyImmediate(b);return new {seconds=time,minutes=time/60,milestones,passive=e.Passive(s)};}
        }
        UnityEngine.Object.DestroyImmediate(b);return new {timeout=true,earned=s.earned,milestones};
    }
}
