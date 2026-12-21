using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using System.IO;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using R=UnityEngine.Random;

public partial class ArrivalBuilder
{
    const string Weather=Dir+"Weather/";
    static float Ramp(float a,float b,float x)=>SmoothStep(0,1,InverseLerp(a,b,x));
    static float Noise(float x,float z,float frequency)=>PerlinNoise(77+x*frequency,127+z*frequency)-.5f;
    static float Trail(float z)=>1.4f+.24f*Sin((z+8)*.67f)+.12f*Sin((z+1)*1.15f);
    // R = gravel, G = saturated earth / tyre tracks, B = standing water.
    static Color32 SoilAt(float x,float z)
    {
        float broad=Noise(x,z,.43f), detail=Noise(x,z,2.7f), grain=Noise(x,z,12);
        float warp=broad*.88f+detail*.42f+grain*.17f;
        float along=Abs(x-1.4f-.28f*Sin((z+15)*.21f));
        float across=Abs(z+15+.31f*Sin(x*.32f));
        float pavement=Max(2.54f-across,Min(-13-z,2.49f-along));
        float path=Abs(x-Trail(z));
        float bed=Max(pavement,Min(1.12f-path,.1f-z));
        float blend=Ramp(-.5f,.45f,bed+warp);
        float edges=1-Ramp(.03f,.56f,Abs(bed+.6f*warp));
        float track=Min(Abs(along-.77f)+Max(0,z+14),Abs(across-.8f));
        float rut=Ramp(.30f,.045f,track+detail*.12f+grain*.047f)*Ramp(-11.6f,-13.3f,z);
        float mud=Clamp01(.8f*rut+.48f*edges+Ramp(.01f,.53f,broad+detail*.54f+grain*.17f)*.82f);
        float depress=Noise(x+24,z,.79f)+detail*.42f+grain*.17f+.22f*rut;
        float puddle=Ramp(.206f,.305f,depress)*Ramp(-.35f,.31f,bed);
        puddle*=1-Ramp(-.9f,.1f,z);
        return new Color(blend,mud,puddle,1);
    }
    void Roadbed()
    {
        string file=Weather+"WetGround.png";
        const int w=1024,h=2048;
        var mask=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var pixels=new Color32[w*h];
        for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            pixels[j*w+i]=SoilAt((i+.5f)*48/w-24,(j+.5f)*96/h-76);
        mask.SetPixels32(pixels);mask.Apply();
        File.WriteAllBytes(file,mask.EncodeToPNG());Object.DestroyImmediate(mask);
        AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
        var ti=(TextureImporter)AssetImporter.GetAtPath(file);
        ti.sRGBTexture=false;ti.wrapMode=TextureWrapMode.Clamp;ti.maxTextureSize=2048;
        ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
        string dst=Weather+"OctoberMud.mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(dst);
        if(!m){m=new Material(Shader.Find("HDRP/LayeredLit"));AssetDatabase.CreateAsset(m,dst);}
        m.SetFloat("_LayerCount",4);
        m.SetTexture("_LayerMaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(file));
        void Layer(int index, Material from, string hex,float gloss,float relief,float pitch){
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            m.SetColor("_BaseColor"+index,c);
            m.SetTexture("_BaseColorMap"+index,from.GetTexture("_BaseColorMap"));
            m.SetTextureScale("_BaseColorMap"+index,new Vector2(48/pitch,96/pitch));
            m.SetTexture("_NormalMap"+index,from.GetTexture("_NormalMap"));
            m.SetFloat("_NormalScale"+index,relief);
            m.SetFloat("_Smoothness"+index,gloss);
        }
        Layer(0,ground,"a89883",.29f,.91f,3.67f);
        Layer(1,road,"9c9084",.43f,.72f,2.3f);
        Layer(2,ground,"665748",.62f,.4f,1.69f);
        Layer(3,road,"353435",.958f,.024f,4.2f);
        HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
        const int nx=131,nz=297;
        var pts=new V[nx*nz];var uv=new Vector2[pts.Length];var tris=new int[(nx-1)*(nz-1)*6];
        int k=0;
        for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
            int n=j*nx+i;
            float x=i==0?-110:i==nx-1?110:(i-65)*.25f;
            float z=j==0?-140:j==nz-1?100:(j-220)*.333333f;
            float y=Noise(x,z,.59f)*.042f+Noise(x,z,2.35f)*.014f;
            y*=1-SoilAt(x,z).b/255f;
            y*=Ramp(1.1f,2.5f,Abs(x-1.4f))+.22f;
            pts[n]=new V(x,y-.004f,z);uv[n]=new Vector2((x+24)/48,(z+76)/96);
            if(i==0||j==0)continue;
            tris[k++]=n-nx-1;tris[k++]=n-1;tris[k++]=n;
            tris[k++]=n;tris[k++]=n-nx;tris[k++]=n-nx-1;
        }
        var terrain=new Mesh{name="Roadbed",vertices=pts,uv=uv,triangles=tris};
        terrain.RecalculateNormals();terrain.RecalculateTangents();
        Part(m,terrain,V.zero,V.one,Q.identity);
        Hit(0,-.13f,-20,220,.24f,240);
    }

