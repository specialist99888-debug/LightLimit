using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    public sealed partial class GameUI
    {
        int selectedWorld,scopeWorld=-1;
        void AddUniverseLayer(RectTransform field)
        {
            foreach(var kind in new[]{UniverseGraphic.Layer.Mist,UniverseGraphic.Layer.Field,UniverseGraphic.Layer.Galaxies,UniverseGraphic.Layer.Planets})
            {
                var r=Node(field,kind.ToString(),0,0,0,0);
                r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=Vector2.one*.5f;
                r.offsetMin=r.offsetMax=Vector2.zero;
                if(kind==UniverseGraphic.Layer.Planets)
                {
                    r.gameObject.AddComponent<AccretionSurface>().session=root.Session;
                    AddDeliveryLayer(field,-1);
                }
                else
                {
                    var graphic=r.gameObject.AddComponent<UniverseGraphic>();graphic.layer=kind;graphic.session=root.Session;
                }
            }
        }
        void AddDeliveryLayer(RectTransform field,int world)
        {
            var r=Node(field,"Freight",0,0,0,0);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=Vector2.one*.5f;
            r.offsetMin=r.offsetMax=Vector2.zero;
            var traffic=r.gameObject.AddComponent<CosmosGraphic>();traffic.deliveriesOnly=true;
            traffic.observedWorld=world;traffic.session=root.Session;traffic.config=root.visuals;
        }
        UniverseGraphic CosmicThumbnail(Transform parent,int world,float x,float y,float width,float height,float alpha=1)
        {
            var r=Node(parent,"CelestialPortrait",x,y,width,height);
            var view=r.gameObject.AddComponent<UniverseGraphic>();
            view.layer=world<6?UniverseGraphic.Layer.Planets:UniverseGraphic.Layer.Galaxies;
            view.ShowSpecimen(world);view.canvasRenderer.SetAlpha(alpha);
            return view;
        }
        void BuildWorlds(RectTransform c,ref float y)
        {
            float inner=panelWidth-40;
            Label(c,"WorldTitle",T("world.title"),20,y,inner,31,23);y+=36;
            var count=Label(c,"WorldCount","",20,y,inner,26,12,Palette.Accent);y+=32;
            var cards=new Image[B.worlds.Length];
            for(int i=0;i<cards.Length;i++)
            {
                int index=i;
                float col=inner/3;
                var item=Button(c,"World"+i,"",20+(i%3)*col,y+(i/3)*85,col-4,80,()=>{selectedWorld=index;Refresh();});
                cards[i]=item.GetComponent<Image>();
                CosmicThumbnail(item.transform,i,(col-54)*.5f,4,50,50);
                var title=Caption(item);Place(title.rectTransform,2,53,col-8,24);
                title.fontSize=12;title.text=T("world.name."+B.worlds[i].id);
            }
            y+=177;
            var name=Label(c,"SelectedWorld","",20,y,inner,32,20);y+=35;
            var lore=Label(c,"WorldLore","",20,y,inner,44,13,Palette.Muted);y+=45;
            var effect=Label(c,"WorldEffect","",20,y,inner,38,13,Palette.Accent);y+=40;
            var status=Label(c,"WorldBuildStatus","",20,y,inner,32,13);y+=35;
            var trough=Box(c,"WorldGrowth",20,y,inner,4,Palette.Line);
            var fill=Box(trough.transform,"WorldMass",0,0,0,4,Palette.Accent);y+=14;
            var action=Button(c,"WorldCommand","",20,y,inner,48,()=>
            {
                if(S.seed==selectedWorld+1) root.Session.SettleWorld(selectedWorld,GameRoot.Utc);
                else root.Session.SeedWorld(selectedWorld,GameRoot.Utc);
            },true);y+=60;
            Button(c,"InspectPlanet",T("world.inspect"),20,y,inner,46,()=>OpenScope(selectedWorld));y+=54;
            var orbit=Button(c,"AutoOrbit","",20,y,inner,42,()=>root.Session.Command(s=>{
                if(!s.HasWorld(2))return false;s.autoOrbit=!s.autoOrbit;return true;},GameRoot.Utc));y+=49;
            var charge=Button(c,"AutoDischarge","",20,y,inner,42,()=>root.Session.Command(s=>{
                if(!s.HasWorld(3))return false;s.autoDischarge=!s.autoDischarge;return true;},GameRoot.Utc));y+=51;
            var invest=Button(c,"AutoInvest","",20,y,inner,42,()=>root.Session.Command(s=>{
                if(s.form<7)return false;s.autoInvest=!s.autoInvest;return true;},GameRoot.Utc));y+=49;
            Label(c,"ReserveRule",T("world.reserve"),20,y,inner,54,12,Palette.Muted);y+=63;
            panelUpdates.Add(()=>
            {
                var world=B.worlds[selectedWorld];bool known=S.HasWorld(selectedWorld),forming=S.seed==selectedWorld+1;
                invest.interactable=S.form>=7;
                Caption(invest).text=T("world.invest")+" · "+T(!invest.interactable?"form.cluster":S.autoInvest?"settings.on":"settings.off");
                count.text=F("world.count",S.WorldCount,B.worlds.Length);
                for(int i=0;i<cards.Length;i++)cards[i].color=i==selectedWorld?Palette.Line:S.HasWorld(i)?Palette.Hex("#36465A"):Palette.Raised;
                name.text=T("world.name."+world.id);
                lore.text=T("world.lore."+world.id);effect.text=T("world.effect."+world.id);
                double progress=known?1:forming?S.Accretion:0;
                status.text=known?T("world.stable"):forming?F("world.accretion",N(Math.Min(S.earned-S.seedStart,S.seedMass)),N(S.seedMass)):
                    S.seed!=0?F("world.busy",T("world.name."+B.worlds[S.seed-1].id)):S.form<world.form?F("ship.needForm",T(B.forms[world.form].nameKey)):
                    F("world.seedCost",N(world.seedPrice),N(world.mass));
                fill.rectTransform.sizeDelta=new Vector2(inner*(float)progress,4);
                action.interactable=!known && (forming?progress>=1:S.seed==0 && S.form>=world.form && S.wallet>=world.seedPrice);
                action.gameObject.SetActive(!known);
                Caption(action).text=forming?T(progress>=1?"world.settle":"world.growing"):F("world.seedAction",N(world.seedPrice));
                orbit.interactable=S.HasWorld(2);charge.interactable=S.HasWorld(3);
                Caption(orbit).text=T("world.orbit")+" · "+T(!orbit.interactable?"world.name.vesper":S.autoOrbit?"settings.on":"settings.off");
                Caption(charge).text=T("world.discharge")+" · "+T(!charge.interactable?"world.name.zephyr":S.autoDischarge?"settings.on":"settings.off");
            });
        }
        void ShowTelescope()=>OpenScope(-1);
        void OpenScope(int world)
        {
            CloseModal();scopeWorld=world;modal=Node(safe,"Telescope",0,0,w,h);
            var background=Box(modal,"ObservatoryDark",0,0,w,h,Palette.Void,true);
            float top=78, bottom=18;
            var viewport=Node(background.transform,"Aperture",0,top,w,h-top-bottom);
            viewport.gameObject.AddComponent<RectMask2D>();
            var field=Node(viewport,"Sky",0,0,w,h-top-bottom);
            field.anchorMin=field.anchorMax=field.pivot=Vector2.one*.5f;field.anchoredPosition=Vector2.zero;
            if(world<0)
            {
                var sky=field.gameObject.AddComponent<CosmosGraphic>();sky.session=root.Session;sky.config=root.visuals;
                AddUniverseLayer(field);
            }
            else
            {
                var stars=field.gameObject.AddComponent<UniverseGraphic>();stars.layer=UniverseGraphic.Layer.Field;
                stars.observedWorld=world;stars.session=root.Session;
                var disc=Node(field,"AccretingSphere",0,0,w,h-top-bottom);
                disc.pivot=Vector2.one*.5f;disc.anchoredPosition=new Vector2(w*.5f,-(h-top-bottom)*.5f);
                var view=disc.gameObject.AddComponent<AccretionSurface>();view.session=root.Session;view.observedWorld=world;
                AddDeliveryLayer(field,world);
            }
            string mode=world<0?"scope.open":S.HasWorld(world)?"world.tab":S.seed==world+1?"world.growing":"world.model";
            Label(modal,"ObservatoryTitle",T(mode),22,13,w-135,22,12,Palette.Accent);
            Label(modal,"ObservedObject",T(world<0?B.forms[S.form].nameKey:"world.name."+B.worlds[world].id),20,34,w-142,34,22);
            Button(modal,"ExitTelescope",T("close"),w-112,17,94,42,CloseModal);
        }
    }
}
