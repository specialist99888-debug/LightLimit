using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace LightLimit.Editor
{
    public static class ProjectSetup
    {
        [MenuItem("LightLimit/Apply revised long cycle design")]
        public static void ApplyLongCycle()
        {
            var balance=AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/LightLimit/Data/Balance.asset");
            var fresh=ScriptableObject.CreateInstance<BalanceConfig>();EditorUtility.CopySerialized(fresh,balance);UnityEngine.Object.DestroyImmediate(fresh);EditorUtility.SetDirty(balance);
            var visuals=AssetDatabase.LoadAssetAtPath<VisualConfig>("Assets/LightLimit/Data/Visuals.asset");
            var vf=ScriptableObject.CreateInstance<VisualConfig>();EditorUtility.CopySerialized(vf,visuals);UnityEngine.Object.DestroyImmediate(vf);EditorUtility.SetDirty(visuals);AssetDatabase.SaveAssets();
        }
        [MenuItem("LightLimit/Generate main scene and configs")]
        public static void Generate()
        {
            const string data="Assets/LightLimit/Data/";
            Directory.CreateDirectory("Assets/LightLimit/Scenes");Directory.CreateDirectory(data+"Fonts");
            if(!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))TMP_PackageResourceImporter.ImportResources(true,false,false);
            AssetDatabase.Refresh();
            var balance=AssetDatabase.LoadAssetAtPath<BalanceConfig>(data+"Balance.asset");
            if(balance==null){balance=ScriptableObject.CreateInstance<BalanceConfig>();AssetDatabase.CreateAsset(balance,data+"Balance.asset");}
            var visuals=AssetDatabase.LoadAssetAtPath<VisualConfig>(data+"Visuals.asset");
            if(visuals==null){visuals=ScriptableObject.CreateInstance<VisualConfig>();AssetDatabase.CreateAsset(visuals,data+"Visuals.asset");}
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(data+"Fonts/LightLimitSans.asset");
            if(font==null)
            {
                var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
                if(source==null)throw new InvalidOperationException("TMP Essentials font was not imported");
                font=TMP_FontAsset.CreateFontAsset(source,48,6,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
                font.name="LightLimit Sans Cyrillic";AssetDatabase.CreateAsset(font,data+"Fonts/LightLimitSans.asset");
                var chars=File.ReadAllText(data+"Russian.txt")+"0123456789 /×→.,:;!?+-()%\nABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
                font.TryAddCharacters(new string(chars.Distinct().ToArray()),out string missing);
                AssetDatabase.AddObjectToAsset(font.material,font);
                foreach(var tex in font.atlasTextures)if(tex!=null&&!AssetDatabase.Contains(tex))AssetDatabase.AddObjectToAsset(tex,font);
                EditorUtility.SetDirty(font);
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var cam=new GameObject("MainCamera",typeof(Camera),typeof(AudioListener));cam.tag="MainCamera";cam.transform.position=new Vector3(0,0,-10);
            cam.GetComponent<Camera>().orthographic=true;cam.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;cam.GetComponent<Camera>().backgroundColor=Palette.Void;
            var game=new GameObject("LightLimit").AddComponent<GameRoot>();game.balance=balance;game.visuals=visuals;game.font=font;game.russian=AssetDatabase.LoadAssetAtPath<TextAsset>(data+"Russian.txt");
            const string scenePath="Assets/LightLimit/Scenes/Main.unity";
            EditorSceneManager.SaveScene(scene,scenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scenePath,true)};
            UnityEditor.PlayerSettings.companyName="LightLimit";UnityEditor.PlayerSettings.productName="Предел света";UnityEditor.PlayerSettings.bundleVersion="0.6.0";UnityEditor.PlayerSettings.Android.bundleVersionCode=6;
            UnityEditor.PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.lightlimit.game");
            UnityEditor.PlayerSettings.defaultScreenWidth=1280;UnityEditor.PlayerSettings.defaultScreenHeight=720;UnityEditor.PlayerSettings.resizableWindow=true;UnityEditor.PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            UnityEditor.PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;UnityEditor.PlayerSettings.allowedAutorotateToPortrait=true;UnityEditor.PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;UnityEditor.PlayerSettings.allowedAutorotateToLandscapeLeft=true;UnityEditor.PlayerSettings.allowedAutorotateToLandscapeRight=true;
            UnityEditor.PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;UnityEditor.PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            UnityEditor.PlayerSettings.Android.forceInternetPermission=false;
            UnityEditor.PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            settings.FindProperty("activeInputHandler").intValue=1;settings.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.vSyncCount=0;AssetDatabase.SaveAssets();
        }
        [MenuItem("LightLimit/Build Windows x64")]
        public static void BuildWindows()=>Build(BuildTarget.StandaloneWindows64,"Builds/Windows-Observations/LightLimit.exe");
        [MenuItem("LightLimit/Build Android APK")]
        public static void BuildAndroid(){EditorUserBuildSettings.buildAppBundle=false;Build(BuildTarget.Android,"Builds/Android/LightLimit-Observations.apk");}
        static void Build(BuildTarget target,string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=output,target=target,options=BuildOptions.None });
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
            Directory.CreateDirectory("Artifacts");File.WriteAllText("Artifacts/"+target+"-build.txt",report.summary.result+"\nBytes: "+report.summary.totalSize+"\nTime: "+report.summary.totalTime);
        }
    }
}
