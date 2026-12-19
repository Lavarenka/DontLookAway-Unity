using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using V=UnityEngine.Vector3;
using HD=UnityEngine.Rendering.HighDefinition.HDAdditionalLightData;

public static class PatinaLighting
{
    const string Folder="Assets/Patina/";
    const string Scene=Folder+"Patina.unity";
    const string Data=Folder+"Interior/";
    static Light Find(string name)=>GameObject.Find(name).GetComponent<Light>();
    static HD Setup(Light l, float energy, float radius, float fog, int resolution=0)
    {
        var hd=l.GetComponent<HD>();
        l.intensity=energy;l.shapeRadius=radius;
        hd.volumetricDimmer=fog;
        if(resolution>0){
            hd.SetShadowResolutionOverride(true);
            hd.SetShadowResolution(resolution);
            hd.normalBias=.38f;
            hd.slopeBias=.46f;
            hd.SetPCSSParams(16,32,.008f,1);
        }
        return hd;
    }
    static void Mixed(Light l,float strength)
    {
        l.lightmapBakeType=LightmapBakeType.Mixed;
        l.bounceIntensity=strength;
    }
    internal static void VolumeSettings()
    {
        var volume=Object.FindAnyObjectByType<Volume>();
        string dest=Data+"Interior.asset";
        if(!File.Exists(dest))AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(volume.sharedProfile),dest);
        var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(dest);
        volume.sharedProfile=p;
        p.TryGet<IndirectLightingController>(out var indirect);
        indirect.indirectDiffuseLightingMultiplier.Override(1.28f);
        indirect.reflectionLightingMultiplier.Override(.88f);
        p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao);
        ao.intensity.Override(1.82f);ao.radius.Override(.32f);
        ao.directLightingStrength.Override(.29f);
        p.TryGet<ContactShadows>(out var contact);
        contact.length.Override(.167f);contact.maxDistance.Override(8f);
        contact.fadeDistance.Override(2f);contact.opacity.Override(.91f);
        contact.rayBias.Override(.14f);
        contact.distanceScaleFactor.Override(.24f);contact.thicknessScale.Override(.145f);
        p.TryGet<Fog>(out var fog);
        fog.meanFreePath.Override(31f);
        fog.depthExtent.Override(12f);fog.anisotropy.Override(.38f);
        p.TryGet<Exposure>(out var exposure);
        exposure.fixedExposure.Override(-.41f);
        foreach(var effect in p.components)EditorUtility.SetDirty(effect);
        EditorUtility.SetDirty(p);
    }
    static void Lamps()
    {
        var moon=Find("Moon");
        Setup(moon,1840,.079f,1.64f,2048);
        Mixed(moon,1.72f);
        var tv=Find("Picture tube");
        Setup(tv,34,.114f,.85f,1024);
        tv.transform.position=new V(-.45f,1.29f,2.815f);
        tv.transform.LookAt(new V(-.65f,1.01f,.16f));
        tv.innerSpotAngle=69;tv.spotAngle=137;
        tv.range=5.8f;
        tv.color=new Color(.54f,.75f,1);
        Mixed(tv,1.45f);
        var candle=Find("Wick");
        Setup(candle,5.15f,.022f,.54f,512);
        candle.color=new Color(1,.613f,.296f);
        Mixed(candle,1.25f);
        var torch=Find("Torch");
        Setup(torch,11.5f,.033f,.69f,1536);
        torch.spotAngle=51;torch.innerSpotAngle=15;
        torch.shadowNearPlane=.055f;
        // Low frequency fill for dynamic actors and for surfaces without UV2.
        void Return(string key,float power,float radius=.23f)
        {
            var hd=Setup(Find(key),power,radius,.035f);
            hd.affectSpecular=false;
        }
        Return("Window return",11.3f);
        Return("Ceiling return",5.4f);
        Return("Canvas return",2.35f);
        Return("Door return",5.2f);
        var hall=Find("Door return");
        hall.transform.position=new V(.39f,.87f,-2.67f);
        hall.range=3.45f;
        hall.color=new Color(1,.57f,.33f);
        Return("Moonlight on the entrance",8.3f);
        var rim=Find("Moonlight on the entrance");
        rim.transform.position=new V(-1.08f,2.07f,-2.16f);
        rim.range=3.95f;rim.color=new Color(.56f,.72f,1);
        rim.GetComponent<HD>().affectSpecular=true;
        Return("Screen return",2.15f);
        Return("Phosphor spill",4.6f);
        Find("Phosphor spill").transform.position=new V(-.45f,1.67f,3.31f);
        foreach(var lamp in Object.FindObjectsByType<Light>())
            if(lamp.name=="Under the door")lamp.enabled=false;
        // Single strip instead of three pools of light.
        var slit=GameObject.Find("Threshold");
        var panel=new GameObject("Hall spill");
        panel.transform.SetParent(slit.transform.parent);
        panel.transform.position=new V(-.45f,.045f,-3.67f);
        panel.transform.rotation=Quaternion.Euler(17,0,0);
        var strip=panel.AddComponent<Light>();strip.type=LightType.Rectangle;
        var data=panel.AddComponent<HD>();
        strip.lightmapBakeType=LightmapBakeType.Realtime;
        strip.areaSize=new Vector2(1.14f,.027f);
        strip.range=1.72f;strip.color=new Color(1,.573f,.275f);
        strip.lightUnit=LightUnit.Lumen;strip.intensity=37;
        data.affectSpecular=false;
        data.volumetricDimmer=.12f;
        var capture=new GameObject("Room reflections");
        capture.transform.position=new V(.32f,1.54f,.01f);
        var probe=capture.AddComponent<ReflectionProbe>();
        probe.mode=ReflectionProbeMode.Baked;
        probe.resolution=256;
        probe.size=new V(8.4f,3.5f,8.35f);
        probe.boxProjection=true;probe.hdr=true;
        var extra=capture.AddComponent<HDAdditionalReflectionData>();
        extra.mode=ProbeSettings.Mode.Baked;
        extra.influenceVolume.boxSize=probe.size;extra.multiplier=.74f;
    }
    static void Geometry()
    {
        int count=0;
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if(renderer.enabled && renderer.shadowCastingMode!=ShadowCastingMode.ShadowsOnly && !renderer.GetComponentInParent<NightWalk>())
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)|StaticEditorFlags.ReflectionProbeStatic);
            if(!renderer.enabled || renderer.shadowCastingMode==ShadowCastingMode.ShadowsOnly ||
                renderer.name=="Rain" || renderer.name=="Threshold" || renderer.name=="Cathode" ||
                renderer.name=="Candlestick" || renderer.GetComponentInParent<NightWalk>() ||
                !renderer.sharedMaterial || renderer.sharedMaterial.shader.name!="HDRP/Lit")continue;
            var mf=renderer.GetComponent<MeshFilter>();
            if(!mf || !mf.sharedMesh || renderer.bounds.size.magnitude<.105f)continue;
            var mesh=mf.sharedMesh;
            var flags=GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,flags|StaticEditorFlags.ContributeGI);
            renderer.receiveGI=ReceiveGI.Lightmaps;
            bool mapped=mesh.HasVertexAttribute(VertexAttribute.TexCoord1);
            bool sheet=mesh.name.StartsWith("Drape") || mesh.name.StartsWith("Pillow") || mesh.name=="Thrown velvet" || mesh.name=="Folded velvet throw";
            // Small decorative meshes use probes. Never cache a duplicate of a regenerated mesh.
            if(!mapped && !sheet && !AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/Patina/Joinery/") &&
                renderer.bounds.size.magnitude>.6f && mesh.vertexCount<24000 &&
                !renderer.name.Contains("leaves") && renderer.name!="PlugLead"){
                // Preserve the shared FBX and its UVs in the other scenes.
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long id);
                string file=Data+guid+"-"+id+".asset";
                var copy=AssetDatabase.LoadAssetAtPath<Mesh>(file);
                if(!copy){
                    copy=Object.Instantiate(mesh);
                    copy.name=mesh.name;
                    Unwrapping.GenerateSecondaryUVSet(copy);
                    AssetDatabase.CreateAsset(copy,file);
                }
                mf.sharedMesh=copy;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                mapped=copy.HasVertexAttribute(VertexAttribute.TexCoord1);
            }
            renderer.scaleInLightmap=mapped||sheet?1f:0;
            renderer.stitchLightmapSeams=true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            if(renderer.scaleInLightmap>0)count++;
        }
        Debug.Log("BAKE surfaces "+count);
    }
    public static void FinishLighting()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!=Scene)throw new System.InvalidOperationException("Open Patina first.");
        var rig=Find("Picture tube").gameObject;
        if(!rig.TryGetComponent<PatinaLightResponse>(out var response))response=rig.AddComponent<PatinaLightResponse>();
        response.player=Object.FindAnyObjectByType<NightWalk>();
        response.wick=Find("Wick");
        response.wall=Find("Phosphor spill");
        response.spill=Find("Screen return");
        response.wall.intensity=5.6f;
        response.spill.intensity=2.4f;
        response.wall.color=new Color(.46f,.71f,1);
        // HDRP generates a transient, editor-only probe ID map with an embedded
        // MonoScript which 6000.7.1 cannot deserialize after reload. The baked
        // cubemap is stored on the probe. HDRP recreates the index on the next bake.
        foreach(var go in scene.GetRootGameObjects()){
            if(go.name!="SceneIDMap" || (go.hideFlags&HideFlags.DontSaveInBuild)==0 ||
                go.transform.childCount!=0 || go.GetComponents<Component>().Length!=2)continue;
            var entry=go.GetComponents<Component>()[1];
            if(!entry || entry.GetType().Name=="SceneObjectIDMapSceneAsset")Object.DestroyImmediate(go);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
    [MenuItem("Apartment/Bake Patina lighting")]
    public static void Bake()
    {
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||
            !EditorUtility.DisplayDialog("Patina","Повторно рассчитать освещение сцены Patina?","Запечь","Отмена")))return;
        var scene=EditorSceneManager.OpenScene(Scene);
        if(!AssetDatabase.IsValidFolder(Data.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/Patina","Interior");
        if(!GameObject.Find("Hall spill"))Lamps();
        VolumeSettings();
        Geometry();
        var config=AssetDatabase.LoadAssetAtPath<LightingSettings>(Data+"Room.lighting");
        if(!config){
            config=new LightingSettings();
            AssetDatabase.CreateAsset(config,Data+"Room.lighting");
        }
        config.bakedGI=true;
        #pragma warning disable CS0618
        config.lightmapper=LightingSettings.Lightmapper.ProgressiveCPU;
        #pragma warning restore CS0618
        config.mixedBakeMode=MixedLightingMode.IndirectOnly;
        config.directionalityMode=LightmapsMode.NonDirectional;
        config.lightmapMaxSize=2048;
        config.lightmapResolution=17;
        config.lightmapPadding=4;
        config.indirectSampleCount=144;
        config.directSampleCount=24;
        config.environmentSampleCount=16;
        config.maxBounces=3;
        config.ao=true;config.aoMaxDistance=.36f;config.aoExponentIndirect=.84f;config.aoExponentDirect=0;
        Lightmapping.lightingSettings=config;
        EditorUtility.SetDirty(config);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        bool ok=Lightmapping.Bake();
        Debug.Log("BAKE result "+ok+" maps "+LightmapSettings.lightmaps.Length);
        if(!ok || LightmapSettings.lightmaps.Length==0)throw new System.Exception("No baked lighting");
        FinishLighting();
        AssetDatabase.SaveAssets();
    }
}
