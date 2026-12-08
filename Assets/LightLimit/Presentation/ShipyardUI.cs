using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    public sealed partial class GameUI
    {
        static readonly Texture[] stationTextures = new Texture[9];
        int shipBranch;

        void StationDiagram(RectTransform parent, float x, float y, float width, bool blueprint)
        {
            float height = width * .45f;
            var diagram = Node(parent, "StationDiagram", x, y, width, height);
            if (blueprint)
            {
                Box(diagram, "DrawingField", 0, 0, width, height, Palette.Void);
                Color grid = Palette.Alpha(Palette.Line, .24f);
                for (int i = 1; i < 12; i++)
                    Box(diagram, "Meridian", width * i / 12, 0, 1, height, grid);
                for (int i = 1; i < 6; i++)
                    Box(diagram, "Parallel", 0, height * i / 6, width, 1, grid);
            }

            // All nine plates share the same projection, so every built part fits its socket.
            var layers = new RawImage[9];
            var installed = new bool[9];
            var dockingAt = new float[9];
            bool firstFrame = true;
            for (int i = 0; i < layers.Length; i++)
            {
                if (stationTextures[i] == null) stationTextures[i] = Resources.Load<Texture>("Shipyard/Module" + i);
                layers[i] = Node(diagram, "Module" + i, 0, 0, width, height).gameObject.AddComponent<RawImage>();
                layers[i].texture = stationTextures[i];
                layers[i].raycastTarget = false;
            }
            void Render()
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    bool built = S.Modules(i / 3) > i % 3;
                    if (built && !installed[i] && !firstFrame) dockingAt[i] = Time.unscaledTime;
                    installed[i] = built;
                    float alpha = built ? 1 : blueprint ? (i / 3 == shipBranch ? .40f : .16f) : 0;
                    bool away = i == 8 && S.surveyArrivalUtc > System.Math.Max(GameRoot.Utc, S.lastUtc);
                    layers[i].enabled = alpha > 0 && !away;
                    layers[i].color = built ? Color.white : new Color(.54f, .72f, .96f, alpha);
                    float remaining = built && dockingAt[i] > 0 && !S.settings.reducedEffects
                        ? 1 - Mathf.SmoothStep(0, 1, (Time.unscaledTime - dockingAt[i]) / .85f) : 0;
                    layers[i].rectTransform.anchoredPosition = new Vector2((i / 3 == 1 ? -1 : 1) * width * .13f, height * .16f) * remaining;
                }
                firstFrame = false;
            }
            Render();
            (blueprint ? panelUpdates : updates).Add(Render);
        }

        void BuildShipyard(RectTransform content, ref float y)
        {
            float inner = panelWidth - 40;
            Label(content, "YardTitle", T("ship.title"), 20, y, inner, 33, 23);
            y += 37;
            Label(content, "YardDescription", T("ship.intro"), 20, y, inner, 38, 13, Palette.Muted);
            y += 42;
            var routes = Button(content, "Routes", T("survey.open"), 20, y, inner, 44, () => SelectTab(5));
            panelUpdates.Add(() => Caption(routes).text = S.surveyArrivalUtc == 0 ? T("survey.open") :
                T(S.surveyArrivalUtc <= System.Math.Max(GameRoot.Utc,S.lastUtc) ? "survey.arrived" : "survey.flying"));
            y += 52;
            StationDiagram(content, 20, y, inner, true);
            var count = Label(content, "InstalledCount", "", 31, y + 8, inner - 22, 20, 11, Palette.Accent);
            y += inner * .45f + 12;

            var branchButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int branch = i;
                branchButtons[i] = Button(content, "SelectBranch" + i, T("ship.branch." + i), 20 + i * inner / 3, y, inner / 3 - 3, 42,
                    () => { shipBranch = branch; Refresh(); });
            }
            y += 55;
            var part = Label(content, "NextModule", "", 20, y, inner, 30, 19);
            y += 33;
            var effect = Label(content, "BranchBenefit", "", 20, y, inner, 43, 13, Palette.Muted);
            y += 47;
            var status = Label(content, "BuildCondition", "", 20, y, inner, 33, 13, Palette.Accent);
            y += 36;
            int shownBranch = 0, shownStage = 0;
            var install = Button(content, "InstallModule", "", 20, y, inner, 48,
                () => root.Session.InstallModule(shownBranch, shownStage, GameRoot.Utc), true);
            y += 60;
            panelUpdates.Add(() =>
            {
                shownBranch = shipBranch;
                shownStage = S.Modules(shipBranch);
                int index = shipBranch * 3 + Mathf.Min(shownStage, 2);
                for (int i = 0; i < branchButtons.Length; i++)
                    branchButtons[i].GetComponent<Image>().color = i == shipBranch ? Palette.Line : Palette.Raised;
                count.text = F("ship.count", S.habitat + S.solar + S.dock);
                effect.text = F("ship.effect." + shipBranch, shipBranch == 0 ? B.habitatIncome : shipBranch == 1 ? B.solarBonus * 100 : B.dockHours);
                part.text = shownStage == 3 ? T("ship.finished." + shipBranch) : F("ship.part", shownStage + 1, T("ship.part." + index));
                string reason = root.Session.ModuleRequirement(S, shipBranch, shownStage);
                status.text = reason == "ship.needMatter" ? F(reason, N(B.modulePrices[index] - S.wallet)) :
                    reason == "ship.needForm" ? F(reason, T(B.forms[B.moduleForms[index]].nameKey)) :
                    reason == "ship.needImprints" ? F(reason, S.imprints, B.moduleImprints[index]) :
                    T(reason == "" ? "ship.ready" : reason);
                install.gameObject.SetActive(shownStage < 3);
                install.interactable = reason == "";
                Caption(install).text = shownStage == 3 ? T("ship.installed") : F("ship.build", N(B.modulePrices[index]));
            });
        }
    }
}
