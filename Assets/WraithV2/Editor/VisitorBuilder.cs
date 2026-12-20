using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering.HighDefinition;
using System.Linq;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

public sealed class VisitorImport:AssetPostprocessor{
    void OnPreprocessModel(){
        if(assetPath!=VisitorBuilder.Dir+"Visitor.fbx")return;
        var m=(ModelImporter)assetImporter;
        m.animationType=ModelImporterAnimationType.Generic;
        m.importAnimation=false;
        m.importBlendShapes=true;
        m.importNormals=ModelImporterNormals.Import;
        m.importBlendShapeNormals=ModelImporterNormals.Calculate;
        m.materialImportMode=ModelImporterMaterialImportMode.None;
    }
}
public static class VisitorBuilder{
    public const string Dir="Assets/WraithV2/",Scene=Dir+"VisitorStudio.unity";
    [MenuItem("Apartment/Open Wraith V2 studio")]
    public static void Open(){
        if(!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(Scene);
    }
    static T Save<T>(T obj,string file) where T:U{
        var old=AssetDatabase.LoadAssetAtPath<T>(Dir+file);
        if(!old){AssetDatabase.CreateAsset(obj,Dir+file);return obj;}
        EditorUtility.CopySerialized(obj,old);EditorUtility.SetDirty(old);U.DestroyImmediate(obj);return old;
    }
    static Material Source(string n)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Wraith/"+n+".mat");
    static Material Iris(){
        const int N=512;
        var t=new Texture2D(N,N,TextureFormat.RGBA32,true,false){name="Ash iris",wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp};
        var pix=new Color32[N*N];
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            float a=x*2*PI/N,r=y*PI/N;
            float striae=.5f+.2f*Sin(119*a+4*Sin(13*r+a*4))+.13f*Sin(253*a+Cos(32*r))+.15f*Sin(63*a+5*r);
            float ring=Exp(-Pow((r-.296f)/.135f,2));
            float light=(.43f+.37f*striae+.23f*ring)*SmoothStep(0,1,InverseLerp(.176f,.213f,r))*(1-SmoothStep(0,1,InverseLerp(.39f,.506f,r)));
            float vein=Pow(Max(0,Cos(39*a+Sin(r*27+8*a))),19);
            float white=SmoothStep(0,1,InverseLerp(.5f,.68f,r))*(.64f+.12f*Cos(14*a+r*3));
            pix[y*N+x]=new Color(.022f+light*.79f+white*.89f,.018f+light*.91f+white*(.77f-.25f*vein),.027f+light*.93f+white*(.72f-.18f*vein));
        }
        t.SetPixels32(pix);t.Apply();
        t=Save(t,"Iris.asset");
        var m=new Material(Source("EyeL")){name="Pale vitreous"};
        m.SetTexture("_BaseColorMap",t);m.SetTexture("_EmissiveColorMap",t);
        m.SetColor("_EmissiveColor",new Color(.033f,.055f,.064f));m.SetFloat("_Smoothness",.94f);
        HDMaterial.ValidateMaterial(m);return Save(m,"Iris.mat");
    }
    static VisitorRig Character(){
        var model=U.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Visitor.fbx"));
        var obj=new GameObject("Wraith II");
        model.transform.SetParent(obj.transform,false);
        var r=obj.AddComponent<VisitorRig>();
        var bones=model.GetComponentsInChildren<Transform>();
        Transform B(string n)=>bones.First(b=>b.name==n||b.name.StartsWith("mixamorig_"+n+"_"));
        r.hips=B("Hips");r.neck=B("Neck");r.skull=B("Head");r.waist=B("Spine");r.chest=B("Spine2");
        r.top=B("Crown");r.front=B("BrowAxis");r.jaw=B("Jaw");r.eyes=new[]{B("IrisL"),B("IrisR")};
        model.transform.rotation=Q.LookRotation(V.back,V.up)*Q.Inverse(Q.LookRotation(r.Forward,r.Up))*model.transform.rotation;
        float scale=1.61f/V.Distance(r.top.position,B("LeftToeBase").position);
        model.transform.localScale*=scale;
        V hip=r.hips.position;
        model.transform.position-=new V(hip.x,B("LeftToeBase").position.y-.006f,hip.z);
        var sides=new[]{"Left","Right"}.OrderBy(side=>B(side+"Arm").position.x).ToArray();
        r.arms=sides.Select(side=>new VisitorRig.Limb{socket=B(side+"Shoulder"),a=B(side+"Arm"),b=B(side+"ForeArm"),end=B(side+"Hand"),
            upperRoll=B("Roll"+side+"Arm"),lowerRoll=B("Roll"+side+"ForeArm"),
            digits=new[]{"Thumb","Index","Middle","Ring","Pinky"}.SelectMany(f=>Enumerable.Range(1,3).Select(i=>B(side+"Hand"+f+i))).ToArray()}).ToArray();
        r.legs=sides.Select(side=>new VisitorRig.Limb{a=B(side+"UpLeg"),b=B(side+"Leg"),end=B(side+"Foot"),toe=B(side+"ToeBase")}).ToArray();
        Material eye=Iris();
        var tongue=new Material(Source("Mouth")){name="Tongue"};
        tongue.SetColor("_BaseColor",new Color(.21f,.055f,.072f));tongue.SetFloat("_Smoothness",.54f);
        tongue=Save(tongue,"Tongue.mat");
        var skin=new Material(Source("Skin")){name="Cold hands"};
        skin.SetColor("_BaseColor",new Color(.58f,.55f,.532f));skin=Save(skin,"Hands.mat");
        foreach(var sk in model.GetComponentsInChildren<SkinnedMeshRenderer>()){
            if(sk.name=="Face")r.face=sk;
            if(sk.name=="Lashes")r.lashes=sk;
            sk.sharedMaterial=sk.name.StartsWith("Eye")?eye:sk.name=="Tongue"?tongue:sk.name=="Skin"?skin:Source(sk.name.StartsWith("Button")?"Button":sk.name);
            if(!sk.sharedMaterial)throw new System.Exception("No material "+sk.name);
            sk.updateWhenOffscreen=true;
        }
        var locks=new GameObject("Hair");locks.transform.SetParent(obj.transform,false);
        var h=r.hair=locks.AddComponent<WraithHair>();
        h.head=r.skull;h.neck=r.neck;h.chest=r.chest;h.hips=r.hips;h.crown=r.top;h.brow=r.front;h.waist=B("Waist");h.sternum=B("Sternum");
        h.shoulders=r.arms.Select(k=>k.a).ToArray();h.elbows=r.arms.Select(k=>k.b).ToArray();h.hands=r.arms.Select(k=>k.end).ToArray();
        locks.GetComponent<MeshRenderer>().sharedMaterial=Source("Hair");
        Debug.Log("RIG2 "+r.Center+" feet "+r.legs[0].end.position+" head "+r.skull.position+" shapes "+r.face.sharedMesh.blendShapeCount+" lash "+r.lashes.sharedMesh.blendShapeCount);
        PrefabUtility.SaveAsPrefabAssetAndConnect(obj,Dir+"Visitor.prefab",InteractionMode.AutomatedAction);
        return r;
    }
    public static void Build(){
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene("Assets/Patina/Patina.unity");
        var old=U.FindAnyObjectByType<HauntedRoom>();
        var cam=old.player;
        old.ghost.gameObject.SetActive(false);
        old.gameObject.SetActive(false);
        cam.enabled=false;
        cam.moon.intensity*=.21f;
        cam.cathode.intensity*=.3f;
        var dim=new Material(cam.screen.sharedMaterial){name="Standby"};
        dim.SetColor("_EmissiveColor",new Color(.043f,.084f,.11f));
        cam.screen.sharedMaterial=Save(dim,"Standby.mat");
        PrefabUtility.RecordPrefabInstancePropertyModifications(cam.screen);
        var air=cam.GetComponent<NocturneAir>();if(air)air.enabled=false;
        var stage=new GameObject("Visitor | performance lab").AddComponent<VisitorStudio>();
        stage.actor=Character();
        stage.cam=cam.eyes;stage.key=cam.torch;
        stage.cam.fieldOfView=37;
        stage.cam.transform.position=new V(.86f,1.45f,-.94f);
        stage.cam.transform.rotation=Q.identity;
        var door=GameObject.Find("Four panel oak door");
        var flat=U.Instantiate(door,stage.transform);
        flat.name="Studio wing";
        foreach(var c in flat.GetComponents<Collider>())U.DestroyImmediate(c);
        GameObjectUtility.SetStaticEditorFlags(flat,0);
        flat.GetComponent<Renderer>().lightmapIndex=-1;
        stage.door=flat;
        stage.rim=U.Instantiate(GameObject.Find("Moonlight on the entrance"),stage.transform).GetComponent<Light>();
        stage.rim.name="Cold edge";
        stage.rim.color=new Color(.55f,.74f,1);
        stage.rim.range=2.7f;
        stage.actor.transform.position=VisitorStudio.Mark;
        stage.door.transform.SetPositionAndRotation(VisitorStudio.Mark+new V(-.622f,0,0),Q.Euler(0,180,0));
        EditorSceneManager.SaveScene(scene,Scene,true);AssetDatabase.SaveAssets();
    }
}
