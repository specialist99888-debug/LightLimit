using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LightLimit
{
    public sealed partial class GameUI : MonoBehaviour
    {
        GameRoot root; Localization text; Canvas canvas; RectTransform safe,body,panel,cosmos,modal,banner;
        CosmosGraphic graphic; TMP_Text wallet,rate,cycle,pulseValue,formName,toast,formation;
        UnityEngine.UI.Image formActionImage;
        readonly List<Action> updates=new List<Action>(); readonly List<Action> panelUpdates=new List<Action>();
        readonly List<TMP_Text> numberPool=new List<TMP_Text>();readonly float[] numberAt=new float[6];readonly double[] numberAmount=new double[6];
        float w,h,panelWidth,bodyH,cosmosW,toastUntil,bannerUntil;bool wide;int screenW,screenH,tab,lastForm,lastJournal;Rect safeRect;
        BuyMode mode;float numberLast=-10;int numberIndex;bool initialized;
        GameState S=>root.Session.State; BalanceConfig B=>root.balance; Economy E=>root.Session.Economy;
        public bool HasModal=>modal!=null;
        public void Initialize(GameRoot root,Localization text)
        {
            this.root=root;this.text=text;
            var go=new GameObject("GameCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Camera.main;canvas.planeDistance=10;
            canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.Normal|AdditionalCanvasShaderChannels.Tangent;
            if (Screen.width > Screen.height * 1.18f) tab = 1;
            initialized=true;Rebuild();
        }
        void Update()
        {
            if(!initialized)return;
            if(tab==7 && radio)radio.Poll();
            if(screenW!=Screen.width||screenH!=Screen.height||safeRect!=Screen.safeArea)Rebuild();
            if(toast!=null)toast.gameObject.SetActive(Time.unscaledTime<toastUntil);
            if(formActionImage!=null)formActionImage.color=Time.unscaledTime<toastUntil?Color.Lerp(Palette.Line,Palette.Accent,.3f):Palette.Raised;
            if(banner!=null&&Time.unscaledTime>bannerUntil){Destroy(banner.gameObject);banner=null;}
            for(int i=0;i<numberPool.Count;i++)
            {
                float age=Time.unscaledTime-numberAt[i];bool active=age>=0&&age<root.visuals.numberSeconds;
                numberPool[i].gameObject.SetActive(active);
                if(active){numberPool[i].rectTransform.anchoredPosition=new Vector2(cosmosW*.5f-80,-bodyH*.37f-age*24);numberPool[i].color=Palette.Alpha(Palette.Accent,1-age/root.visuals.numberSeconds);}
            }
        }
        RectTransform Node(Transform parent,string name,float x,float y,float width,float height)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);Place(r,x,y,width,height);return r;}
        static void Place(RectTransform r,float x,float y,float width,float height)
        {r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);}
        UnityEngine.UI.Image Box(Transform parent,string name,float x,float y,float width,float height,Color color,bool hit=false)
        {var r=Node(parent,name,x,y,width,height);var image=r.gameObject.AddComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=hit;
            if(height>=20 && color.a>.01f && name!="Background" && name!="Dim" && name!="Fill")ObservatoryArt.Surface(image);
            return image;}
        void Illustration(Transform parent,string name,int tile,float x,float y,float width,float height,float alpha=1,bool emblem=false)
        {
            var art=Node(parent,name,x,y,width,height).gameObject.AddComponent<RawImage>();
            art.texture=emblem?ObservatoryArt.Instruments:ObservatoryArt.Sky;art.uvRect=ObservatoryArt.Tile(tile);
            art.color=new Color(1,1,1,alpha);art.raycastTarget=false;
        }
        TMP_Text Label(Transform p,string name,string value,float x,float y,float width,float height,float size,Color? color=null,TextAlignmentOptions alignment=TextAlignmentOptions.TopLeft)
        {
            var r=Node(p,name,x,y,width,height);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=root.font;t.text=value;t.fontSize=size;
            t.color=color??Palette.Ink;t.alignment=alignment;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Truncate;
            t.margin=Vector4.zero;
            if(size>=17)t.fontStyle=FontStyles.Bold;
            if(size<=11)t.characterSpacing=1.5f;
            return t;
        }
        UnityEngine.UI.Button Button(Transform p,string name,string title,float x,float y,float width,float height,Action action,bool primary=false)
        {
            var image=Box(p,name,x,y,width,height,primary?Palette.Accent:Palette.Raised,true);
            var b=image.gameObject.AddComponent<UnityEngine.UI.Button>();b.targetGraphic=image;
            var colors=b.colors;colors.normalColor=Palette.Ink;colors.highlightedColor=Palette.Hex("#D0E8DE");colors.pressedColor=Palette.Hex("#96BFB1");colors.selectedColor=Palette.Ink;colors.disabledColor=Palette.Hex("#63777D");b.colors=colors;
            Label(b.transform,"Label",title,8,2,width-16,height-4,14,primary?Palette.Void:Palette.Ink,TextAlignmentOptions.Center);
            b.onClick.AddListener(()=>{root.Audio.Click();action();});return b;
        }
        static TMP_Text Caption(UnityEngine.UI.Button b)=>b.GetComponentInChildren<TMP_Text>();
        string T(string key)=>text[key];string F(string key,params object[] args)=>text.F(key,args);static string N(double n)=>Localization.N(n);
        void Rebuild()
        {
            bool reopenScope = HasModal && modal.name == "Telescope";
            if(reopenScope) CloseModal();
            bool hadModal=HasModal; // Modal is reparented while rebuilding the responsive shell.
            if(hadModal)modal.SetParent(canvas.transform,false);
            if(safe!=null)Destroy(safe.gameObject);
            updates.Clear();panelUpdates.Clear();numberPool.Clear();banner=null;
            screenW=Screen.width;screenH=Screen.height;safeRect=Screen.safeArea;
            float ratio=(float)screenW/Mathf.Max(1,screenH);
            canvas.GetComponent<CanvasScaler>().uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            canvas.GetComponent<CanvasScaler>().scaleFactor=ratio>1.18f?screenH/820f:screenW/(ratio>.65f?600f:390f);
            safe=Node(canvas.transform,"SafeArea",0,0,0,0);safe.anchorMin=new Vector2(safeRect.xMin/screenW,safeRect.yMin/screenH);safe.anchorMax=new Vector2(safeRect.xMax/screenW,safeRect.yMax/screenH);safe.pivot=new Vector2(.5f,.5f);safe.offsetMin=safe.offsetMax=Vector2.zero;
            Canvas.ForceUpdateCanvases();w=safe.rect.width;h=safe.rect.height;wide=w/h>1.18f;panelWidth=wide?Mathf.Clamp(w*.38f,380,530):w;
            Box(safe,"Background",0,0,w,h,Palette.Void);
            Illustration(safe,"BrandSeal",0,15,7,43,43,1,true);
            Label(safe,"Brand",T("title"),64,20,w-182,24,14,Palette.Accent).characterSpacing=5;
            Button(safe,"Comms",T("radio.tab"),wide?w-211:w-192,8,wide?90:72,44,()=>SelectTab(7));
            Button(safe,"Settings",T("settings"),w-116,8,100,44,ShowSettings);
            Box(safe,"HeaderRule",18,wide?77:57,w-36,1,Palette.Line);
            Label(safe,"MatterLabel",T("matter"),wide?260:23,wide?20:70,wide?108:w-46,20,11,Palette.Muted).characterSpacing=5;
            wallet=Label(safe,"MatterValue","",wide?366:20,wide?12:86,wide?300:w-44,55,wide?32:42);
            rate=Label(safe,"Income","",wide?260:23,wide?45:140,wide?400:w-46,24,14,Palette.Accent);
            cycle=Label(safe,"Cycle","",wide?w*.49f:23,wide?27:167,wide?w*.51f-222:w-46,20,11,Palette.Muted,wide?TextAlignmentOptions.TopRight:TextAlignmentOptions.TopLeft);
            bool compact = !wide && tab != 0;
            if (compact)
            {
                Place(wallet.rectTransform,20,85,w*.50f,39);
                wallet.fontSize=28;
                Place(rate.rectTransform,w*.51f,69,w*.49f-15,37);
                rate.fontSize=12;
                Place(cycle.rectTransform,w*.51f,102,w*.49f-15,28);
            }
            float top=wide?90:compact?135:199;bodyH=h-top-135;body=Node(safe,"Main",0,top,w,bodyH);
            cosmosW=wide?w-panelWidth-16:w;
            cosmos=Node(body,"Cosmos",0,0,cosmosW,bodyH);
            Box(cosmos,"ObservationField",12,0,cosmosW-24,bodyH-149,Palette.Hex("#202232"));
            var art=Node(cosmos,"LivingObject",12,39,cosmosW-24,bodyH-224);art.pivot=new Vector2(.5f,.5f);art.anchoredPosition=new Vector2(cosmosW*.5f,-(39+(bodyH-224)*.5f));
            graphic=art.gameObject.AddComponent<CosmosGraphic>();graphic.session=root.Session;graphic.config=root.visuals;
            AddUniverseLayer(art);
            float stationWidth = Mathf.Min(cosmosW * .34f, 230);
            StationDiagram(art, art.rect.width - stationWidth - 8, 3, stationWidth, false);
            // Only the central object area accepts object pulses; controls never raycast through.
            float targetSize=Mathf.Min(cosmosW*.7f,(bodyH-218)*.8f);
            var target=Box(cosmos,"ObjectInput",(cosmosW-targetSize)*.5f,32+(bodyH-218-targetSize)*.5f,targetSize,targetSize,Palette.Alpha(Palette.Void,0),true);
            target.gameObject.AddComponent<PulseTarget>().root=root;
            formName=Label(cosmos,"FormName","",24,10,cosmosW-146,38,wide?26:21);
            Button(cosmos,"TelescopeButton",T("scope.open"),cosmosW-105,4,89,36,ShowTelescope);
            formation=Label(cosmos,"FormationStage","",25,45,cosmosW-50,36,13,Palette.Accent);
            formActionImage=null;
            if(S.form>0)formActionImage=Button(cosmos,"FormActions",S.form>=5?T("world.open"):T("actions."+B.forms[S.form].id),24,bodyH-195,cosmosW-48,44,()=>SelectTab(S.form>=5?6:3)).GetComponent<UnityEngine.UI.Image>();
            else
            {
                var first=Button(cosmos,"FirstMilestone","",24,bodyH-195,cosmosW-48,44,()=>
                {
                    if(S.Level("collector")==0)root.Session.Buy("collector",BuyMode.One,GameRoot.Utc);
                    else if(S.seed>0 && S.Accretion<1)OpenScope(S.seed-1);
                    else {selectedWorld=S.seed>0?S.seed-1:0;SelectTab(6);}
                });
                updates.Add(()=>
                {
                    bool needsCollector=S.Level("collector")==0;
                    first.interactable=!needsCollector || E.Quote(S,"collector",BuyMode.One).allowed;
                    Caption(first).text=needsCollector?F("first.collector",N(B.generators[0].firstPrice)):
                        S.seed>0?T(S.Accretion>=1?"world.settle":"first.observe"):
                        S.HasWorld(0)?T("world.open"):F("first.seed",N(B.worlds[0].seedPrice));
                });
            }
            BuildEvolution(cosmos,bodyH-143,cosmosW);
            for(int i=0;i<6;i++){numberPool.Add(Label(cosmos,"MatterFeedback"+i,"",0,0,160,40,23,Palette.Accent,TextAlignmentOptions.Center));numberAt[i]=-10;}
            panel=Node(body,"DetailPanel",wide?cosmosW+16:0,0,panelWidth,bodyH);
            numberLast = -10;
            BuildPanel();
            float pulseWidth=wide?Mathf.Min(cosmosW-48,440):w-48;float px=wide?(cosmosW-pulseWidth)*.5f:24;
            var pulse=Button(safe,"Pulse",T("pulse"),px,h-126,pulseWidth,61,()=>root.Pulse(),true);
            // Pointer pulses share the same command; keyboard Submit stays with Button.
            pulse.onClick.RemoveAllListeners();pulse.onClick.AddListener(()=>{if(EventSystem.current.currentSelectedGameObject==pulse.gameObject&&UnityEngine.InputSystem.Keyboard.current!=null&&(UnityEngine.InputSystem.Keyboard.current.spaceKey.isPressed||UnityEngine.InputSystem.Keyboard.current.enterKey.isPressed))root.Pulse();});
            pulse.gameObject.AddComponent<PulseTarget>().root=root;
            Caption(pulse).rectTransform.sizeDelta=new Vector2(pulseWidth-16,32);
            pulseValue=Label(pulse.transform,"PulseValue","",8,35,pulseWidth-16,22,12,Palette.Void,TextAlignmentOptions.Center);
            Caption(pulse).fontStyle=FontStyles.Bold;Caption(pulse).characterSpacing=3;
            float navX=wide?cosmosW+16:16,navW=wide?panelWidth:w-32;
            int[] pages = { 0, 1, 6, 4, 2 };
            string[] titles = { "tab.cosmos", "tab.growth", "world.tab", "ship.tab", "tab.atlas" };
            for (int i = 0; i < pages.Length; i++)
            {
                int index = pages[i];
                float cell = navW / pages.Length;
                var b = Button(safe, "Tab" + index, T(titles[i]), navX + cell * i, h - 55, cell - 3, 44, () => SelectTab(index));
                Caption(b).fontSize = 13;
                if (index == tab || index == 0 && tab == 3 || index == 4 && tab == 5)
                {
                    b.GetComponent<UnityEngine.UI.Image>().color = Palette.Line;
                    Box(b.transform, "Selected", 8, 38, cell - 19, 2, Palette.Accent);
                }
            }
            toast=Label(safe,"Toast","",24,top+80,cosmosW-48,28,12,Palette.Accent,TextAlignmentOptions.Center);toastUntil=0;
            lastForm=S.form;lastJournal=S.journal.Count;Refresh();
            if(reopenScope) OpenScope(scopeWorld);
            if(hadModal)
            {
                modal.SetParent(safe,false);Place(modal,0,0,w,h);
                Place((RectTransform)modal.Find("Dim"),0,0,w,h);
                var card=(RectTransform)modal.Find("Card");
                card.localScale=Vector3.one*Mathf.Min(1,(w-32)/card.rect.width,(h-32)/card.rect.height);
            }
        }
        void SelectTab(int index){tab=index;Rebuild();EventSystem.current.SetSelectedGameObject(null);}
        void BuildEvolution(Transform p,float y,float width)
        {
            Box(p,"EvolutionLine",24,y,width-48,1,Palette.Line);
            var next=Label(p,"EvolutionNext","",24,y+12,width-48,24,13,Palette.Accent);
            var conditions=Label(p,"EvolutionConditions","",24,y+37,width-48,37,11,Palette.Muted);
            var barBg=Box(p,"EvolutionProgress",24,y+80,width-48,3,Palette.Line);var bar=Box(barBg.transform,"Fill",0,0,0,3,Palette.Accent);
            int expected=S.form;var evolve=Button(p,"Evolve","",24,y+90,width-48,44,()=>{ if(expected==B.forms.Length-1) ConfirmImprint(); else root.Session.Evolve(expected,GameRoot.Utc); });
            UnityEngine.UI.Button restart = null;
            if(expected >= 4 && expected+1 < B.forms.Length)
            {
                float available = width-48;
                Place(evolve.GetComponent<RectTransform>(),24,y+90,available*.62f-4,44);
                Place(Caption(evolve).rectTransform,5,0,available*.62f-14,44);
                Caption(evolve).fontSize=12;
                restart=Button(p,"CycleChoice",T("imprint.short"),24+available*.62f,y+90,available*.38f,44,ConfirmImprint);
            }
            updates.Add(()=>
            {
                if(restart!=null) restart.interactable=root.Session.Evolution.CanImprint(S);
                if (S.form+1<B.forms.Length)
                {
                    var f=B.forms[S.form+1];
                    int worlds=B.requiredWorlds[S.form+1];
                    next.text=F("evolution.next",T(f.nameKey));
                    conditions.text=F("evolution.earned",N(S.earned),N(f.earnedRequired))+"\n"+F("evolution.wallet",N(S.wallet),N(f.price));
                    if(worlds>0) conditions.text+="   ·   "+F("world.count",S.WorldCount,worlds);
                    bool can=root.Session.Evolution.CanEvolve(S);
                    Caption(evolve).text=can?F("evolve",T(f.nameKey)):S.WorldCount<worlds?T("world.collect"):T("evolve.wait");
                    evolve.interactable=can;
                    bar.rectTransform.sizeDelta=new Vector2((width-48)*Mathf.Clamp01((float)(S.earned/f.earnedRequired)),3);
                }
                else
                {
                    next.text=T("group.horizon"); conditions.text=F("evolution.earned",N(S.earned),N(B.finalMass));
                    bar.rectTransform.sizeDelta=new Vector2((width-48)*Mathf.Clamp01((float)(S.earned/B.finalMass)),3);
                    Caption(evolve).text=T("imprint");evolve.interactable=root.Session.Evolution.CanImprint(S);
                }
            });
        }
        RectTransform ScrollPanel(out RectTransform content)
        {
            Box(panel,"PanelBackground",0,0,panelWidth,bodyH,Palette.Panel);
            var viewport=Node(panel,"Viewport",0,0,panelWidth,bodyH);viewport.gameObject.AddComponent<RectMask2D>();
            var bg=viewport.gameObject.AddComponent<UnityEngine.UI.Image>();bg.color=Palette.Alpha(Palette.Panel,0);bg.raycastTarget=true;
            content=Node(viewport,"Content",0,0,panelWidth,bodyH);var scroll=panel.gameObject.GetComponent<ScrollRect>()??panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=30;scroll.decelerationRate=.1f;
            return content;
        }
        void BuildPanel()
        {
            panelUpdates.Clear();foreach(Transform child in panel)Destroy(child.gameObject);
            panel.gameObject.SetActive(wide||tab!=0);cosmos.gameObject.SetActive(wide||tab==0);
            if(!wide&&tab==0)return;
            ScrollPanel(out var c);float y=22;
            if(tab==7)BuildRadio(c,ref y);else if(tab==6)BuildWorlds(c,ref y);else if(tab==5)BuildSurvey(c,ref y);else if(tab==4)BuildShipyard(c,ref y);else if(tab==2)BuildAtlas(c,ref y);else if(tab==0||tab==3)BuildMechanics(c,ref y);else BuildShop(c,ref y);
            c.sizeDelta=new Vector2(panelWidth,Mathf.Max(bodyH,y+24));
        }
        void BuildShop(RectTransform c,ref float y)
        {
            float inner=panelWidth-40;
            Label(c,"ShopTitle",T("shop.title"),20,y,inner,32,22);y+=40;
            var tuning=Label(c,"Resonator","",20,y,inner,42,13,Palette.Accent);y+=46;
            panelUpdates.Add(()=>{
                var g=root.Session;
                tuning.text=g.ResonatorRank==3?F("pulse.tuned",g.BurstSeconds):F("pulse.tuning",S.tunedSeries,g.NextTuning,g.BurstSeconds);
            });
            Label(c,"ShopSubtitle",T("shop.subtitle"),20,y,inner,38,12,Palette.Muted);y+=48;
            for(int i=0;i<3;i++){var m=(BuyMode)i;var b=Button(c,"BuyMode"+i,T(i==0?"buy.one":i==1?"buy.ten":"buy.max"),20+i*inner/3,y,inner/3-5,44,()=>{mode=m;BuildPanel();Refresh();});if(mode==m)b.GetComponent<UnityEngine.UI.Image>().color=Palette.Line;}y+=60;
            foreach(var g in B.generators)if(g.unlockForm<=S.form)BuildPurchase(c,g.id,g.nameKey,g.unlockForm,B.generatorCap,ref y);
            BuildPurchase(c,"amplifier","generator.amplifier",0,B.amplifierCap,ref y);
            foreach(var g in B.generators)if(g.unlockForm>S.form)BuildPurchase(c,g.id,g.nameKey,g.unlockForm,B.generatorCap,ref y);
            BuildMechanics(c,ref y);
        }
        void BuildPurchase(RectTransform c,string id,string nameKey,int unlock,int cap,ref float y)
        {
            float inner=panelWidth-40;var card=Box(c,"Purchase_"+id,20,y,inner,174,Palette.Raised).rectTransform;
            int symbol=id=="amplifier"?6:1+Array.FindIndex(B.generators,g=>g.id==id);
            Illustration(card,"Instrument",symbol,12,8,55,55,1,true);
            Label(card,"Name",T(nameKey),76,13,inner-90,26,17);
            var level=Label(card,"Level","",77,42,inner-91,20,11,Palette.Accent);
            var gain=Label(card,"Gain","",14,66,inner-28,22,12,Palette.Muted);
            var milestone=Label(card,"Milestone","",14,91,inner-28,22,11,Palette.Muted);
            var buy=Button(card,"Buy","",14,120,inner-28,44,()=>root.Session.Buy(id,mode,GameRoot.Utc));
            panelUpdates.Add(()=>
            {
                int l=id=="amplifier"?S.amplifier:S.Level(id);level.text=F("level",l,cap);var q=E.Quote(S,id,mode);
                gain.text=l==cap?F(id=="amplifier"?"gain.fullTap":"gain.fullRate",N(id=="amplifier"?E.Tap(S):E.GeneratorIncome(S,Array.Find(B.generators,g=>g.id==id)))):q.reason=="locked"?F("shop.base",N(Array.Find(B.generators,g=>g.id==id).rate)):F(id=="amplifier"?"gain.tap":"gain.passive",N(q.gain));
                int next=E.NextMilestone(l);
                milestone.text=id=="amplifier"?T("amplifier.info"):next>0?F("milestone",next,E.Milestone(next)):F("milestone.done",E.Milestone(l));
                string title=q.allowed?F("buy",q.count,N(q.price)):q.reason=="locked"?F("reason.locked",T(B.forms[unlock].nameKey)):q.reason=="funds"?F("reason.funds",N(q.price)):T("reason."+q.reason);
                Caption(buy).text=title;buy.interactable=q.allowed;
            });y+=188;
        }
        void Section(RectTransform c,string key,ref float y)
        {Box(c,"Divider",20,y,panelWidth-40,1,Palette.Line);Label(c,key,T(key),20,y+18,panelWidth-40,30,18);y+=57;}
        void BuildMechanics(RectTransform c,ref float y)
        {
            float inner=panelWidth-40;
            Section(c,"mechanics",ref y);
            if(S.form<1){Label(c,"LockedMechanics",F("reason.locked",T("form.core")),20,y,inner,40,13,Palette.Muted);y+=50;return;}
            Section(c,"orbit.title",ref y);
            Label(c,"OrbitDescription",T("orbit.description"),20,y,inner,38,12,Palette.Muted);y+=45;
            for(int i=0;i<2;i++)
            {
                int orbit=i;var b=Button(c,"Orbit"+i,T(i==0?"orbit.near":"orbit.outer"),20,y,inner,44,()=>root.Session.SetOrbit(orbit,GameRoot.Utc));y+=49;
                var preview=Label(c,"OrbitPreview"+i,"",20,y,inner,38,11,Palette.Muted);y+=43;
                var drone = Array.Find(B.generators, g => g.id == "drone");
                panelUpdates.Add(() =>
                {
                    preview.text = F("orbit.preview", N(E.GeneratorIncome(S,drone)), N(E.GeneratorIncome(S,drone,orbit:orbit)), N(E.Tap(S)), N(E.Tap(S,orbit)));
                    b.GetComponent<UnityEngine.UI.Image>().color = S.orbit == orbit ? Palette.Line : Palette.Raised;
                });
            }
            if(S.form<2){Label(c,"ProjectsLocked",F("reason.locked",T("form.ring")),20,y,inner,40,13,Palette.Muted);y+=50;return;}
            Section(c,"projects.title",ref y);
            foreach(var p in B.projects)
            {
                Label(c,"ProjectName",T(p.nameKey),20,y,inner,25,16);y+=28;
                Label(c,"ProjectEffect",F("project."+p.id+".effect",p.tapMultiplier>1?p.tapMultiplier:p.passiveMultiplier),20,y,inner,24,12,Palette.Accent);y+=27;
                var b=Button(c,"Project_"+p.id,"",20,y,inner,50,()=>root.Session.StartProject(p.id,GameRoot.PreciseUtc));y+=64;
                panelUpdates.Add(()=>{bool done=S.completedProjects.Contains(p.id),busy=!string.IsNullOrEmpty(S.activeProject);b.interactable=!done&&!busy&&S.wallet>=p.price;Caption(b).text=done?T("project.done"):S.activeProject==p.id?F("project.busy",T(p.nameKey),Localization.TimeLeft(S.projectEndUtc-GameRoot.PreciseUtc)):busy?T("project.wait"):F("project.build",N(p.price),p.seconds);});
            }
            if(S.form<3){Label(c,"ChannelsLocked",F("reason.locked",T("form.binary")),20,y,inner,40,13,Palette.Muted);y+=50;return;}
            Section(c,"channel.title",ref y);
            for(int i=0;i<3;i++)
            {
                int channel=i;var b=Button(c,"Channel"+i,T("channel."+i)+"\n"+F("channel.value",B.channelTap[i],B.channelPassive[i]),20,y,inner,63,()=>root.Session.SetChannel(channel,GameRoot.Utc));y+=72;
                panelUpdates.Add(()=>b.GetComponent<UnityEngine.UI.Image>().color=S.channel==channel?Palette.Line:Palette.Raised);
            }
            if(S.form<4){Label(c,"PulsarLocked",F("reason.locked",T("form.pulsar")),20,y,inner,40,13,Palette.Muted);y+=50;return;}
            Section(c,"charge.title",ref y);
            var charge=Label(c,"ChargeValue","",20,y,inner,28,16,Palette.Violet);y+=34;
            var discharge=Button(c,"Discharge","",20,y,inner,54,()=>root.Session.Discharge(GameRoot.Utc),true);y+=70;
            panelUpdates.Add(()=>{charge.text=F("charge.value",N(S.charge),B.chargeMax);discharge.interactable=S.charge>=B.chargeMax;Caption(discharge).text=discharge.interactable?F("discharge",N(E.DischargeYield(S))):T("discharge.wait");});
            Section(c,"imprint.title",ref y);
            var progress=Label(c,"ImprintProgress","",20,y,inner,38,13,Palette.Muted);y+=42;
            var imprint=Button(c,"Imprint",T("imprint"),20,y,inner,54,ConfirmImprint,true);y+=66;
            panelUpdates.Add(()=>{progress.text=F("imprint.progress",N(S.earned),N(B.imprintRequired));imprint.interactable=root.Session.Evolution.CanImprint(S);});
        }
        void BuildAtlas(RectTransform c,ref float y)
        {
            float inner=panelWidth-40;
            Label(c,"AtlasTitle",T("atlas.title"),20,y,inner,34,23);y+=44;
            Label(c,"AtlasSubtitle",T("atlas.subtitle"),20,y,inner,43,12,Palette.Muted);y+=58;
            BuildExposureAlbum(c,inner,ref y);
            Label(c,"Imprints",F("imprint.count",S.imprints,E.Permanent(S)),20,y,inner,40,12,Palette.Accent);y+=50;
            for(int i=0;i<B.forms.Length;i++)
            {
                var f=B.forms[i];bool discovered=S.journal.Exists(j=>j.id==f.id);
                var card=Box(c,"Atlas_"+f.id,20,y,inner,133,Palette.Raised).rectTransform;
                if(i>=5) CosmicThumbnail(card,i<7?i-5:i<9?6:7,8,5,50,48,discovered?1:.4f);
                else Illustration(card,"Specimen",i,8,6,47,45,discovered?1:.55f);
                if(i==2)Illustration(card,"Rings",5,6,20,49,15,.9f);
                if(i==3)Illustration(card,"Companion",4,33,23,26,26,.9f);
                Label(card,"Form",T(f.nameKey),59,14,inner-73,30,19);
                Label(card,"Lore",discovered?T(f.descriptionKey):F("atlas.locked",N(f.earnedRequired)),14,51,inner-28,48,13,Palette.Muted);
                Label(card,"Status",discovered?T(i==S.form?"atlas.current":"atlas.discovered"):"",14,106,inner-28,20,10,Palette.Form(i));y+=146;
            }
            Label(c,"MemoryTitle",T("memory.title"),20,y,inner,30,18);y+=36;
            for(int i=0;i<B.memorySteps.Length;i++)
            {
                int threshold=B.memorySteps[i];bool built=S.imprints>=threshold;
                Label(c,"Memory"+i,F(built?"memory.complete":"memory.next",i+1,threshold,S.imprints),20,y,inner,31,12,built?Palette.Violet:Palette.Muted);y+=34;
            }
            Label(c,"MemoryExplanation",T("memory.description"),20,y,inner,55,12,Palette.Muted);y+=70;
            Section(c,"atlas.journal",ref y);
            for(int i=S.journal.Count-1;i>=Math.Max(0,S.journal.Count-60);i--)
            {
                var j=S.journal[i];string name=j.id=="imprint"?T("journal.imprint"):T("form."+j.id);
                Label(c,"JournalEntry",F("journal.entry",j.cycle+1,name,DateTimeOffset.FromUnixTimeSeconds(j.utc).ToLocalTime().ToString("dd.MM HH:mm")),20,y,inner,42,12,Palette.Muted);y+=45;
            }
        }
        public void Refresh()
        {
            if(!initialized)return;
            if(lastForm!=S.form){Rebuild();return;}
            if(tab==2&&lastJournal!=S.journal.Count){lastJournal=S.journal.Count;BuildPanel();}
            wallet.text=N(S.wallet);rate.text=F("rate",N(root.Session.CurrentIncome));cycle.text=F("cycle",S.imprints+1,E.Permanent(S));
            var session=root.Session;
            pulseValue.text=session.BurstLeft>0?F("pulse.burst",Math.Ceiling(session.BurstLeft)):
                session.RecoveryLeft>0?F("pulse.cool",Math.Ceiling(session.RecoveryLeft)):
                E.Passive(S)>0?F("pulse.series",N(E.Tap(S)),session.Streak,GameSession.BurstPulses):F("pulse.value",N(E.Tap(S)));formName.text=T(B.forms[S.form].nameKey);
            int stage=Mathf.Min(3,Mathf.FloorToInt(graphic.FormationProgress*4));
            formation.text=F("formation.label",T("build."+B.forms[S.form].id+"."+stage));
            foreach(var u in updates)u();foreach(var u in panelUpdates)u();
        }
        public void OnPulse(double amount)
        {
            graphic.Pulse();int i;
            if(Time.unscaledTime-numberLast<.35f){i=(numberIndex+5)%6;numberAmount[i]+=amount;numberAt[i]=Time.unscaledTime;}
            else{i=numberIndex++%6;numberAmount[i]=amount;numberAt[i]=Time.unscaledTime;numberLast=Time.unscaledTime;}
            numberPool[i].text="+"+N(numberAmount[i]);
        }
        public void OnEvolved(int form)
        {
            graphic.Evolve();
            foreach(var skyLayer in graphic.GetComponentsInChildren<UniverseGraphic>(true))skyLayer.BeginAssembly();
            toast.text=T("hint."+B.forms[form].id);toastUntil=Time.unscaledTime+6;
            if(S.settings.reducedEffects)return;
            banner=Node(safe,"EvolutionMoment",cosmosW-124,wide?278:300,100,44);
            Button(banner,"Skip",T("skip"),0,0,100,44,()=>{graphic.SkipEvolution();Destroy(banner.gameObject);banner=null;});bannerUntil=Time.unscaledTime+root.visuals.evolutionSeconds;
        }
        public void OnBuilt(string id)
        {
            graphic.Burst();
            if (id == "station" || id == "world") root.Audio.Milestone();
            if (id == "world") { toast.text=T("world.settled"); toastUntil=Time.unscaledTime+4; }
        }
        public void OnDischarged(){graphic.Burst();OnPulse(E.DischargeYield(S));}
        RectTransform OpenModal(string title,string message,float height=360)
        {
            CloseModal();modal=Node(safe,"Modal",0,0,w,h);Box(modal,"Dim",0,0,w,h,Palette.Alpha(Palette.Void,.94f),true);
            float width=Mathf.Min(w-32,470);height=Mathf.Min(height,h-32);var card=Box(modal,"Card",(w-width)*.5f,(h-height)*.5f,width,height,Palette.Panel,true).rectTransform;
            card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,.5f);card.anchoredPosition=Vector2.zero;
            Illustration(card,"Seal",0,width-77,10,55,55,.8f,true);
            Label(card,"ModalTitle",title,22,22,width-111,62,23);
            Box(card,"TitleRule",22,72,width-44,1,Palette.Line);
            if(!string.IsNullOrEmpty(message))Label(card,"ModalMessage",message,22,92,width-44,height-170,14,Palette.Muted);
            return card;
        }
        void CloseModal(){if(modal!=null){Destroy(modal.gameObject);modal=null;}EventSystem.current?.SetSelectedGameObject(null);}
        public void Back(){if(HasModal)CloseModal();else if(banner!=null){Destroy(banner.gameObject);banner=null;}else if(tab!=0)SelectTab(tab==5?4:0);}
        void ConfirmImprint()
        {
            int expected=S.imprints;var card=OpenModal(T("imprint.title"),F("imprint.confirm",1+B.imprintBonus*(S.imprints+1)),440);float cw=card.rect.width;
            Button(card,"ConfirmImprint",T("imprint"),20,card.rect.height-115,cw-40,48,()=>{if(root.Session.Imprint(expected,GameRoot.Utc))CloseModal();},true);
            Button(card,"Cancel",T("cancel"),20,card.rect.height-60,cw-40,44,CloseModal);
        }
        void ConfirmReset()
        {
            var card=OpenModal(T("reset.title"),T("reset.body"),390);float cw=card.rect.width;
            Button(card,"ConfirmReset",T("reset.confirm"),20,card.rect.height-115,cw-40,48,()=>{if(root.Session.ResetProfile(GameRoot.Utc)){CloseModal();Rebuild();}},true);
            Button(card,"Cancel",T("cancel"),20,card.rect.height-60,cw-40,44,CloseModal);
        }
        public void ShowOffline(OfflineResult result)
        {
            string message=result.clockBack?T("offline.clock"):F("offline.body",Localization.TimeLeft(result.elapsed),Localization.TimeLeft(result.creditedSeconds),B.offlineEfficiency*100,N(result.income));
            if(result.projectCompleted)message+="\n\n"+T("offline.project");
            var card=OpenModal(T("offline.title"),message,430);Button(card,"OfflineOk",T("ok"),20,card.rect.height-64,card.rect.width-40,44,CloseModal,true);
        }
        public void SaveError(string error)
        {
            var card=OpenModal(T("save.error"),F("save.error.body",error),400);Button(card,"Retry",T("save.retry"),20,card.rect.height-64,card.rect.width-40,44,()=>{if(root.Session.RetrySave(GameRoot.Utc))CloseModal();},true);
        }
        public void ShowRecovery(LoadKind kind)
        {
            bool backup=kind==LoadKind.BackupAvailable;var card=OpenModal(T(backup?"save.backup":"save.corrupt"),T(backup?"save.backup.body":"save.corrupt.body"),400);
            if(backup)Button(card,"RestoreBackup",T("save.restore"),20,card.rect.height-116,card.rect.width-40,44,()=>{if(root.Session.AcceptRecovery(GameRoot.Utc)){CloseModal();ShowOffline(root.Session.Resume(GameRoot.Utc));}},true);
            Button(card,"NewProfile",T("save.new"),20,card.rect.height-63,card.rect.width-40,44,ConfirmReset);
        }
        public void ShowSettings()
        {
            var card=OpenModal(T("settings"),"",580);float cw=card.rect.width,y=86;
            SettingsToggle(card,"settings.effects",y,s=>s.reducedEffects,s=>s.reducedEffects=!s.reducedEffects);y+=58;
            SettingsToggle(card,"settings.vibration",y,s=>s.vibration,s=>s.vibration=!s.vibration);y+=58;
            SettingsToggle(card,"settings.hold",y,s=>s.holdInput,s=>s.holdInput=!s.holdInput);y+=65;
            Volume(card,"settings.music",y,true);y+=80;Volume(card,"settings.sound",y,false);y+=80;
            Button(card,"ResetProfile",T("settings.reset"),20,y,cw-40,44,ConfirmReset);
            Button(card,"SettingsClose",T("close"),20,card.rect.height-61,cw-40,44,CloseModal,true);
        }
        void SettingsToggle(RectTransform card,string key,float y,Func<PlayerSettings,bool> value,Action<PlayerSettings> change)
        {
            float cw=card.rect.width;Label(card,key,T(key),20,y+8,cw-120,43,13,Palette.Muted);
            UnityEngine.UI.Button b=null;b=Button(card,key+"Toggle",T(value(S.settings)?"settings.on":"settings.off"),cw-90,y,70,44,()=>{root.Session.Command(s=>{change(s.settings);return true;},GameRoot.Utc);Caption(b).text=T(value(S.settings)?"settings.on":"settings.off");});
        }
        void Volume(RectTransform card,string key,float y,bool music)
        {
            float cw=card.rect.width;Label(card,key,T(key),20,y,cw-40,24,13,Palette.Muted);
            var track=Box(card,key+"Slider",20,y+29,cw-40,44,Palette.Raised,true).rectTransform;var slider=track.gameObject.AddComponent<Slider>();
            var fill=Box(track,"Fill",0,0,cw-40,44,Palette.Line);fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;fill.rectTransform.offsetMin=new Vector2(0,18);fill.rectTransform.offsetMax=new Vector2(0,-18);slider.fillRect=fill.rectTransform;
            var handle=Box(track,"Handle",0,0,20,0,Palette.Accent,true);handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.anchoredPosition=Vector2.zero;handle.rectTransform.offsetMin=new Vector2(-7,11);handle.rectTransform.offsetMax=new Vector2(7,-11);slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.minValue=0;slider.maxValue=1;slider.value=music?S.settings.musicVolume:S.settings.soundVolume;
            slider.onValueChanged.AddListener(v=>root.Session.Command(s=>{if(music)s.settings.musicVolume=v;else s.settings.soundVolume=v;return true;},GameRoot.Utc));
        }
    }
}
