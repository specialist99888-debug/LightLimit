// Synthetic render fixtures only; not a playthrough or a production cheat.
using System;
using System.IO;
using System.Reflection;
using LightLimit;
using UnityEngine;
public static class FormationReview
{
    public static object Show(int form,double fraction,int levels)
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();root.Session.Save(GameRoot.Utc);
        var game=new GameSession(root.balance,new SaveStore(Path.GetFullPath("Artifacts/RenderFixture"),root.balance));game.Load(GameRoot.Utc);
        var s=GameState.Fresh(root.balance,GameRoot.Utc);s.form=form;
        double start=root.balance.forms[form].earnedRequired,end=form<4?root.balance.forms[form+1].earnedRequired:root.balance.imprintRequired;
        s.earned=start+(end-start)*fraction;s.wallet=s.earned*.3;
        foreach(var g in root.balance.generators)if(g.unlockForm<=form)s.generators.Find(p=>p.id==g.id).level=levels;
        if(form>=2){s.completedProjects.Add("archive");s.completedProjects.Add("network");}
        typeof(GameSession).GetProperty("State").GetSetMethod(true).Invoke(game,new object[]{s});
        typeof(GameRoot).GetProperty("Session").GetSetMethod(true).Invoke(root,new object[]{game});
        root.UI.Back();typeof(GameUI).GetMethod("Rebuild",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(root.UI,null);
        return new {form,fraction,earned=s.earned};
    }
}
