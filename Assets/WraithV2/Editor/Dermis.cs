using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

// Authoring only: bake veins, colour variation and roughness in undeformed space.
// Only the finished textures are used in play mode. UV2 encodes height and depth in cm.
public static class Dermis
{
    const string Dir=VisitorBuilder.Dir;
    const int N=2048;
    static float Ramp(float a,float b,float v){
        float t=Clamp01((v-a)/(b-a));return t*t*(3-2*t);
    }
    static float H(int x,int y){
        unchecked{
            uint n=(uint)(x*917713+y*42533);
            n=(n^(n>>15))*2246822519u;
            n=(n^(n>>13))*3266489917u;
            return (n^(n>>16))*(1f/4294967295f);
        }
    }
    static float Noise(float x,float y){
        int a=(int)Math.Floor(x),b=(int)Math.Floor(y);
        x-=a;y-=b;x=x*x*(3-2*x);y=y*y*(3-2*y);
        float p=H(a,b),q=H(a,b+1);
        return (p+(H(a+1,b)-p)*x)*(1-y)+(q+(H(a+1,b+1)-q)*x)*y;
    }
    static float G(float x,float y)=>Exp(-x*x-y*y);
    static byte Byte(float x)=>(byte)Clamp(x+.5f,0,255);
    static V[] Surface(Mesh mesh,bool face){
        var pos=mesh.vertices;var tris=mesh.triangles;
        var uv=mesh.uv;var rest=mesh.uv2;
        if(rest.Length!=pos.Length)throw new Exception("Visitor needs Rest UV");
        float scale=(face?19.93f:131.12f)/mesh.bounds.size.x;
        for(int i=0;i<pos.Length;i++){
            pos[i]=new V(-pos[i].x*scale,rest[i].y*40-20,rest[i].x*200);
            uv[i]*=N;
        }
        var at=new V[N*N];
        for(int j=0;j<tris.Length;j+=3){
            int i=tris[j],l=tris[j+1],k=tris[j+2];
            var a=uv[i];var b=uv[l];var c=uv[k];
            int x0=FloorToInt(Min(a.x,Min(b.x,c.x))),x1=CeilToInt(Max(a.x,Max(b.x,c.x)));
            int y0=FloorToInt(Min(a.y,Min(b.y,c.y))),y1=CeilToInt(Max(a.y,Max(b.y,c.y)));
            b-=a;c-=a;
            float det=b.x*c.y-b.y*c.x;
            if(Abs(det)<.001f)continue;
            for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
                float dx=x+.5f-a.x,dy=y+.5f-a.y;
                float s=(dx*c.y-dy*c.x)/det,t=(dy*b.x-dx*b.y)/det;
                if(s<0||t<0||s+t>1)continue;
                at[(x&(N-1))+(y&(N-1))*N]=pos[i]*(1-s-t)+pos[l]*s+pos[k]*t;
            }
        }
        return at;
    }
    static Texture2D Store(string name,int size,Color32[] px,bool linear){
        string file=Dir+name+".png";
        var tmp=new Texture2D(size,size,TextureFormat.RGBA32,false,linear);
        tmp.SetPixels32(px);
        File.WriteAllBytes(file,tmp.EncodeToPNG());U.DestroyImmediate(tmp);
        AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(file);
        imp.maxTextureSize=size;imp.sRGBTexture=!linear;
        imp.alphaIsTransparency=false;imp.mipmapEnabled=true;
        imp.anisoLevel=4;imp.filterMode=FilterMode.Trilinear;
        var settings=imp.GetPlatformTextureSettings("Standalone");
        settings.overridden=true;settings.maxTextureSize=size;
        settings.format=TextureImporterFormat.BC7;settings.compressionQuality=65;
        imp.SetPlatformTextureSettings(settings);imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
    }
    static Material Keep(string name,Material m){
        string file=Dir+name+".mat";
        m.name=name;
        HDMaterial.ValidateMaterial(m);
        var old=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(!old){AssetDatabase.CreateAsset(m,file);return m;}
        EditorUtility.CopySerialized(m,old);EditorUtility.SetDirty(old);U.DestroyImmediate(m);
        return old;
    }
    public static Material Skin(Mesh mesh,bool face){
        var skin=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Wraith/"+(face?"Face":"Skin")+".mat"));
        var src=new Texture2D(2,2);
        src.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(skin.GetTexture("_BaseColorMap"))));
        if(src.width!=N||src.height!=N)throw new InvalidOperationException("Unexpected source size");
        var colors=src.GetPixels32();U.DestroyImmediate(src);
        var at=Surface(mesh,face);
        var heights=new float[N*N];var smooth=new float[N*N];
        var opt=new ParallelOptions{MaxDegreeOfParallelism=6};
        Parallel.For(0,N,opt,y=>{
            for(int x=0;x<N;x++){
                int i=y*N+x;V p=at[i];
                if(p==V.zero)continue;
                float u=Abs(p.x+.22f),v=p.z,d=p.y;
                float X=p.x+.37f*d,Z=v+.21f*d;
                float mac=Noise(X*.71f,Z*.68f)-.5f;
                float fine=Noise(X*4.85f,Z*4.18f)-.5f;
                float blotch=mac+.44f*fine+.17f*(Noise(X*13,Z*12)-.5f);
                float net=Noise(X*.64f+.38f*mac+.093f*fine,Z*.51f+.2f*Noise(X*2,Z));
                float vein=Ramp(.047f,.005f,Abs(net-.486f))*Ramp(.21f,.73f,Noise(X*.89f,Z*.78f));
                Color32 c=colors[i];
                float red=c.r,green=c.g,blue=c.b,shade=0,sheen=0;
                if(face){
                    float front=Ramp(4,8,d);
                    float orbital=G((u-3.16f)*.537f,(v-156.12f)*.73f)*front;
                    float bag=G((u-3.32f)*.54f,(v-154.89f)*1.33f)*front;
                    float mouth=G(u*.293f,(v-149.76f)*1.39f)*front;
                    float cheek=G((u-4.51f)*.52f,(v-151.65f)*.59f)*front;
                    float temple=G((u-5.48f)*.42f,(v-155.4f)*.22f);
                    float under=G((u-2.1f)*.32f,(v-144.56f)*.58f)*Ramp(1,5,d);
                    float neck=Ramp(147,140,v);
                    float fissure=Ramp(.084f,.004f,Abs(Noise(u*6+.62f*fine,v*1.4f)-.46f))*mouth;
                    float track=G((u-3.07f-.15f*mac-.18f*Sin(v*1.9f+p.x))/.086f,(v-154.3f)/1.86f)*front;
                    float folds=G((u-1.69f-.41f*(152-v))/.116f,(v-151.24f)/1.15f)*front;
                    float veins=vein*(.39f+temple*.91f+bag*.43f+neck*.5f);
                    float mark=Clamp01((.27f+.37f*blotch+bag+.32f*cheek)*(.4f+mac));
                    shade=-.35f*orbital-.20f*cheek-.135f*bag-.29f*under-.225f*neck-.16f*folds-.18f*fissure-.23f*track;
                    float b=Max(0,.2f+blotch);
                    red=red*(1+shade+.075f*b-.026f*cheek)-12*veins+6*mouth+7*bag;
                    green=green*(1+shade-.05f*mark)-14*veins-9*mouth-4*bag;
                    blue=blue*(1+shade+.034f)+7*mark-3*veins+6*bag+4*cheek;
                    sheen=.61f*orbital+.42f*mouth+.73f*track-.24f*fissure-.12f*neck;
                    heights[i]=-.22f*fissure-.119f*veins-.19f*folds+.041f*track;
                }else{
                    float palm=Ramp(38,50,u);
                    float tips=Ramp(106,92,v)*palm;
                    float knuckle=G((u-59)/2,(v-94)/2)*palm;
                    float joint=G((u-62)/2.8f,(v-90.6f)/1.87f)*palm;
                    float neck=Ramp(130,136,v);
                    float discolor=tips*.18f+knuckle*.17f+joint*.12f;
                    float k=.72f+.05f*neck-.21f*discolor;
                    red=red*k-18*vein+knuckle*5;
                    green=green*(k-.19f*discolor)-15*vein;
                    blue=blue*(k+.055f)+13*discolor-4*vein;
                    heights[i]=.082f*vein;
                    sheen=.16f*knuckle+.13f*tips;
                }
                float age=13*blotch+3*(H(x,y)-.5f);
                colors[i]=new Color32(Byte(red+age),Byte(green+age),Byte(blue+age),255);
                smooth[i]=sheen-.12f*blotch;
            }
        });
        // Expand islands into empty texels before mip generation.
        for(int pass=0;pass<6;pass++){
            for(int i=N+1;i<at.Length-N-1;i++){
                if(at[i]!=V.zero)continue;
                int j=at[i-1].z>0?i-1:at[i+1].z>0?i+1:at[i+N].z>0?i+N:i-N;
                if(at[j].z<=0)continue;
                colors[i]=colors[j];heights[i]=heights[j];smooth[i]=smooth[j];at[i]=V.back;
            }
            for(int i=0;i<at.Length;i++)if(at[i].z<0)at[i]=V.forward;
        }
        int n=face?2*N:N, factor=n/N;
        var detail=new Color32[n*n];
        Parallel.For(0,n,opt,y=>{
            for(int x=0;x<n;x++){
                int i=x/factor+y/factor*N;
                int cell=i&(N*N-1);
                float speck=H(x,y)-.5f;
                float pore=Noise(x*.62f,y*.62f);
                float pit=Ramp(.62f,.95f,pore);
                float dx=heights[(cell-1)&(N*N-1)]-heights[(cell+1)&(N*N-1)];
                float dy=heights[(cell-N)&(N*N-1)]-heights[(cell+N)&(N*N-1)];
                float sx=Noise(x*.62f-.51f,y*.62f)-Noise(x*.62f+.51f,y*.62f);
                float sy=Noise(x*.62f,y*.62f-.51f)-Noise(x*.62f,y*.62f+.51f);
                detail[x+n*y]=new Color32(Byte(129+16*speck-38*pit),Byte(127.5f+59*sy+128*dy),
                    Byte(124+126*smooth[cell]-32*pit+14*speck),Byte(127.5f+59*sx+128*dx));
            }
        });
        string key=face?"Visage":"Hands";
        skin.SetTexture("_BaseColorMap",Store(key+"Color",N,colors,false));
        skin.SetTexture("_DetailMap",Store(key+"Relief",n,detail,true));
        skin.SetTextureScale("_DetailMap",Vector2.one);
        skin.SetColor("_BaseColor",new Color(.87f,.926f,.95f));
        var profile=AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(
            "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/SkinDiffusionProfile.asset");
        if(profile){
            skin.SetFloat("_MaterialID",0);
            skin.SetFloat("_SubsurfaceMask",face?.52f:.42f);
            skin.SetFloat("_TransmissionEnable",0);
        }
        skin.SetFloat("_NormalScale",face?.76f:.82f);
        skin.SetFloat("_DetailNormalScale",face?.63f:.69f);
        skin.SetFloat("_DetailAlbedoScale",.59f);
        skin.SetFloat("_DetailSmoothnessScale",.73f);
        skin.SetFloat("_Smoothness",face?.37f:.305f);
        skin.SetFloat("_EnableGeometricSpecularAA",1);
        var saved=Keep(key,skin);
        if(profile){
            // HDRP persists a reference as a sub-asset of the material.
            HDMaterial.SetDiffusionProfile(saved,profile);
            HDMaterial.ValidateMaterial(saved);
            EditorUtility.SetDirty(saved);
        }
        return saved;
    }
    public static Material Layer(string key){
        bool tooth=key=="Enamel",nails=key=="Nails",gum=key=="Gingiva";
        const int n=256;
        var mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Wraith/Mouth.mat"));
        var map=new Color32[n*n];
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){
            float x=(i+.5f)/n,y=(j+.5f)/n;
            float seed=Noise(x*23,y*9)-.5f;
            float rim=Ramp(.045f,.3f,y);
            float crack=Ramp(.08f,.01f,Abs(Noise(16*x,3*y)-.5f));
            float line=Noise(69*x,3*y)-.5f;
            Color c;
            if(tooth){
                c=Color.Lerp(new Color(.258f,.125f,.091f),new Color(.67f,.606f,.53f),rim);
                c*=.84f+.20f*y+.19f*seed+.095f*line-.085f*crack;
            }else if(nails){
                float edge=Ramp(.82f,.88f,y+.1f*line),baseShade=Ramp(.01f,.22f,Min(x,1-x));
                c=Color.Lerp(new Color(.14f,.094f,.121f),new Color(.58f,.495f,.46f),rim*baseShade);
                c=Color.Lerp(c,new Color(.255f,.22f,.19f),edge);
                c*=1+.33f*seed+.15f*line-.16f*crack;
            }else c=(gum?new Color(.34f,.126f,.119f):new Color(.32f,.086f,.102f))*(.8f+.3f*seed+.17f*Noise(195*x,120*y));
            c.a=1;map[i+n*j]=c;
        }
        mat.SetTexture("_BaseColorMap",Store(key+"Tint",n,map,false));
        mat.SetColor("_BaseColor",Color.white);
        mat.SetFloat("_Smoothness",tooth?.48f:nails?.46f:.48f);
        if(tooth)mat.SetColor("_EmissiveColor",new Color(.0034f,.0029f,.0025f));
        return Keep(key,mat);
    }
}
