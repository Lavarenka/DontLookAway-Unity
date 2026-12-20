using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Linq;
using U=UnityEngine.Object;

// Flatten the staged IK and facial performance into editable Generic clips.
// Use the door edge as origin. Translation lives on the pelvis, not on the player.
public static class VisitorClips{
    const string Dir=VisitorBuilder.Dir;
    [MenuItem("Apartment/Bake Wraith V2 performances")]
    public static void Bake(){
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||
            !EditorUtility.DisplayDialog("Wraith II","Перезаписать три клипа из студии Wraith II?","Записать","Отмена")))return;
        var scene=EditorSceneManager.OpenScene(VisitorBuilder.Scene);
        var stage=U.FindAnyObjectByType<VisitorStudio>();
        var actor=stage.actor;
        actor.Initialize();
        var names=new[]{"AtTheDoor","Recognition","Brace"};
        var lengths=new[]{192,168,150};
        for(int i=0;i<3;i++){
            stage.shot=i;
            var rec=new GameObjectRecorder(actor.gameObject);
            foreach(var bone in actor.hips.GetComponentsInChildren<Transform>())rec.BindComponent(bone);
            foreach(var sk in new[]{actor.face,actor.lashes}){
                var path=AnimationUtility.CalculateTransformPath(sk.transform,actor.transform);
                for(int j=0;j<sk.sharedMesh.blendShapeCount;j++){
                    rec.Bind(EditorCurveBinding.FloatCurve(path,typeof(SkinnedMeshRenderer),"blendShape."+sk.sharedMesh.GetBlendShapeName(j)));
                }
            }
            for(int f=0;f<=lengths[i]+1;f++){
                stage.time=Mathf.Min(f,lengths[i])/30f;stage.Evaluate();
                actor.hips.position+=actor.transform.position-VisitorStudio.Mark;
                rec.TakeSnapshot(f==0?0:1f/30);
            }
            string file=Dir+names[i]+".anim";
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
            bool create=!clip;
            if(create)clip=new AnimationClip{name=names[i]};
            rec.SaveToClip(clip,30,new CurveFilterOptions{
                keyframeReduction=true,unrollRotation=true,
                positionError=.0006f,rotationError=.002f,scaleError=.01f,floatError=.04f
            });
            // Leave fixed scales and unused facial channels to the prefab.
            var fixedChannels=AnimationUtility.GetCurveBindings(clip).Where(b=>{
                if(b.type==typeof(Transform))return b.propertyName.Contains("Scale");
                var keys=AnimationUtility.GetEditorCurve(clip,b).keys;
                return keys.Length>0 && keys.All(k=>Mathf.Abs(k.value-keys[0].value)<1e-7f)
                    && (b.type!=typeof(SkinnedMeshRenderer)||Mathf.Abs(keys[0].value)<1e-6f);
            }).ToArray();
            AnimationUtility.SetEditorCurves(clip,fixedChannels,new AnimationCurve[fixedChannels.Length]);
            clip.EnsureQuaternionContinuity();
            if(create)AssetDatabase.CreateAsset(clip,file);
            EditorUtility.SetDirty(clip);
            float maxError=0;float faceError=0;
            var probe=U.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Visitor.prefab")).GetComponent<VisitorRig>();
            probe.transform.position=VisitorStudio.Mark;
            for(int f=0;f<=lengths[i];f++){
                stage.time=f/30f;stage.Evaluate();
                clip.SampleAnimation(probe.gameObject,stage.time);
                maxError=Mathf.Max(maxError,Vector3.Distance(actor.Center,probe.Center),Vector3.Distance(actor.arms[1].end.position,probe.arms[1].end.position));
                for(int j=0;j<actor.face.sharedMesh.blendShapeCount;j++)faceError=Mathf.Max(faceError,Mathf.Abs(actor.face.GetBlendShapeWeight(j)-probe.face.GetBlendShapeWeight(j)));
            }
            U.DestroyImmediate(probe.gameObject);
            Debug.Log("V2 clip "+clip.name+" length "+clip.length+" channels "+AnimationUtility.GetCurveBindings(clip).Length+" error(m) "+maxError+" face "+faceError);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(VisitorBuilder.Scene);
    }
}
