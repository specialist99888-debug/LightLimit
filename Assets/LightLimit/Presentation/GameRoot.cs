using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace LightLimit
{
    public sealed class GameRoot : MonoBehaviour
    {
        public BalanceConfig balance; public VisualConfig visuals; public TextAsset russian; public TMP_FontAsset font;
        public GameSession Session { get; private set; }
        public GameUI UI { get; private set; }
        public GameAudio Audio { get; private set; }
        public static long Utc => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public static double PreciseUtc => (DateTime.UtcNow - new DateTime(1970,1,1)).TotalSeconds;
        bool paused; double refresh; InputAction pulseAction,backAction;
        void Awake()
        {
            #if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            float dpi=Screen.dpi;
            bool tablet=dpi>0?Mathf.Sqrt(Screen.width*Screen.width+Screen.height*Screen.height)/dpi>=6.8f:Mathf.Min(Screen.width,Screen.height)>=1200;
            Screen.orientation=tablet?ScreenOrientation.AutoRotation:ScreenOrientation.Portrait;
            #endif
            Application.runInBackground=true;
            string directory=Application.persistentDataPath;
            #if UNITY_EDITOR
            directory=System.IO.Path.Combine(directory,"Editor");
            #endif
            Session=new GameSession(balance,new SaveStore(directory,balance));
            var kind=Session.Load(Utc);
            var es=FindFirstObjectByType<EventSystem>();
            if(es==null)es=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)).GetComponent<EventSystem>();
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            Audio=gameObject.AddComponent<GameAudio>();Audio.Initialize();ApplySettings();
            UI=gameObject.AddComponent<GameUI>();UI.Initialize(this,new Localization(russian));
            Session.Changed+=()=>{ApplySettings();UI.Refresh();};
            Session.Failed+=error=>UI.SaveError(error);
            Session.Pulsed+=amount=>{UI.OnPulse(amount);Audio.Tap();
                #if UNITY_ANDROID && !UNITY_EDITOR
                if(Session.State.settings.vibration) Handheld.Vibrate();
                #endif
            };
            Session.Evolved+=form=>{UI.OnEvolved(form);Audio.Milestone();};
            Session.Discharged+=()=>{UI.OnDischarged();Audio.Milestone();};
            Session.Built+=id=>UI.OnBuilt(id);
            if(kind==LoadKind.Primary||kind==LoadKind.Fresh) ShowOffline(Session.Resume(Utc));
            else UI.ShowRecovery(kind);
            pulseAction=new InputAction("Pulse",InputActionType.Button,"<Keyboard>/space");
            pulseAction.performed+=context=>{if(!UI.HasModal&&EventSystem.current.currentSelectedGameObject==null)Pulse();};pulseAction.Enable();
            backAction=new InputAction("Back",InputActionType.Button,"<Keyboard>/escape");
            backAction.performed+=context=>UI.Back();backAction.Enable();
        }
        public void ApplySettings()
        { Application.targetFrameRate=Session.State.settings.reducedEffects?visuals.reducedFrameRate:visuals.normalFrameRate; Audio?.Apply(Session.State.settings); }
        void Update()
        {
            if(paused)return;
            Session.Advance(Time.unscaledDeltaTime,PreciseUtc);
            refresh+=Time.unscaledDeltaTime;if(refresh>=.125){refresh=0;UI.Refresh();}
        }
        void OnDestroy(){pulseAction?.Dispose();backAction?.Dispose();}
        public void Pulse(){if(!paused&&!UI.HasModal)Session.Pulse(Time.unscaledTimeAsDouble);}
        void ShowOffline(OfflineResult r){if(r.elapsed>=5||r.clockBack||r.projectCompleted)UI.ShowOffline(r);}
        void OnApplicationPause(bool value)
        {
            if(Session==null)return;
            if(value&&!paused){Session.Save(Utc);Session.EndPulseSeries();paused=true;}
            else if(!value&&paused){paused=false;ShowOffline(Session.Resume(Utc));}
        }
        void OnApplicationQuit(){if(Session!=null&&!paused)Session.Save(Utc);}
    }
}