    // Two uneven rows of worn stepping stones, with a broken bevel around each rim.
    void Footpath()
    {
        var randomState=R.state;
        R.InitState(735);
        var shale=Paint("Flagstones","a9a29b",.415f);
        Surface(shale,"gravelly_sand_diff_1k.jpg",1.36f,"gravelly_sand_nor_gl_1k.jpg");
        shale.SetFloat("_NormalScale",1.36f);
        for(int row=0;row<14;row++){
            float z=-8.06f+row*.536f;
            int count=row==2||row==5||row==10||row==12?1:2;
            float divide=Rand(-.113f,.113f);
            for(int col=0;col<count;col++){
                float x=Trail(z)+(count==1?0:(col==0?-.267f:.267f)+divide*.5f);
                const int side=14;
                var v=new V[side*3+1];var tris=new int[side*15];int k=0;
                float width=count==1?Rand(.362f,.467f):Rand(.211f,.252f)+divide*(col==0?.5f:-.5f);
                float skew=Rand(-.23f,.23f);
                for(int i=0;i<side;i++){
                    float a=(i+Rand(-.29f,.29f))*2*PI/side;
                    float Shape(float f)=>Sign(f)*Pow(Abs(f),.81f);
                    V edge=new V((Shape(Sin(a))+skew*Cos(a))*width*Rand(.78f,1.13f),0,Shape(Cos(a))*Rand(.176f,.273f));
                    v[i]=edge-V.up*.055f;
                    v[i+side]=edge+V.up*Rand(.009f,.018f);
                    v[i+side*2]=edge*Rand(.91f,.99f)+V.up*Rand(.021f,.039f);
                    int next=(i+1)%side;
                    for(int r=0;r<2;r++){
                        int p=i+r*side,q=next+r*side;
                        tris[k++]=p;tris[k++]=q;tris[k++]=q+side;
                        tris[k++]=p;tris[k++]=q+side;tris[k++]=p+side;
                    }
                    tris[k++]=i+side*2;tris[k++]=next+side*2;tris[k++]=side*3;
                }
                v[side*3]=V.up*.036f;
                var slab=new Mesh{vertices=v,triangles=tris};slab.RecalculateNormals();
                Part(shale,slab,new V(x,Rand(-.018f,.009f),z+Rand(-.019f,.019f)),V.one,Q.Euler(Rand(-2,2),Rand(-14,14),Rand(-1.6f,1.6f)));
            }
        }
        for(int i=0;i<164;i++){
            float z=Rand(-11,-1.26f),x=Trail(z)+(i%2==0?1:-1)*Rand(.45f,1.06f);
            float r=Rand(.026f,.115f);
            Part(shale,ball,new V(x,0,z),new V(r,r*.57f,r*.77f),Q.Euler(0,i*37,0));
        }
        R.state=randomState;
    }
    void InstallWeather(ArrivalWalk walk)
    {
        var state=R.state;R.InitState(2004);
        var drops=Node("Wind and rain");
        var controller=drops.gameObject.AddComponent<ArrivalWeather>();
        controller.eyes=walk.eyes;controller.car=walk.car;
        controller.night=GameObject.Find("October night").GetComponent<Volume>();
        controller.moon=GameObject.Find("Moonlight").GetComponent<Light>();
        controller.rainfall=AssetDatabase.LoadAssetAtPath<AudioClip>(Weather+"i_storm.ogg");
        controller.thunder=AssetDatabase.LoadAssetAtPath<AudioClip>(Weather+"i_thunder.ogg");
        var stems=new System.Collections.Generic.List<Transform>();
        var flex=new System.Collections.Generic.List<float>();
        foreach(var group in new[]{"Forest","Ground flora","Woodland edge","Understory","Roadside grass"}){
            foreach(Transform tr in GameObject.Find(group).transform){
                float value=tr.name switch {
                    "pine" or "fir" => .84f, "shrub_02" => 3,
                    "nettle_plant" or "fern_02" => 6, "grass_medium_01" => 10, _=>0};
                if(value==0)continue;
                stems.Add(tr);flex.Add(value);
            }
        }
        controller.foliage=stems.ToArray();controller.flexibility=flex.ToArray();
        var verts=new System.Collections.Generic.List<V>();
        var indices=new System.Collections.Generic.List<int>();
        var uv=new System.Collections.Generic.List<Vector2>();
        var style=new System.Collections.Generic.List<Vector2>();
        void Quad(V a,V b,V c,V d,float kind){
            int k=verts.Count;
            verts.AddRange(new[]{a,b,c,d});
            uv.AddRange(new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)});
            indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            var f=new Vector2(kind,R.value);
            for(int i=0;i<4;i++)style.Add(f);
        }
        for(int i=0;i<8200;i++){
            var p=new V(Rand(-14,14),Rand(0,11),Rand(-14,14));
            Quad(p,p,p,p,i<6850?0:1);
        }
        void Bolt(V p,int count,float width,bool fork){
            for(int j=0;j<count;j++){
                V next=p+new V(Rand(-.8f,.84f),Rand(-1.52f,-.54f),Rand(-.27f,.24f));
                var side=V.right*width;
                Quad(p-side,p+side,next+side,next-side,2);
                if(fork&&(j==8||j==14))Bolt(next,8,width*.4f,false);
                p=next;
            }
        }
        Bolt(new V(-20,42,31),31,.078f,true);
        // Local sources, shared rain pass. The seed is the actual lip of
        // the gutter or pipe, not a position relative to the player.
        void Leak(float x,float y,float z,int count,bool outlet=false){
            for(int i=0;i<count;i++){
                V p=new V(x+Rand(-.024f,.024f),y,z+Rand(-.012f,.012f));
                Quad(p,p,p,p,outlet?4:3);
                if(i%2==0){
                    var drop=style[style.Count-1];
                    Quad(p,p,p,p,outlet?6:5);
                    for(int j=style.Count-4;j<style.Count;j++)style[j]=new Vector2(style[j].x,drop.y);
                }
            }
        }
        foreach(int side in new[]{-1,1}){
            float eave=1.4f+side*2.055f;
            Leak(eave,3.333f,-.08f,15);
            Leak(eave,3.313f,1.18f,8);
            Leak(eave,3.319f,2.23f,5);
            Leak(side*6.99f,side<0?6.1f:6.34f,side<0?1.31f:2.59f,12);
            Leak(side*6.99f,side<0?6.1f:6.34f,8.56f,9);
        }
        Leak(-6.32f,.274f,1.161f,13,true);
        Leak(-.81f,.274f,1.161f,16,true);
        Leak(6.29f,.274f,2.471f,13,true);
        var mesh=new Mesh{name="October rain"};
        mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetUVs(1,style);mesh.SetTriangles(indices,0);
        mesh.bounds=new Bounds(new V(0,12,-12),new V(125,100,198));
        Save(mesh,"RainMesh");
        drops.gameObject.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"Blockout/RainMesh.asset");
        string path=Weather+"Shower.mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Arrival/Autumn shower"));AssetDatabase.CreateAsset(m,path);}
        m.SetTexture("_WetMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Weather+"WetGround.png"));
        EditorUtility.SetDirty(m);
        controller.shower=drops.gameObject.AddComponent<MeshRenderer>();
        controller.shower.sharedMaterial=m;
        controller.shower.shadowCastingMode=ShadowCastingMode.Off;
        controller.shower.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        R.state=state;
    }
}
