using System;
using System.Reflection;
using UnityEditor;

public static class ViewSize
{
    public static void Set(int width,int height)
    {
        var assembly=typeof(Editor).Assembly;
        var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
        var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
        var groupEnum=assembly.GetType("UnityEditor.GameViewSizeGroupType");
        var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new[]{Enum.Parse(groupEnum,EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android ? "Android" : "Standalone")});
        var count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
        var sizeType=assembly.GetType("UnityEditor.GameViewSize");int index=-1;
        for(int i=0;i<count;i++)
        {
            var size=group.GetType().GetMethod("GetGameViewSize").Invoke(group,new object[]{i});
            if((int)sizeType.GetProperty("width").GetValue(size)==width&&(int)sizeType.GetProperty("height").GetValue(size)==height){index=i;break;}
        }
        if(index<0)
        {
            var mode=Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution");
            var size=Activator.CreateInstance(sizeType,new object[]{mode,width,height,"LightLimit "+width+"x"+height});
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});index=count;
        }
        var gameType=assembly.GetType("UnityEditor.GameView");var view=EditorWindow.GetWindow(gameType);
        gameType.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(view,index);view.Repaint();
    }
}

