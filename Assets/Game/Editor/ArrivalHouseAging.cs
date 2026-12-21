using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;
using R = UnityEngine.Random;

public partial class ArrivalBuilder
{
    Material tendril, ivy, silk;
    Mesh leaf;

    void PrepareAging()
    {
        tendril=Paint("Vine","534331",.28f);
        ivy=Paint("OctoberIvy","ffffff",.54f);
        ivy.SetTexture("_BaseColorMap",HouseMap("IvyVeins",256,(u,v)=>{
            float x=Abs(u-.5f),y=v-.14f;
            float mottling=PerlinNoise(8*u,11*v)*.49f+PerlinNoise(39*u,41*v)*.31f+.2f*PerlinNoise(182*u,189*v);
            float rib=Min(x,Min(Abs(y-.36f*x),Abs(y-1.47f*x)));
            float vein=1-Ramp(.002f,.014f,rib);
            float small=Abs(Repeat((y-.79f*x)*8+.45f*x*x,1)-.5f);
            float russet=Ramp(.48f,.88f,mottling+.41f*x+.1f*v);
            Color c=Color.Lerp(new Color(.142f,.224f,.111f),new Color(.399f,.278f,.115f),russet);
            return Color.Lerp(c,new Color(.57f,.55f,.25f),.46f*vein+.16f*(1-Ramp(.012f,.07f,small)))*(mottling+.53f);
        }));
        ivy.SetFloat("_DoubleSidedEnable",1);
        HDMaterial.ValidateMaterial(ivy);
        silk=Paint("Cobweb","999c99",.45f);
        // A soft alpha profile keeps fine thread from sparkling at a distance.
        silk.SetTexture("_BaseColorMap",HouseMap("Silk",32,(u,t)=>
            new Color(1,1,1,.48f*Exp(-14*Pow(u-.5f,2)))));
        silk.SetFloat("_SurfaceType",1);silk.SetFloat("_BlendMode",0);
        silk.SetFloat("_EnableBlendModePreserveSpecularLighting",0);
        silk.renderQueue=3000;
        silk.SetFloat("_DoubleSidedEnable",1);
        HDMaterial.ValidateMaterial(silk);
        // UV origin lies at the base of a five-lobed leaf. The raised midrib
        // and folded outline catch the porch light without transparent cards.
        Vector2[] rim={new(.5f,.14f),new(.34f,.032f),new(.093f,0),new(.214f,.203f),
            new(0,.304f),new(.233f,.458f),new(.342f,.433f),new(.371f,.67f),new(.5f,1),
            new(.629f,.693f),new(.664f,.432f),new(.8f,.457f),new(1,.312f),
            new(.782f,.212f),new(.91f,.009f),new(.66f,.028f)};
        var v=new List<V>{new V(0,-.23f,-.139f)};
        var uv=new List<Vector2>{new(.5f,.37f)};var ix=new List<int>();
        for(int i=0;i<rim.Length;i++){
            var a=rim[i];
            v.Add(new V((.5f-a.x)*.94f,.14f-a.y,.13f*a.y*a.y-.045f*Sin(i*2.5f)));
            uv.Add(a);ix.AddRange(new[]{0,i+1,1+(i+1)%rim.Length});
        }
        leaf=new Mesh();leaf.SetVertices(v);leaf.SetUVs(0,uv);leaf.SetTriangles(ix,0);
        leaf.RecalculateNormals();leaf.RecalculateTangents();

        BeginRunoff();
    }

    // Each runner has a woody base and a bare, snapped tip.
    void Runner(V a,V control,V b,float size,int count,float density)
    {
        var prev=a;
        for(int i=1;i<=count;i++){
            float t=i/(float)count;
            var p=V.Lerp(V.Lerp(a,control,t),V.Lerp(control,b,t),t);
            p+=new V(Rand(-.045f,.045f),Rand(-.032f,.032f),Rand(-.024f,.024f))*Sin(PI*t);
            Beam(tendril,prev,p,Lerp(.014f,.003f,t)*size);
            if(i<count && Rand(0,1)<density){
                for(int j=0;j<2;j++){
                    float s=j==0?-1:1;
                    var tip=p+new V(s*Rand(.02f,.061f),Rand(-.046f,.023f),Rand(-.061f,-.012f))*size;
                    Beam(tendril,p,tip,.0048f*size);
                    float l=Rand(.092f,.185f)*size*(1-.34f*t);
                    Part(ivy,leaf,tip,new V(l*Rand(.79f,1.12f),l,l),Q.Euler(Rand(-26,40),Rand(-46,46),s*Rand(9,112)));
                }
            }
            prev=p;
        }
    }

