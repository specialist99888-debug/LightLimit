using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    public sealed partial class GameUI
    {
        static readonly Vector2[] surveyNodes = { new Vector2(.08f,.75f), new Vector2(.28f,.47f),
            new Vector2(.47f,.70f), new Vector2(.63f,.41f), new Vector2(.90f,.25f),
            new Vector2(.84f,.72f), new Vector2(.64f,.85f), new Vector2(.39f,.32f) };

        void BuildSurvey(RectTransform content, ref float y)
        {
            float inner = panelWidth - 40;
            Button(content, "BackToYard", T("survey.back"), 20, y, inner, 42, () => SelectTab(4));
            y += 52;
            Label(content, "FlightTitle", T("survey.title"), 20, y, inner, 32, 23);
            y += 39;
            const float height = 152;
            var chart = Box(content, "FlightChart", 20, y, inner, height, Palette.Void).rectTransform;
            Illustration(chart, "Nebula", 6, 0, 0, inner, height, .5f);
            var markers = new Image[surveyNodes.Length];
            Vector2 size = new Vector2(inner,height);
            for (int i = 0; i < surveyNodes.Length; i++)
            {
                Vector2 p = Vector2.Scale(surveyNodes[i],size);
                if (i > 0)
                {
                    Vector2 prev = Vector2.Scale(surveyNodes[i-1],size);
                    for (int j = 1; j < 11; j++)
                    {
                        Vector2 d = Vector2.Lerp(prev,p,j / 11f);
                        Box(chart,"Course",d.x,d.y,2,2,Palette.Muted);
                    }
                }
                markers[i] = Box(chart,"Star"+i,p.x-4,p.y-4,8,8,Palette.Accent);
                markers[i].rectTransform.pivot = new Vector2(.5f,.5f);
                markers[i].rectTransform.anchoredPosition = new Vector2(p.x,-p.y);
                markers[i].rectTransform.localRotation = Quaternion.Euler(0,0,45);
            }
            var craft = Box(chart,"Transponder",0,0,6,6,Palette.Ink).rectTransform;
            var mapLabel = Label(chart,"FlightCount","",10,8,inner-20,21,11,Palette.Accent);
            y += height + 12;
            var title = Label(content,"Destination","",20,y,inner,31,20); y += 34;
            var detail = Label(content,"Transit","",20,y,inner,76,13,Palette.Muted); y += 78;
            var action = Button(content,"SurveyCommand","",20,y,inner,46,() =>
            {
                long now = GameRoot.Utc;
                if (S.surveyArrivalUtc == 0) root.Session.DispatchSurvey(S.discoveries,now);
                else if (root.Session.ReceiveSurvey(S.discoveries,now)) root.Audio.Milestone();
            },true); y += 59;
            float archiveTop = y;
            var findings = new TMP_Text[B.surveySeconds.Length];
            for (int i = 0; i < findings.Length; i++)
            {
                findings[i] = Label(content,"Finding"+i,"",20,y,inner,58,13,Palette.Muted);
                y += 63;
            }
            panelUpdates.Add(() =>
            {
                int count = S.discoveries, total = B.surveySeconds.Length;
                int route = Mathf.Min(total-1,count);
                bool complete = count == total, flying = S.surveyArrivalUtc > 0;
                long left = Math.Max(0,S.surveyArrivalUtc - Math.Max(S.lastUtc,GameRoot.Utc));
                mapLabel.text = F("survey.chart", count, total);
                title.text = complete ? T("survey.finished") : T("survey.site."+route);
                detail.text = complete ? T("survey.catalog") : S.dock < 3 ? T("survey.locked") :
                    flying ? (left == 0 ? T("survey.return") : F("survey.remaining",Localization.TimeLeft(left))) :
                    F("survey.duration",Localization.TimeLeft(B.surveySeconds[route]));
                if (!complete && route >= 4) detail.text += "\n" + T("survey.reward."+route);
                action.gameObject.SetActive(!complete);
                action.interactable = !complete && S.dock == 3 && (!flying || left == 0);
                Caption(action).text = T(complete?"survey.logged":flying?"survey.receive":"survey.send");
                for (int i=0;i<markers.Length;i++) markers[i].color = i<=count ? Palette.Accent : i==count+1 ? Palette.Violet : Palette.Line;
                craft.gameObject.SetActive(flying);
                if (flying)
                {
                    float progress = Mathf.Clamp01(1-(float)left/B.surveySeconds[route]);
                    // The marker makes a round trip along the current survey leg.
                    var position = Vector2.Scale(Vector2.Lerp(surveyNodes[route],surveyNodes[route+1],1-Mathf.Abs(2*progress-1)),size);
                    craft.anchoredPosition = new Vector2(position.x-3,-position.y+3);
                }
                float firstFinding = complete ? archiveTop - 59 : archiveTop;
                for (int i=0;i<findings.Length;i++)
                {
                    findings[i].text = i<count ? T("survey.site."+i)+"\n"+T("survey.find."+i) : "";
                    findings[i].rectTransform.anchoredPosition = new Vector2(20, -firstFinding-i*63);
                }
                content.sizeDelta = new Vector2(panelWidth,Mathf.Max(bodyH,firstFinding + count * 63 + 24));
            });
        }
    }
}
