using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System.IO;
using System.Linq;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
[InitializeOnLoad]
public static class CompareRoom
{
    static int frames;
    static double start;
    static RenderTexture rt;
    static NightWalk visitor;
    const string RunKey="ApartmentCompare";
    static CompareRoom(){
        EditorApplication.playModeStateChanged+=state=>{
            if(!SessionState.GetBool(RunKey,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){
                visitor=Object.FindAnyObjectByType<NightWalk>();
                QualitySettings.vSyncCount=0;
                rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
                visitor.eyes.targetTexture=rt;
                RenderPipelineManager.endCameraRendering+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode) EditorApplication.Exit(0);
        };
    }
    public static void Run(){
        EditorSceneManager.OpenScene(System.Environment.GetCommandLineArgs().Contains("-originalRoom")
            ? "Assets/Apartment/NightRoom.unity" : "Assets/Nocturne/Nocturne.unity");
        SessionState.SetBool(RunKey,true);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }
    static void Tick(ScriptableRenderContext ctx,Camera cam){
        if(!visitor||cam!=visitor.eyes)return;
        frames++;
        if(frames==10)Application.targetFrameRate=-1;
        if(frames==60 || frames==240)start=Time.realtimeSinceStartupAsDouble;
        if(frames!=180 && frames!=360)return;
        var mode=frames==180?"Film":"Fast";
        Debug.Log($"BENCH {mode} 1080p {120/(Time.realtimeSinceStartupAsDouble-start):F1} fps");
        var old=RenderTexture.active;RenderTexture.active=rt;
        var img=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,1920,1080),0,0);img.Apply();
        File.WriteAllBytes("Logs/"+mode+".jpg",img.EncodeToJPG(93));
        Object.Destroy(img);RenderTexture.active=old;
        if(frames==180)visitor.SendMessage("SetQuality",true);
        else {
            RenderPipelineManager.endCameraRendering-=Tick;
            EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();
        }
    }
}