    void Creeper(float x,float z,float height,float scale,int s)
    {
        V OnWall(float dx,float y,float dz=0)=>new V(x+s*dx,y,z-dz);
        for(int j=0;j<3;j++){
            float dx=j*.129f;
            Runner(OnWall(dx,.017f),OnWall(dx-.29f,height*.41f,.18f),OnWall(dx+.026f,height,.057f),scale,CeilToInt(height*8),.71f);
        }
        for(int j=0;j<9;j++){
            float y=height*(.13f+.102f*j);
            float reach=Rand(.38f,1.23f)*scale;
            float dy=Rand(.32f,1.12f);
            float zOffset=Rand(.11f,.19f);
            V tip=OnWall(reach,Min(height+.18f,y+dy),zOffset);
            Runner(OnWall(.07f,y,.096f),OnWall(reach*.33f,y+dy,.18f),tip,scale,12,.79f);
            if(j%2==0)
                Runner(tip,tip+new V(.21f*s,-.37f,-.12f),tip+new V(.15f*s,Rand(-1.35f,-.59f),-.06f),scale*.84f,10,.48f);
        }
    }

    void Web(V origin,V along,V down)
    {
        // Broken silk between two supports. Sag increases towards the free edge.
        var v=new List<V>();var ix=new List<int>();
        var uv=new List<Vector2>();
        void Strand(V a,V b,float r){
            var offset=V.Cross(b-a,V.Cross(along,down)).normalized*(r*3.53f);
            int i=v.Count;
            uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
            v.Add(a-offset);v.Add(a+offset);v.Add(b+offset);v.Add(b-offset);
            ix.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
        }
        V Anchor(float f)=>origin+along*(1-f)+down*f+V.down*(.12f*Sin(PI*f));
        V hub=origin+along*.28f+down*.23f+V.forward*.047f;
        V[] points={origin,origin+along*.32f,origin+along*.68f,Anchor(0),Anchor(.26f),Anchor(.53f),Anchor(.72f),Anchor(1),origin+down*.58f,origin+down*.31f};
        for(int j=0;j<points.Length;j++){
            var p=points[j];var q=points[(j+1)%points.Length];
            Strand(hub,p,.00108f);
            if(j>=3&&j<7)Strand(p,q,.00124f);
            for(int i=1;i<9;i++){
                if(Rand(0,1)<.24f||j==5&&i>=5)continue;
                float t=i*.105f;
                var a=V.Lerp(hub,p,t);var b=V.Lerp(hub,q,t);
                var mid=(a+b)*.5f+V.down*(.012f*t);
                Strand(a,mid,.00067f);Strand(mid,b,.00067f);
            }
        }
        var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(ix,0);m.RecalculateNormals();m.RecalculateTangents();
        Part(silk,m,V.zero,V.one,Q.identity);
    }

    void AgeHouse()
    {
        Group("Overgrowth");
        Creeper(-6.11f,1.546f,5.85f,1.08f,1);
        Creeper(6.06f,2.817f,3.82f,1.1f,-1);
        Creeper(-1.038f,1.509f,2.31f,.87f,-1);
        Runner(new V(-6.19f,6.54f,1.51f),new V(-5.61f,6.03f,1.31f),new V(-3.67f,6.43f,1.53f),1.05f,28,.72f);
        Runner(new V(-4.91f,6.284f,1.39f),new V(-4.37f,5.79f,1.35f),new V(-4.8f,4.97f,1.32f),.84f,14,.63f);
        Runner(new V(3.12f,3.35f,.31f),new V(3.44f,2.69f,.27f),new V(3.23f,1.83f,.29f),1,17,.78f);
        Runner(new V(3.12f,3.35f,.31f),new V(3.24f,3.29f,1.27f),new V(3.33f,3.28f,2.98f),1,26,.74f);
        Runner(new V(3.29f,3.32f,1.31f),new V(3.58f,2.66f,1.45f),new V(3.39f,2.39f,1.66f),.87f,12,.55f);
        Web(new V(-.11f,3.213f,.313f),V.right*.96f,V.down*.87f);
        Web(new V(2.884f,3.21f,2.74f),V.left*.61f,V.down*.58f);
        Web(new V(-.073f,3.21f,2.72f),V.back*.93f,V.down*.81f);
        Web(new V(2.938f,1.35f,.553f),V.forward*.66f,V.down*.62f);
        Web(new V(-.135f,1.36f,2.722f),V.back*.51f,V.down*.48f);
    }

    // Store damp marks in the siding's second UV set. No transparent
    // rectangles above the boards, no sorting or depth bias at long range.
    const int RunoffSize=2048;
    const float WallScale=1f/21.5f;
    readonly Dictionary<string,Vector2> wallOffsets=new();
    Color32[] runoff;
    float rowX,rowY;

    void BeginRunoff()
    {
        wallOffsets.Clear();
        rowX=.45f;rowY=0;
        runoff=new Color32[RunoffSize*RunoffSize];
        System.Array.Fill(runoff,new Color32(128,128,128,128));
    }

