using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.HighDefinition;
using System.Linq;
using System.IO;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;

// Rebuilds the woven cotton, hem, cuffs and a seam-welded simulation grid.
// Keeps the original FBX and V1 materials intact.
public static class VisitorTailor
{
    const string Dir=VisitorBuilder.Dir;
    static T Save<T>(T value,string file) where T:U {
        string path=Dir+file;
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(value,path);return value;}
        EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);
        U.DestroyImmediate(value);return old;
    }
    static float H(int i,int j){
        unchecked{
            uint n=(uint)(i*72891+j*583417+79831);
            n=(n^(n>>16))*0x7feb352du;n=(n^(n>>15))*0x846ca68bu;
            return (n^(n>>16))*(1f/4294967295f);
        }
    }
    static float Noise(float x,float y){
        int i=FloorToInt(x),j=FloorToInt(y);x-=i;y-=j;
        x=x*x*(3-2*x);y=y*y*(3-2*y);
        return Lerp(Lerp(H(i,j),H(i+1,j),x),Lerp(H(i,j+1),H(i+1,j+1),x),y);
    }
    static float Line(float x,float width)=>Clamp01(1.45f-Abs(x)/width);
    static float Edge(float t)=>Clamp01(t)*Clamp01(t)*(3-2*Clamp01(t));
    static byte B(float t)=>(byte)Clamp(t,0,255);
    static Texture2D Store(string key,Color32[] px,int w,int h,bool detail,bool normal=false){
        var im=new Texture2D(w,h,TextureFormat.RGBA32,false,detail||normal);
        im.SetPixels32(px);string path=Dir+key+".png";
        File.WriteAllBytes(path,im.EncodeToPNG());U.DestroyImmediate(im);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture=!detail&&!normal;
        imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        imp.alphaIsTransparency=!normal&&!detail;imp.mipmapEnabled=true;
        imp.wrapModeU=TextureWrapMode.Repeat;imp.wrapModeV=detail?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
        imp.anisoLevel=8;imp.filterMode=FilterMode.Trilinear;
        var win=imp.GetPlatformTextureSettings("Standalone");
        win.overridden=true;win.maxTextureSize=w;win.format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
        win.compressionQuality=65;imp.SetPlatformTextureSettings(win);imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static Texture2D Thread(){
        const int n=512;var px=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=x*PI*.5f+.23f*Sin(y*PI/64),v=y*PI*.5f+.25f*Sin(x*PI/32);
            float over=.5f+.47f*Sin(u*.5f)*Sin(v*.5f);
            float d=over*Cos(u)+(1-over)*Cos(v);
            px[y*n+x]=new Color32(B(122+43*d+25*H(x,y)),B(128+55*(1-over)*Sin(v)),B(117+23*d),B(128+55*over*Sin(u)));
        }
        return Store("LinenWeave",px,n,n,true);
    }
    static Material Finish(string key,Texture2D threads,int kind){
        bool dress=kind==0,cuff=kind==1;
        int w=dress?2048:1024,h=dress?2048:cuff?1024:256;
        var px=new Color32[w*h];var relief=new float[px.Length];
        System.Threading.Tasks.Parallel.For(0,h,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=5},y=>{
            for(int x=0;x<w;x++){
                float u=(x+.5f)/w,t=(y+.5f)/h,v=dress?t:1-t;
                float a=2*PI*u,xx=Sin(a),zz=Cos(a);
                float broad=Noise(3.7f*xx+2*zz+13,v*10+zz);
                float wrinkle=Noise(11*xx-8*zz,v*17+zz+4*broad);
                float speck=Noise(x*.14f,y*.15f),lint=H(x,y);
                float age=.48f*broad+.29f*wrinkle+.16f*Noise(u*110,v*103)+.07f*speck;
                float water=Edge((age-.48f)*5);
                float tide=v-(dress?.106f:cuff?.095f:.13f)*(1+.87f*(wrinkle-.5f)+.91f*(broad-.5f)+.13f*speck);
                float dirt=Edge((.022f-tide)*16)*(.37f+.42f*speck)+.18f*Line(tide,.006f);
                float stain=Clamp01(.19f+.23f*water+dirt+.19f*Edge((speck-.72f)*9)*water);
                float grain=11*(lint-.5f)+11*(speck-.5f)+4*Sin(y*1.47f);
                float mottling=Noise(xx*5+zz*11+3*broad,v*22+xx*6);
                float c=206-42*age-74*stain+grain+18*(mottling-.5f);
                float red=c+14,green=c+4-14*stain,blue=c-12-28*stain;
                // Scalloped openwork, two rows of back-stitching and a faded diamond motif.
                float band=dress?.061f:cuff?.070f:.37f;
                float unit=dress?.0175f:cuff?.034f:.245f;
                float s=(v-band)/unit+(wrinkle-.5f)*.075f;
                float count=dress?52:cuff?20:39;
                float loop=Abs(Repeat(u*count,1)*2-1);
                float stitch=Edge((Sin(a*count*5)+.31f)*4);
                float diamonds=Line(Abs(s)+loop*.98f-.78f,.105f);
                float braid=Max(diamonds,Line(Abs(s)-1,.094f));
                braid=Max(braid,Line(Abs(s)-1.32f,.06f)*stitch);
                float flange=Line(Abs(s)-1.68f,.14f);
                float pin=Line(loop,.11f)*Line(s,.20f);
                float cut=Min(u,1-u),side=Abs(cut-.25f);
                float piping=Line(side,.0019f);
                if(dress){
                    float ribbon=Edge((v-.763f)*220)*Edge((.98f-v)*160);
                    piping=Max(piping,ribbon*Line(cut-.014f,.002f));
                    piping=Max(piping,Max(Line(v-.762f,.0029f),Line(v-.741f,.0021f)));
                    braid=Max(braid,ribbon*Line(cut-.010f,.0011f)*Edge(1+Sin(v*1800)));
                    braid=Max(braid,Line(v-.75f,.0018f)*stitch);
                }
                float knot=Clamp01((.82f*braid+.54f*pin)*(.87f+.22f*speck));
                float shade=1-.29f*flange-.20f*piping;
                red=Lerp(red*shade,69+grain,knot);
                green=Lerp(green*shade,38+grain,knot);
                blue=Lerp(blue*shade,28+grain,knot);
                float fray=.003f+.004f*speck+.002f*lint;
                float tears=0;
                if(dress){
                    float column=Noise(144*u+v*.8f,9.6f);
                    tears=.065f*Edge((column-.735f)*5)*(.6f+.4f*wrinkle);
                    fray+=tears+.004f*wrinkle;
                }else if(!cuff)fray+=.10f*(1-loop);
                float hole=(!dress&&!cuff&&Abs(s)+loop<.32f)?0:1;
                if(dress&&v<.085f&&speck>.60f&&Noise(u*119,v*51)>.805f)hole=0;
                float edge=Line(v-fray,.003f);
                px[y*w+x]=new Color32(B(red-38*edge),B(green-39*edge),B(blue-34*edge),B(255*hole*Edge((v-fray)*h)));
                relief[y*w+x]=.14f*speck+.051f*lint+.22f*wrinkle+.74f*piping+.65f*flange+.63f*knot+.31f*edge;
            }
        });
        var normals=new Color32[px.Length];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float sx=relief[y*w+(x-1+w)%w]-relief[y*w+(x+1)%w];
            float sy=relief[Max(y-1,0)*w+x]-relief[Min(y+1,h-1)*w+x];
            V n=new V(sx,sy,1).normalized;
            normals[y*w+x]=new Color32(B(128+127*n.x),B(128+127*n.y),B(128+127*n.z),255);
        }
        var m=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Wraith/Dress.mat"));
        m.name=key;
        m.SetTexture("_BaseColorMap",Store(key+"Dye",px,w,h,false));
        m.SetTexture("_NormalMap",Store(key+"Stitches",normals,w,h,false,true));
        m.SetTexture("_DetailMap",threads);
        m.SetTextureScale("_DetailMap",dress?new Vector2(9,7):cuff?new Vector2(3,4):new Vector2(4,1));
        m.SetFloat("_NormalScale",.92f);m.SetFloat("_DetailNormalScale",.73f);
        m.SetFloat("_DetailAlbedoScale",.47f);m.SetFloat("_DetailSmoothnessScale",.55f);
        m.SetColor("_BaseColor",new Color(.91f,.91f,.92f));
        m.SetColor("_SpecularColor",new Color(.025f,.024f,.022f));m.SetFloat("_Smoothness",.24f);
        m.SetFloat("_AlphaCutoffEnable",1);m.SetFloat("_AlphaCutoff",.49f);
        HDMaterial.ValidateMaterial(m);
        return Save(m,key+".mat");
    }
    // Recover the original sewing grid by UV, independent of FBX optimisation/splits.
    static Mesh Pattern(Mesh src){
        int c=VisitorGown.Columns,h=VisitorGown.Height;
        var grid=new Mesh{name="CottonPattern"};
        var v=src.vertices;var uv=src.uv;var weights=src.boneWeights;
        int n=(c+1)*(h+1);
        var cols=new V[n];var map=new Vector2[n];var bw=new BoneWeight[n];
        var cuts=new int[c*h*6];
        for(int i=0;i<v.Length;i++){
            int x=Clamp(RoundToInt(uv[i].x*c),0,c),y=Clamp(RoundToInt(uv[i].y*h),0,h);
            int s=x+y*(c+1);
            cols[s]=v[i];bw[s]=weights[i];map[s]=new Vector2(x/(float)c,y/(float)h);
        }
        if(bw.Any(p=>p.weight0<=0))throw new System.Exception("Dress grid has missing UV samples");
        var tri=src.triangles;
        Vector2 a=uv[tri[1]]-uv[tri[0]],b=uv[tri[2]]-uv[tri[0]];
        bool flip=a.x*b.y<a.y*b.x;
        int f=0;
        for(int y=0;y<h;y++)for(int x=0;x<c;x++){
            int i=y*(c+1)+x,j=i+c+1;
            cuts[f++]=i;cuts[f++]=flip?j:i+1;cuts[f++]=flip?i+1:j;
            cuts[f++]=i+1;cuts[f++]=flip?j:j+1;cuts[f++]=flip?j+1:j;
        }
        grid.vertices=cols;grid.uv=map;grid.triangles=cuts;
        grid.bindposes=src.bindposes;grid.boneWeights=bw;
        grid.RecalculateBounds();
        return Save(grid,"CottonPattern.asset");
    }

    static Mesh Gather(Mesh src,string key){
        var m=U.Instantiate(src);
        m.name=key+"Pleats";
        var p=m.vertices;var n=m.normals;var uv=m.uv;
        for(int i=0;i<p.Length;i++){
            float v=uv[i].y,a=uv[i].x*2*PI;
            float fold=key=="Lace"?
                .15f*Cos(39*a)*v+.09f*Line(v-.68f,.089f):
                (.22f*Sin(a*16+2*Sin(v*11))+.13f*Cos(v*64+2*Sin(a*3)))*Edge(v*12)*Edge((1-v)*9)
                +.74f*Exp(-Pow((v-.076f)*12,2))+.11f*Line(v-.932f,.016f)+.08f*Line(v-.974f,.018f);
            p[i]+=n[i]*fold;
        }
        m.vertices=p;m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
        return Save(m,key+"Pleats.asset");
    }

    // The source character retains small islands of bare shoulder above the torso cut.
    // Mask just those covered triangles in the clothed variant. Keep the neck, arms
    // and legs in the original bind pose, and leave the source FBX untouched.
    static Mesh CoveredShoulders(Mesh src,SkinnedMeshRenderer skin,Transform root){
        var m=U.Instantiate(src);m.name="UnderLinen";
        var p=m.vertices;var tris=m.triangles;
        var worldToRig=root.worldToLocalMatrix*skin.transform.localToWorldMatrix;
        int write=0;
        for(int i=0;i<tris.Length;i+=3){
            V centre=worldToRig.MultiplyPoint3x4((p[tris[i]]+p[tris[i+1]]+p[tris[i+2]])/3);
            if(centre.y>1.25f&&Abs(centre.x)<.275f)continue;
            for(int j=0;j<3;j++)tris[write++]=tris[i+j];
        }
        if(write==0||write==tris.Length)throw new System.Exception("Check shoulder reference frame");
        m.SetTriangles(tris,0,write,0);
        Debug.Log("Wraith II covered triangles "+(tris.Length-write)/3);
        return Save(m,"UnderLinen.asset");
    }
    public static void Bind(VisitorRig actor){
        var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        var fbx=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Visitor.fbx").GetComponentsInChildren<SkinnedMeshRenderer>();
        var skin=skins.First(s=>s.name=="Skin");
        skin.sharedMesh=CoveredShoulders(fbx.First(s=>s.name=="Skin").sharedMesh,skin,actor.transform);
        var dress=skins.First(s=>s.name=="Dress");
        var drape=actor.GetComponent<VisitorGown>()??actor.gameObject.AddComponent<VisitorGown>();
        drape.owner=actor;drape.source=dress;
        drape.pattern=Pattern(dress.sharedMesh);
        var fabric=Thread();
        dress.sharedMaterial=Finish("Nightdress",fabric,0);
        var cuffs=Finish("Cuffs",fabric,1);
        var collar=Finish("Collar",fabric,2);
        foreach(var s in skins.Where(s=>s.name=="Lace"||s.name.StartsWith("Sleeve"))){
            s.sharedMesh=Gather(fbx.First(x=>x.name==s.name).sharedMesh,s.name);
            s.sharedMaterial=s.name=="Lace"?collar:cuffs;
        }
        actor.gown=drape;
    }
    [MenuItem("Apartment/Rebuild Wraith V2 dress")]
    public static void Rebuild(){
        string path=Dir+"Visitor.prefab";
        var go=PrefabUtility.LoadPrefabContents(path);
        try{
            Bind(go.GetComponent<VisitorRig>());
            PrefabUtility.SaveAsPrefabAsset(go,path);
        }finally{PrefabUtility.UnloadPrefabContents(go);}
        AssetDatabase.SaveAssets();
    }
}
