using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using U=UnityEngine.Object;

// Authoring only. All surface data ships as ordinary HDRP/Lit materials.
public static class PatinaSurfaces
{
    const string Root="Assets/Patina/";
    const string Dest=Root+"Surfaces/";
    const string Maps=Dest+"Maps/";
    static void Prepare()
    {
        foreach(string file in Directory.GetFiles(Maps,"*.png")){
            string path=file.Replace('\\','/');
            var t=(TextureImporter)AssetImporter.GetAtPath(path);
            if(!t.sRGBTexture && t.anisoLevel==5 && t.GetPlatformTextureSettings("Standalone").format==TextureImporterFormat.BC7)continue;
            t.textureType=TextureImporterType.Default;
            t.sRGBTexture=false;
            t.alphaIsTransparency=false;
            t.alphaSource=TextureImporterAlphaSource.FromInput;
            t.mipmapEnabled=true;
            t.filterMode=FilterMode.Trilinear;
            t.anisoLevel=5;
            t.wrapMode=TextureWrapMode.Repeat;
            t.isReadable=false;
            t.maxTextureSize=2048;
            var pc=t.GetPlatformTextureSettings("Standalone");
            pc.overridden=true;
            pc.format=TextureImporterFormat.BC7;
            pc.maxTextureSize=2048;
            pc.compressionQuality=70;
            t.SetPlatformTextureSettings(pc);
            t.SaveAndReimport();
        }
    }

    static Material Resolve(Material input,Dictionary<string,Material> cache)
    {
        string path=AssetDatabase.GetAssetPath(input);
        if(!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))return input;
        string id=Path.GetFileNameWithoutExtension(path);
        if(cache.TryGetValue(id,out var result))return result;
        if(path.StartsWith(Dest)){
            // Reapply from original assets instead of multiplying previous adjustments.
            foreach(string dir in new[]{Root+"Joinery/","Assets/Nocturne/",Root}){
                var src=AssetDatabase.LoadAssetAtPath<Material>(dir+id+".mat");
                if(src){input=src;break;}
            }
        }else if(!path.StartsWith(Root) && !path.StartsWith("Assets/Nocturne/"))return input;

