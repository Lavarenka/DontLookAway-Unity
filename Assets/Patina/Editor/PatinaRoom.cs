using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering.HighDefinition;
using V=UnityEngine.Vector3;
public static class PatinaRoom
{
    const string P="Assets/Patina/";
    const string Scene=P+"Patina.unity";
    [MenuItem("Apartment/Open Patina")]
    public static void OpenPreview(){
        if(!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(Scene);
    }
    static Texture2D Map(string name,string type){
        var path=P+name+"_"+type+"_2k.jpg";
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        var normal=type=="nor_gl";
        if(normal && imp.textureType!=TextureImporterType.NormalMap){
            imp.textureType=TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        if(type=="arm" && (imp.sRGBTexture||!imp.isReadable)){
            imp.sRGBTexture=false;imp.isReadable=true;
            imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static Material Surface(string name,Color tint,float tile=1,float smooth=.87f){
        string file=P+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(!m){m=new Material(Shader.Find("HDRP/Lit"));AssetDatabase.CreateAsset(m,file);}
        m.SetColor("_BaseColor",tint);
        m.SetTexture("_BaseColorMap",Map(name,"diff"));
        m.SetTextureScale("_BaseColorMap",new Vector2(tile,tile));
        m.SetTexture("_NormalMap",Map(name,"nor_gl"));
        var path=P+name+"Mask.asset";
        var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!mask){
            var src=Map(name,"arm");
            var pixels=src.GetPixels32();
            for(int i=0;i<pixels.Length;i++){
                var k=pixels[i];pixels[i]=new Color32(k.b,k.r,255,(byte)(255-k.g));
            }
            mask=new Texture2D(src.width,src.height,TextureFormat.RGBA32,true,true);
            mask.SetPixels32(pixels);mask.Apply();
            EditorUtility.CompressTexture(mask,TextureFormat.BC7,TextureCompressionQuality.Normal);
            mask.Apply(false,true);
            AssetDatabase.CreateAsset(mask,path);
        }
        m.SetTexture("_MaskMap",mask);
        m.SetFloat("_NormalScale",name=="worn_cracked_plaster"?.31f:.9f);
        m.SetFloat("_SmoothnessRemapMin",.08f);
        m.SetFloat("_SmoothnessRemapMax",smooth);
        HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
        return m;
    }
    static void Prop(string n,V at,float yaw){
        var obj=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(P+n+".fbx"));
        obj.name=n;
        var r=obj.GetComponentInChildren<MeshRenderer>();
        r.sharedMaterial=Surface(n,Color.white);
        var bounds=r.bounds;
        var hit=obj.AddComponent<BoxCollider>();
        hit.center=obj.transform.InverseTransformPoint(bounds.center);
        hit.size=obj.transform.InverseTransformVector(bounds.size);
        var s=hit.size;hit.size=new V(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z));
        obj.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0)*obj.transform.rotation);
        Debug.Log("PROP "+n+" "+r.bounds);
    }
    public static void Build(){
        var scene=EditorSceneManager.OpenScene("Assets/Haunting/HauntedRoom.unity");
        Prop("vintage_grandfather_clock_01",new V(-1.85f,.003f,-3.37f),14);
        Prop("vintage_suitcase_01",new V(.89f,.003f,-3.54f),-6);
        Prop("vintage_suitcase_02",new V(1.13f,.003f,-3.11f),-22);
        GameObject.Find("Plaster").GetComponent<Renderer>().sharedMaterial=Surface("worn_cracked_plaster",new Color(.78f,.75f,.72f),1.63f,.32f);
        var glow=Object.Instantiate(GameObject.Find("Ceiling return"));
        glow.name="Moonlight on the entrance";
        glow.transform.position=new V(-.81f,1.91f,-1.85f);
        var l=glow.GetComponent<Light>();
        l.range=3.35f;
        l.intensity=6.9f;
        var oak=Surface("wood_floor_worn",new Color(.64f,.47f,.38f),1.2f,.65f);
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)){
            if(r.name=="Door"||r.name=="Panel"||r.name=="Writing desk")r.sharedMaterial=oak;
        }
        EditorSceneManager.SaveScene(scene,Scene,true);
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Scene);
    }
}
