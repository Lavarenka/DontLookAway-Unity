using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;

// Eight patterns share one atlas and one HDRP Lit draw. Fibres stay registered
// across colour, coverage, strand relief and gloss, including the frayed ends.
public static class VisitorFibres
{
    const string Dir=VisitorBuilder.Dir;
    const int Size=2048, Tile=Size/8;
    static byte B(float f)=>(byte)Clamp(f+.5f,0,255);

    static Texture2D Store(string key,Color32[] px,bool detail){
        var img=new Texture2D(Size,Size,TextureFormat.RGBA32,false,detail);
        img.SetPixels32(px);
        var path=Dir+key+".png";
        System.IO.File.WriteAllBytes(path,img.EncodeToPNG());
        Object.DestroyImmediate(img);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture=!detail;
        imp.alphaIsTransparency=!detail;
        imp.mipmapEnabled=true;
        imp.mipMapsPreserveCoverage=!detail;
        imp.alphaTestReferenceValue=.39f;
        imp.wrapMode=TextureWrapMode.Clamp;
        imp.filterMode=FilterMode.Trilinear;
        imp.anisoLevel=8; imp.mipMapBias=-.45f;
        var win=imp.GetPlatformTextureSettings("Standalone");
        win.overridden=true;win.maxTextureSize=Size;win.format=TextureImporterFormat.BC7;
        win.compressionQuality=80;
        imp.SetPlatformTextureSettings(win);imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Weave(){
        var color=new Color32[Size*Size];
        var detail=new Color32[color.Length];
        var rand=new System.Random(8283);
        float R()=>(float)rand.NextDouble();
        for(int i=0;i<detail.Length;i++)detail[i]=new Color32(128,128,128,128);
        for(int tile=0;tile<7;tile++){
            int groups=tile<3?14:tile<6?10:4;
            for(int g=0;g<groups;g++){
                float p=R()*6.28f,off=(g+.2f+.6f*R())/groups-.5f;
                float wave=3+4*R(),freq=5+13*R(),gloss=R();
                int count=tile<3?11:tile<6?8:7;
                for(int f=0;f<count;f++){
                    float root=off*209+(R()-.5f)*12;
                    float phase=6.28f*R(),strand=R(),tip=.64f+.36f*Pow(R(),.48f);
                    float width=(tile>=6?1.55f:1.18f)*(.56f+.8f*R());
                    float loose=(R()-.5f)*27;
                    for(int y=0;y<Size;y++){
                        float t=y/(Size-1f);
                        if(t>tip)break;
                        float x=128+root*(1-.36f*t*t)+wave*Sin(t*freq+p)+2.8f*Sin(21*t+phase)+loose*t;
                        float r=width*(1-.17f*t)*Clamp01((tip-t)*20);
                        float tone=(14+strand*33+10*gloss+5*Sin(t*27+phase))*(.74f+.26f*Clamp01(t*5));
                        for(int k=Max(5,(int)x-2);k<=Min(Tile-6,(int)x+2);k++){
                            float d=k-x,alpha=Clamp01(r+.55f-Abs(d));
                            if(alpha<=0)continue;
                            int id=tile*Tile+k+y*Size;
                            var old=color[id];
                            float a=alpha+old.a/255f*(1-alpha);
                            float val=Lerp(old.r,tone,alpha/a);
                            color[id]=new Color32(B(val),B(val*.962f),B(val*1.02f),B(255*a));
                            detail[id]=new Color32(128,128,B(76+65*strand+27*gloss+13*Sin(t*49+phase)),B(127.5f+Clamp(d*59,-57,57)));
                        }
                    }
                }
            }
        }
        // The last strip carries a single continuous flyaway. Keeping it
        // separate from the dense layers avoids dotted edges as mip levels change.
        for(int y=0;y<Size;y++){
            float v=(float)y/Size;
            float x0=Tile*.5f+11*Sin(24*v)+6*Sin(45*v);
            float r=Tile*(.32f-.22f*v);
            for(int x=0;x<Tile;x++){
                int i=y*Size+7*Tile+x;
                color[i]=new Color32(48,43,41,B(255*Clamp01((r-Abs(x-x0))*.21f)));
                detail[i]=new Color32(128,128,96,B(127+42*(x-x0)/r));
            }
        }
        var m=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Wraith/Hair.mat"));
        m.name="Raven";
        m.SetTexture("_BaseColorMap",Store("RavenFibres",color,false));
        m.SetTexture("_DetailMap",Store("RavenGlints",detail,true));
        m.SetTextureScale("_DetailMap",Vector2.one);
        m.SetTexture("_NormalMap",null);
        m.SetFloat("_MaterialID",2);
        m.SetFloat("_Anisotropy",.59f);
        m.SetFloat("_Metallic",0);
        m.SetFloat("_Smoothness",.292f);
        m.SetFloat("_DetailNormalScale",.94f);
        m.SetFloat("_DetailSmoothnessScale",.87f);
        m.SetFloat("_DetailAlbedoScale",0);
        m.SetFloat("_AlphaCutoff",.39f);
        m.SetFloat("_Cutoff",.39f);
        m.SetFloat("_UseShadowThreshold",1);
        m.SetFloat("_AlphaCutoffShadow",.54f);
        m.SetFloat("_EnableGeometricSpecularAA",1);
        HDMaterial.ValidateMaterial(m);
        var file=Dir+"Raven.mat";
        var oldMat=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(!oldMat){AssetDatabase.CreateAsset(m,file);return m;}
        EditorUtility.CopySerialized(m,oldMat); EditorUtility.SetDirty(oldMat); Object.DestroyImmediate(m);
        return oldMat;
    }

    public static void Bind(VisitorRig actor,GameObject locks,Transform sternum){
        actor.hair=locks.GetComponent<VisitorHair>()??locks.AddComponent<VisitorHair>();
        actor.hair.rig=actor;
        actor.hair.sternum=sternum;
        locks.GetComponent<MeshRenderer>().sharedMaterial=Weave();
    }

    [MenuItem("Apartment/Rebuild Wraith V2 hair")]
    public static void Rebuild(){
        string path=Dir+"Visitor.prefab";
        var obj=PrefabUtility.LoadPrefabContents(path);
        try{
            var actor=obj.GetComponent<VisitorRig>();
            var locks=obj.transform.Find("Hair").gameObject;
            var old=locks.GetComponent<WraithHair>();
            Transform sternum=old?old.sternum:locks.GetComponent<VisitorHair>().sternum;
            if(old)Object.DestroyImmediate(old);
            Bind(actor,locks,sternum);
            PrefabUtility.SaveAsPrefabAsset(obj,path);
        }finally{PrefabUtility.UnloadPrefabContents(obj);}
        AssetDatabase.SaveAssets();
    }
}