        string map;
        float u,v,a,b,s,lo,hi,normal,gain=1,metal=-1,coat=0;
        void Set(string texture,float x,float y,float albedo,float relief,float gloss,
                 float min,float max,float baseNormal){
            map=texture;u=x;v=y;a=albedo;b=relief;s=gloss;lo=min;hi=max;normal=baseNormal;
        }
        switch(id){
            case "Oiled walnut": case "Polished cherry": case "Fielded oak": case "Dark bead":
                Set("Shellac",2.04f,2.04f,.63f,.65f,.67f,.29f,.88f,.66f);
                gain=id=="Fielded oak"?1.08f:1.17f;
                coat=id=="Polished cherry"?.18f:.078f;
                break;
            case "CoffeeTable_01": case "vintage_wooden_drawer_01": case "ClassicNightstand_01":
            case "drawer_cabinet": case "GothicCabinet_01": case "Rockingchair_01":
            case "vintage_grandfather_clock_01": case "Moulding": case "Oak":
                Set("Shellac",4,4,.53f,.46f,.48f,.22f,.785f,.73f);
                coat=.07f;
                gain=1.11f;
                break;
            case "Old brass": case "Antique bronze": case "Gilt tooling": case "Brass":
                Set("Etched",4.8f,4.8f,.81f,.59f,.54f,.42f,id=="Antique bronze"?.59f:.735f,.56f);
                metal=id=="Antique bronze"?.74f:.87f;
                gain=1.17f;
                break;
            case "Chandelier_02": case "desk_lamp_arm_01": case "Tarnish":
                Set("Etched",3,3,.43f,.31f,.37f,.24f,.87f,.73f);
                break;
            case "Oxblood wool": case "Braided edging":
                Set("Merino",2.36f,2.36f,.97f,.84f,.47f,.14f,.48f,.73f);
                gain=1.12f;
                break;
            case "Brocade":
                Set("Damask",1.45f,3.5f,.79f,.61f,.35f,.113f,.4f,.61f);
                gain=1.12f;
                break;
            case "ArmChair_01":
                Set("Flax",9,9,.65f,.52f,.4f,.12f,.5f,.47f);
                break;
            case "Sofa_01":
                Set("Flax",10,10,.85f,.83f,.53f,.115f,.57f,.76f);
                break;
            case "Woven": case "Bookcloth":
                Set("Flax",6,6,.73f,.82f,.36f,.08f,.32f,.85f);
                break;
            case "Pine leather": case "vintage_suitcase_01": case "vintage_suitcase_02":
                float size=id=="Pine leather"?2.8f:5;
                Set("Morocco",size,size,.69f,.64f,.53f,.23f,.68f,.54f);
                gain=1.09f;
                break;
            case "Parquet":
                Set("Footfall",1,1,.78f,.67f,.75f,.22f,.88f,.9f);
                coat=.055f;
                break;
            case "Paper8.00": case "Paper7.60": case "Paper4.00": case "Paper1.30":
                Set("Sizing",1,1,.84f,.56f,.33f,.09f,.44f,.68f);
                break;
            default:return input;
        }
        var packed=AssetDatabase.LoadAssetAtPath<Texture2D>(Maps+map+".png");
        if(!packed)throw new FileNotFoundException(map);
        string fileName=Dest+id+".mat";
        result=AssetDatabase.LoadAssetAtPath<Material>(fileName);
        if(!result){
            result=new Material(input);
            AssetDatabase.CreateAsset(result,fileName);
        }else result.CopyPropertiesFromMaterial(input);
        void F(string key,float value)=>result.SetFloat(key,value);
        result.name=id;
        result.SetTexture("_DetailMap",packed);
        result.SetTextureScale("_DetailMap",new Vector2(u,v));
        F("_LinkDetailsWithBase",0);
        F("_DetailAlbedoScale",a);
        F("_DetailNormalScale",b);
        F("_DetailSmoothnessScale",s);
        F("_NormalScale",normal);
        F("_SmoothnessRemapMin",lo);
        F("_SmoothnessRemapMax",hi);
        if(!result.GetTexture("_MaskMap"))F("_Smoothness",metal>=0?hi:lo);
        if(metal>=0)F("_Metallic",metal);
        F("_CoatMask",coat);
        F("_EnableGeometricSpecularAA",1);
        F("_SpecularAAScreenSpaceVariance",.08f);
        F("_SpecularAAThreshold",.17f);
        var tint=result.GetColor("_BaseColor");
        result.SetColor("_BaseColor",new Color(Mathf.Min(1,tint.r*gain),Mathf.Min(1,tint.g*gain),Mathf.Min(1,tint.b*gain),tint.a));
        HDMaterial.ValidateMaterial(result);
        if(!result.IsKeywordEnabled("_DETAIL_MAP"))throw new InvalidOperationException("No detail on "+id);
        EditorUtility.SetDirty(result);
        cache.Add(id,result);
        return result;
    }

    public static void Apply(){
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||
            !EditorUtility.DisplayDialog("Patina","Обновить материалы и тени гостиной?","Обновить","Отмена")))return;
        var scene=EditorSceneManager.OpenScene(Root+"Patina.unity");
        Prepare();
        var cache=new Dictionary<string,Material>();
        int count=0;
        foreach(var r in U.FindObjectsByType<MeshRenderer>()){
            if(r.gameObject.scene!=scene || r.GetComponentInParent<NightWalk>())continue;
            var mats=r.sharedMaterials;
            bool changed=false;
            for(int i=0;i<mats.Length;i++){
                if(!mats[i])continue;
                var next=Resolve(mats[i],cache);
                if(next==mats[i])continue;
                mats[i]=next;
                changed=true;
            }
            if(changed){
                r.sharedMaterials=mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                count++;
            }
        }
        Debug.Log("SURFACE materials="+cache.Count+" assigned="+count+" "+string.Join(", ",cache.Keys));
        PatinaLighting.VolumeSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }
}
