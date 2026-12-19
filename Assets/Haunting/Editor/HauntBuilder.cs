using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using V=UnityEngine.Vector3;

public static class HauntBuilder
{
    const string Folder="Assets/Haunting/";
    const string Scene=Folder+"HauntedRoom.unity";
    [MenuItem("Apartment/Open Haunted Room")]
    public static void OpenPreview(){
        if(!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(Scene);
    }
    static AudioClip Load(string label)
    {
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+"Audio/"+label+".wav");
        if(!clip)throw new System.Exception("Missing "+label);
        return clip;
    }
    [MenuItem("Apartment/Rebuild Haunted Room")]
    public static void Prepare()
    {
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||
            !EditorUtility.DisplayDialog("Haunted Room","Пересобрать HauntedRoom из WraithTest? Изменения в HauntedRoom будут заменены.","Пересобрать","Отмена")))return;
        var scene=EditorSceneManager.OpenScene("Assets/Wraith/WraithTest.unity");
        var obj=new GameObject("The thing upstairs");
        var d=obj.AddComponent<HauntedRoom>();
        var p=d.player=Object.FindAnyObjectByType<NightWalk>();
        var g=d.ghost=Object.FindAnyObjectByType<WraithMotion>();
        var s=d.sound=obj.AddComponent<RoomSound>();
        p.eyes.fieldOfView=55;
        p.transform.position=new V(-1.29f,.027f,-1.64f);
        p.transform.rotation=Quaternion.Euler(0,-43,0);
        p.eyes.transform.localRotation=Quaternion.Euler(32,0,0);
        s.listener=p.eyes.transform;
        s.television=p.screen;
        s.walls=Load("Walls");s.window=Load("Window");s.snow=Load("Snow");
        s.strain=Load("Strain");s.under=Load("Under");s.nape=Load("Nape");
        s.claws=Load("Claws");s.drop=Load("Drop");s.mouth=Load("Mouth");s.after=Load("After");
        s.step=Enumerable.Range(0,3).Select(i=>Load("Step"+i)).ToArray();
        s.palm=Enumerable.Range(0,3).Select(i=>Load("Palm"+i)).ToArray();
        var l=d.bounce=new GameObject("Cold reflection").AddComponent<Light>();
        l.transform.SetParent(obj.transform);
        l.type=LightType.Point;
        var hd=l.gameObject.AddComponent<HDAdditionalLightData>();
        l.lightUnit=LightUnit.Candela;
        l.color=new Color(.65f,.82f,1);
        l.range=1.25f;
        l.shapeRadius=.063f;
        hd.volumetricDimmer=0;
        l.enabled=false;
        d.approach=g.rig.runtimeAnimatorController.animationClips.First();
        var bones=g.GetComponentsInChildren<Transform>();
        Transform Joint(string name)=>bones.First(b=>b.name.StartsWith("mixamorig_LeftHand"+name+"1_"));
        d.index=Joint("Index");d.middle=Joint("Middle");d.pinky=Joint("Pinky");
        Transform[] Pair(string part)=>new[]{"Left","Right"}.Select(side=>bones.First(b=>b.name.StartsWith("mixamorig_"+side+part+"_"))).ToArray();
        d.thighs=Pair("UpLeg");d.ankles=Pair("Foot");d.toes=Pair("ToeBase");d.knuckles=Pair("HandMiddle1");
        d.skin=g.GetComponentsInChildren<SkinnedMeshRenderer>().First(b=>b.name=="Skin");
        d.hair=g.GetComponentInChildren<WraithHair>();
        g.gameObject.SetActive(false);
        EditorSceneManager.SaveScene(scene,Scene,true);
        EditorSceneManager.OpenScene(Scene);
    }
}
