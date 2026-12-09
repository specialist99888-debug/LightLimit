using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    public sealed partial class GameUI
    {
        RadioLink radio;
        int regionIndex,selectedMessage,selectedPlate=-1;
        bool clanPage;
        TMP_InputField draft;
        readonly string[] regions={"Европа","Азия","Америка","Африка","Океания"};
        readonly string[] channels={"world","region","clan"};
        static readonly string[] PlateKeys={"lens","comet","galaxy"};
        void RadioChanged(string op)
        {
            if(tab!=7)return;
            if(op=="post" && draft)draft.text="";
            if(op=="connect"||op=="disconnect"||op=="create"||op=="join"||op=="leave")
            {
                selectedMessage=0;selectedPlate=-1;
                if(op=="create"||op=="join")clanPage=true;
                SelectTab(7);
            }
            else Refresh();
        }
        TMP_InputField Entry(RectTransform parent,string id,string placeholder,string value,float x,float y,float width,int limit)
        {
            var box=Box(parent,id,x,y,width,43,Palette.Void,true);
            var view=Node(box.transform,"TextArea",9,1,width-18,40);view.gameObject.AddComponent<RectMask2D>();
            var hint=Label(view,"Placeholder",placeholder,0,0,width-18,40,14,Palette.Muted,TextAlignmentOptions.MidlineLeft);
            var edit=Label(view,"Text","",0,0,width-18,40,14,Palette.Ink,TextAlignmentOptions.MidlineLeft);
            edit.richText=false;
            var input=box.gameObject.AddComponent<TMP_InputField>();input.targetGraphic=box;input.textViewport=view;
            input.textComponent=(TextMeshProUGUI)edit;input.placeholder=hint;input.richText=false;
            input.lineType=TMP_InputField.LineType.SingleLine;input.pointSize=14;input.characterLimit=limit;input.text=value;
            return input;
        }
        RawImage ObservationPlate(RectTransform c,string id,float y,float width,float height)
        {
            var photo=Node(c,id,20,y,width,height).gameObject.AddComponent<RawImage>();
            photo.texture=Resources.Load<Texture2D>("DeepSpace/RadioPlates");photo.raycastTarget=false;
            return photo;
        }
        static void Expose(RawImage image,int plate,float brightness)
        {
            float aspect=image.rectTransform.rect.width/image.rectTransform.rect.height;
            float fraction=Mathf.Min(1,aspect/3);
            image.uvRect=new Rect((1-fraction)*.5f,(2-plate)/3f+.001f,fraction,1f/3-.002f);
            image.color=new Color(brightness,brightness,brightness,1);
        }
        int personalPlate=-1;
        void BuildExposureAlbum(RectTransform c,float inner,ref float y)
        {
            Label(c,"AlbumTitle",T("album.title"),20,y,inner,31,20);y+=35;
            var photo=ObservationPlate(c,"PersonalExposure",y,inner,134);y+=141;
            var label=Label(c,"AlbumStatus","",20,y,inner,42,13,Palette.Accent);y+=46;
            var picks=new Button[3];
            for(int i=0;i<3;i++)
            {
                int k=i;float col=inner/3;
                picks[i]=Button(c,"Photo"+i,T("radio."+PlateKeys[i]),20+i*col,y,col-3,41,()=>{personalPlate=k;Refresh();});
                Caption(picks[i]).fontSize=12;
            }
            y+=52;
            panelUpdates.Add(()=>{
                int rank=root.Session.ResonatorRank, index=personalPlate<0?Mathf.Max(0,rank-1):Mathf.Clamp(personalPlate,0,Mathf.Max(0,rank-1));
                Expose(photo,index,rank>0?1:.13f+.09f*S.tunedSeries);
                label.text=rank==3?T("album.complete"):F("album.next",S.tunedSeries,root.Session.NextTuning);
                for(int i=0;i<3;i++){picks[i].interactable=i<rank;picks[i].GetComponent<Image>().color=i==index&&rank>0?Palette.Line:Palette.Raised;}
            });
        }
        void BuildRadio(RectTransform c,ref float y)
        {
            if(!radio){radio=gameObject.AddComponent<RadioLink>();radio.Changed+=RadioChanged;}
            float inner=panelWidth-40;
            Label(c,"RadioTitle",T("radio.title"),20,y,inner,31,24);y+=36;
            var status=Label(c,"LinkStatus","",20,y,inner,42,12,Palette.Accent);status.richText=false;y+=44;
            panelUpdates.Add(()=>status.text=radio.Notice!=""?radio.Notice:radio.State==null?T("radio.local"):
                F("radio.identity",radio.State.name,radio.State.pilot,radio.State.region));
            if(radio.State==null)
            {
                var background=ObservationPlate(c,"RadioSky",y,inner,116);Expose(background,1,.43f);
                var preview=Node(c,"StationPlan",20,y,inner,116).gameObject.AddComponent<BeaconGraphic>();
                preview.units=15;preview.animate=!S.settings.reducedEffects;y+=124;
                Label(c,"CommsHelp",T("radio.intro"),20,y,inner,55,14,Palette.Muted);y+=59;
                Label(c,"AddressLabel",T("radio.address"),20,y,inner,22,12,Palette.Accent);y+=22;
                var address=Entry(c,"ServerAddress","https://",radio.Address,20,y,inner,180);y+=49;
                Label(c,"CallsignLabel",T("radio.callsign"),20,y,inner,22,12,Palette.Accent);y+=22;
                var nickname=Entry(c,"PilotName",T("radio.nickname"),"",20,y,inner,20);y+=49;
                var region=Button(c,"SelectRegion","",20,y,inner,42,()=>{regionIndex=(regionIndex+1)%regions.Length;Refresh();});y+=48;
                var connect=Button(c,"Connect",T("radio.connect"),20,y,inner,46,()=>radio.Connect(address.text,nickname.text,regions[regionIndex]),true);y+=54;
                panelUpdates.Add(()=>{Caption(region).text=F("radio.region",regions[regionIndex]);connect.interactable=!radio.Busy;});
                return;
            }
            var chat=Button(c,"ChatTab",T("radio.air"),20,y,inner*.5f-3,42,()=>{clanPage=false;SelectTab(7);});
            var clan=Button(c,"ClanTab",T("radio.clans"),23+inner*.5f,y,inner*.5f-3,42,()=>{clanPage=true;SelectTab(7);});
            (clanPage?clan:chat).GetComponent<Image>().color=Palette.Line;y+=54;
            if(clanPage)BuildClan(c,inner,ref y);else BuildChannel(c,inner,ref y);
            var exit=Button(c,"RadioExit",T("radio.disconnect"),20,y,inner,42,radio.Disconnect);y+=50;
            panelUpdates.Add(()=>exit.interactable=!radio.Busy);
        }
        void BuildChannel(RectTransform c,float inner,ref float y)
        {
            var buttons=new Button[channels.Length];
            for(int i=0;i<channels.Length;i++)
            {
                string key=channels[i];float cell=inner/3;
                buttons[i]=Button(c,"Channel_"+key,T(key=="region"?"radio.regionTab":"radio."+key),20+i*cell,y,cell-3,41,()=>{selectedMessage=0;radio.SelectChannel(key);});
            }
            y+=49;
            var input=Entry(c,"Message",T("radio.message"),"",20,y,inner,160);draft=input;y+=48;
            Button(c,"SendMessage",T("radio.send"),20,y,inner,42,()=>{if(input.text.Trim().Length>0)radio.Act("post",input.text);},true);y+=49;
            var line=Label(c,"FeedCaption",T("radio.feed"),20,y,inner,26,13,Palette.Accent);y+=30;
            float feedStart=y;
            var rows=new Button[6];var texts=new TMP_Text[rows.Length];
            for(int j=0;j<rows.Length;j++)
            {
                int offset=j;
                rows[j]=Button(c,"Packet"+j,"",20,y,inner,96,()=>{
                    var list=radio.State.messages;
                    if(offset<list.Length){var msg=list[list.Length-1-offset];selectedMessage=msg.author==radio.State.pilot?0:msg.id;}
                    Refresh();
                });
                texts[j]=Caption(rows[j]);texts[j].richText=false;texts[j].fontSize=13;texts[j].alignment=TextAlignmentOptions.MidlineLeft;
                y+=99;
            }
            var mute=Button(c,"Mute",T("radio.mute"),20,y,inner*.5f-3,42,()=>radio.Act("mute","",selectedMessage));
            var flag=Button(c,"Report",T("radio.report"),23+inner*.5f,y,inner*.5f-3,42,()=>radio.Act("report","",selectedMessage));y+=50;
            panelUpdates.Add(()=>{
                var state=radio.State;if(state==null)return;
                for(int i=0;i<buttons.Length;i++){buttons[i].interactable=!radio.Busy&&(i!=2||state.clan!="");buttons[i].GetComponent<Image>().color=channels[i]==state.channel?Palette.Line:Palette.Raised;}
                var list=state.messages;bool selected=false;
                line.text=T(list.Length==0?"radio.quiet":"radio.feed");
                for(int j=0;j<rows.Length;j++)
                {
                    bool exists=j<list.Length;rows[j].gameObject.SetActive(exists);if(!exists)continue;
                    var m=list[list.Length-1-j];bool chosen=m.id==selectedMessage;selected|=chosen;
                    texts[j].text=m.name+" #"+m.author+"\n"+m.body;
                    rows[j].GetComponent<Image>().color=chosen?Palette.Line:Palette.Raised;
                }
                mute.gameObject.SetActive(selected);flag.gameObject.SetActive(selected);
                float bottom=feedStart+Mathf.Min(list.Length,rows.Length)*99;
                Place(mute.GetComponent<RectTransform>(),20,bottom,inner*.5f-3,42);
                Place(flag.GetComponent<RectTransform>(),23+inner*.5f,bottom,inner*.5f-3,42);
                var exit=c.Find("RadioExit") as RectTransform;
                if(exit){float top=bottom+(selected?50:5);Place(exit,20,top,inner,42);
                    c.sizeDelta=new Vector2(panelWidth,Mathf.Max(bodyH,top+66));}
            });
        }
        void BuildClan(RectTransform c,float inner,ref float y)
        {
            var state=radio.State;
            if(string.IsNullOrEmpty(state.clan))
            {
                Label(c,"ClanGuide",T("radio.clanHelp"),20,y,inner,58,14,Palette.Muted);y+=63;
                var name=Entry(c,"ClanName",T("radio.clanName"),"",20,y,inner,24);y+=48;
                Button(c,"CreateClan",T("radio.create"),20,y,inner*.5f-3,43,()=>radio.Act("create",name.text));
                Button(c,"JoinClan",T("radio.join"),23+inner*.5f,y,inner*.5f-3,43,()=>radio.Act("join",name.text),true);y+=55;
                var list=Label(c,"Clans","",20,y,inner,130,14,Palette.Accent);list.richText=false;y+=140;
                panelUpdates.Add(()=>{if(radio.State!=null)list.text=string.Join("   ·   ",radio.State.clans);});return;
            }
            var title=Label(c,"ClanName",state.clan,20,y,inner,35,23);title.richText=false;y+=37;
            var population=Label(c,"Members","",20,y,inner,25,13,Palette.Muted);y+=29;
            var exposure=ObservationPlate(c,"Exposure",y,inner,143);
            var plate=Node(c,"Array",20,y,inner,143).gameObject.AddComponent<BeaconGraphic>();plate.animate=!S.settings.reducedEffects;y+=151;
            var plan=Label(c,"Instrument","",20,y,inner,32,19);y+=35;
            var desc=Label(c,"ProjectNote","",20,y,inner,60,14,Palette.Muted);y+=64;
            var send=Button(c,"LaunchSurvey","",20,y,inner,45,()=>radio.Act("build"),true);y+=53;
            var archive=new Button[3];
            for(int i=0;i<3;i++){
                int k=i;float col=inner/3;archive[i]=Button(c,"Record"+i,T("radio."+PlateKeys[i]),20+i*col,y,col-3,44,()=>{selectedPlate=selectedPlate==k?-1:k;Refresh();});
                Caption(archive[i]).fontSize=12;
            }
            y+=55;
            Button(c,"LeaveClan",T("radio.leave"),20,y,inner,41,()=>radio.Act("leave"));y+=50;
            panelUpdates.Add(()=>{
                var st=radio.State;if(st==null)return;
                int units=st.units;int complete=units>=44?3:units>=22?2:units>=8?1:0;
                int phase=Mathf.Min(complete,2);int goal=phase==0?8:phase==1?22:44;
                plate.units=units;plate.enabled=selectedPlate<0;
                if(plate.enabled)plate.SetVerticesDirty();
                Expose(exposure,selectedPlate>=0?selectedPlate:phase,selectedPlate>=0?1:.23f+.18f*units/goal);
                population.text=F("radio.members",st.members);
                plan.text=selectedPlate>=0?T("radio."+PlateKeys[selectedPlate]):T("radio.stage"+phase);
                desc.text=selectedPlate>=0?T("radio.record"+selectedPlate):complete==3?T("radio.complete"):F("radio.progress",units,goal);
                send.interactable=complete<3 && radio.Remaining==0;
                Caption(send).text=complete==3?T("radio.done"):radio.Remaining>0?F("radio.wait",radio.Remaining):T("radio.launch");
                for(int i=0;i<3;i++){archive[i].interactable=i<complete;archive[i].GetComponent<Image>().color=i==selectedPlate?Palette.Line:Palette.Raised;}
            });
        }
    }
}