    void StartWall(float width)
    {
        if(rowX+width>21){rowY+=7.1f;rowX=.45f;}
        if(rowY+6.8f>21.5f)throw new System.InvalidOperationException("Wall atlas full");
        wallOffsets.Add(root.name,new Vector2(rowX+width*.5f,rowY));
        rowX+=width+.53f;
    }

    void WallUV(Mesh mesh,V[] vertices)
    {
        var uv=new Vector2[vertices.Length];
        // Unmarked gables use the neutral, padded corner.
        if(wallOffsets.TryGetValue(root.name,out var offset))
            for(int i=0;i<uv.Length;i++)
                uv[i]=(new Vector2(vertices[i].x,vertices[i].y)+offset)*WallScale;
        mesh.uv2=uv;
    }

    void Stain(float x,float top,float w,float h,bool rising=false)
    {
        Vector2 offset=wallOffsets[root.name];
        float pixels=RunoffSize*WallScale;
        float cx=(offset.x+x)*pixels,cy=(offset.y+top)*pixels;
        float width=w*pixels,height=h*pixels;
        for(int j=0;j<height;j++){
            int y=FloorToInt(cy+(rising?j:-j));
            float v=1-j/height;
            for(int i=0;i<width;i++){
                int col=FloorToInt(cx-width*.5f+i);
                if(col<0||col>=RunoffSize||y<0||y>=RunoffSize)continue;
                float u=i/width;
                float blotch=PerlinNoise(9*u,5*v);
                float grit=PerlinNoise(u*190,v*185);
                float flow=PerlinNoise(67*u+.17f*blotch,2*v);
                float depth=.51f*flow+.32f*blotch+.17f*grit;
                float a=Ramp(.05f,.31f,Min(u,1-u))*Ramp(.1f,.6f,v)*Ramp(.72f,1.068f,depth+.53f*v);
                // HDRP detail map: R darkens the wood, B raises wet gloss.
                int k=y*RunoffSize+col;
                byte shade=(byte)RoundToInt(128-83*Sqrt(a));
                if(shade<runoff[k].r)
                    runoff[k]=new Color32(shade,128,(byte)(128+71*a),128);
            }
        }
    }

    void FinishRunoff()
    {
        string path=HouseArt+"Runoff.png";
        var tex=new Texture2D(RunoffSize,RunoffSize,TextureFormat.RGBA32,false,true);
        tex.SetPixels32(runoff);tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);runoff=null;
        AssetDatabase.ImportAsset(path);
        var ti=(TextureImporter)AssetImporter.GetAtPath(path);
        ti.sRGBTexture=false;ti.wrapMode=TextureWrapMode.Clamp;
        ti.SaveAndReimport();
        siding.SetTexture("_DetailMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        siding.SetFloat("_LinkDetailsWithBase",0);
        siding.SetFloat("_UVDetail",1);
        siding.SetColor("_UVDetailsMappingMask",new Color(0,1,0,0));
        siding.SetFloat("_DetailNormalScale",0);
        siding.SetFloat("_DetailSmoothnessScale",.65f);
        HDMaterial.ValidateMaterial(siding);EditorUtility.SetDirty(siding);
    }

    // Extruded fracture contours for both the clapboards and the nailed window.
    void Splinter(Material mat,V center,float width,float height,float depth,float tilt,int side,float split,float torn)
    {
        var v=new List<V>();var ix=new List<int>();
        void Face(V a,V b,V c,V d){
            int k=v.Count;
            v.AddRange(new[]{a,b,c,d});ix.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        float[] cuts={.13f,.48f,.41f,.88f,.16f,.35f,.06f,.57f,.4f,.94f,.3f,.18f,.49f};
        float half=depth/2,outer=side*width*.5f;
        V back=V.forward*depth;
        V A(int i)=>new V(outer,height*(i/(cuts.Length-1f)-.5f),-half);
        V B(int i)=>new V(split+side*torn*cuts[side>0?i:cuts.Length-1-i],A(i).y,-half);
        for(int i=1;i<cuts.Length;i++){
            V a=A(i-1),b=B(i-1),c=B(i),d=A(i);
            Face(a,b,c,d);Face(b+back,a+back,d+back,c+back);
            Face(b,b+back,c+back,c);
        }
        int last=cuts.Length-1;
        Face(A(0),A(0)+back,B(0)+back,B(0));Face(B(last),B(last)+back,A(last)+back,A(last));
        Face(A(0),A(last),A(last)+back,A(0)+back);
        if(side<0)ix.Reverse();
        var frag=new Mesh();frag.SetVertices(v);frag.SetTriangles(ix,0);frag.RecalculateNormals();
        Part(mat,frag,center,V.one,Q.Euler(0,0,tilt));
    }
}
