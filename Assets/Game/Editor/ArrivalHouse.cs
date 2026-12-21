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
    const string HouseArt=Dir+"House/";
    Material siding, ivory, moss, oak, deck, tiles, brick, bronze, zinc, pane, lace, atticLace;
    Material Finish(string id,string tint,string source,float scale,float wet,string res="2k")
    {
        var mat=Paint(id,tint);
        Surface(mat,source+"_diff_"+res+".jpg",scale,source+"_nor_gl_"+res+".jpg",false,HouseArt);
        // Poly Haven ARM -> HDRP: metal, AO, detail coverage, smoothness.
        var input=HouseArt+source+"_arm_"+res+".jpg";
        var mask=HouseArt+source+"_mask.png";
        bool useDetail=source=="weathered_plank_siding";
        if(useDetail||!File.Exists(mask)||File.GetLastWriteTimeUtc(mask)<File.GetLastWriteTimeUtc(input)){
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            tex.LoadImage(File.ReadAllBytes(input));
            var p=tex.GetPixels32();
            for(int i=0;i<p.Length;i++)p[i]=new Color32(0,p[i].r,useDetail?(byte)255:(byte)0,(byte)(255-p[i].g));
            // JPEGs may decode to RGB24, so use a separate RGBA target.
            var packed=new Texture2D(tex.width,tex.height,TextureFormat.RGBA32,false,true);
            packed.SetPixels32(p);packed.Apply();
            File.WriteAllBytes(mask,packed.EncodeToPNG());
            Object.DestroyImmediate(packed);Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(mask);
        }
        var importer=(TextureImporter)AssetImporter.GetAtPath(mask);
        if(importer.sRGBTexture){importer.sRGBTexture=false;importer.SaveAndReimport();}
        mat.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
        mat.SetFloat("_SmoothnessRemapMin",wet*.34f);
        mat.SetFloat("_SmoothnessRemapMax",wet);
        HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);
        return mat;
    }

    Material rainGlass, atticGlass;

    // Build one shared film of grime and beaded rain. The actual curtains are
    // behind it, so they have parallax without a camera or a simulation per pane.
    Texture2D HouseMap(string name,int n,System.Func<float,float,Color> sample,bool normal=false)
    {
        var path=HouseArt+name+".png";
        var t=new Texture2D(n,n,TextureFormat.RGBA32,false,true);
        var pixels=new Color32[n*n];
        for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            pixels[j*n+i]=sample((i+.5f)/n,(j+.5f)/n);
        t.SetPixels32(pixels);t.Apply();
        File.WriteAllBytes(path,t.EncodeToPNG());Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var ti=(TextureImporter)AssetImporter.GetAtPath(path);
        ti.wrapMode=TextureWrapMode.Clamp;
        if(normal)ti.textureType=TextureImporterType.NormalMap;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    void Glazing()
    {
        const int n=512;
        var height=new float[n*n];
        var seed=R.state;
        for(int k=0;k<2250;k++){
            int x=R.Range(4,n-4),y=R.Range(6,n-6);
            float r=Rand(.57f,1.66f);
            if(k<76)r*=1.73f;
            int trail=k<45?R.Range(23,132):0;
            for(int j=-4;j<=trail+4;j++)for(int i=-3;i<=3;i++){
                if(y+j>=n)continue;
                float dx=i-.67f*Sin(j*.092f);
                float bead=Max(0,1-(dx*dx+j*j*.52f)/(r*r));
                float drip=trail>0&&j>0?.24f*Max(0,1-Abs(dx))*(1-j/(float)trail):0;
                int index=(y+j)*n+x+i;
                height[index]=Max(height[index],Max(bead,drip));
            }
        }
        R.state=seed;
        float H(int x,int y)=>height[Clamp(y,0,n-1)*n+Clamp(x,0,n-1)];
        var relief=HouseMap("Beads",n,(u,v)=>{
            int i=(int)(u*n),j=(int)(v*n);
            var a=new V(H(i-1,j)-H(i+1,j),H(i,j-1)-H(i,j+1),.68f).normalized;
            return new Color(.5f+a.x*.5f,.5f+a.y*.5f,.5f+a.z*.5f);
        },true);
        var dirt=HouseMap("Condensation",n,(u,v)=>{
            float edge=Pow(Max(Abs(u*2-1),Abs(v*2-1)),6);
            float noise=PerlinNoise(u*16,v*24);
            float streak=PerlinNoise(u*143,v*2.3f);
            float bead=H((int)(u*n),(int)(v*n));
            float fog=.18f+.32f*noise+.21f*streak+edge*.4f;
            return new Color(.11f+bead*.28f,.14f+bead*.29f,.16f+bead*.3f,fog-.21f*bead);
        });
        rainGlass=Paint("RainGlass","ffffff",.907f);
        rainGlass.SetFloat("_SurfaceType",1);
        rainGlass.SetFloat("_BlendMode",0);
        rainGlass.SetFloat("_EnableBlendModePreserveSpecularLighting",1);
        rainGlass.SetTexture("_BaseColorMap",dirt);
        rainGlass.SetTexture("_NormalMap",relief);
        rainGlass.SetFloat("_NormalScale",.81f);
        rainGlass.renderQueue=3000;
        HDMaterial.ValidateMaterial(rainGlass);
        EditorUtility.SetDirty(rainGlass);
        // A soft, ambiguous shadow in the lit window, painted into the light.
        atticGlass=Paint("BehindCurtains","ffab52",0,2.7f);
        atticGlass.SetTexture("_UnlitColorMap",HouseMap("Lamplight",256,(u,v)=>{
            float dx=u-.635f+.014f*Sin(v*18)+.1f*(v-.5f);
            float head=Sqrt(dx*dx+Pow((v-.519f)*.87f,2));
            float shadow=SmoothStep(0,1,InverseLerp(.067f,.117f,head));
            float hair=SmoothStep(0,1,InverseLerp(.071f,.124f,Abs(dx)+.007f*Sin(u*190)+Max(0,v-.532f)));
            if(v<.52f)shadow=Min(shadow,hair);
            float shoulder=SmoothStep(0,1,InverseLerp(.307f,.392f,v+dx*dx*2.35f));
            float spot=1.1f-.86f*(Pow(u-.54f,2)+Pow(v-.44f,2));
            float light=spot*Lerp(.19f,1,Min(shadow,shoulder));
            return new Color(light,light,light,1);
        }));
        HDMaterial.ValidateMaterial(atticGlass);
        EditorUtility.SetDirty(atticGlass);
    }

    void House()
    {
        var state=R.state;
        R.InitState(1907);
        siding=Finish("Clapboard","d4d6c9","weathered_plank_siding",2.38f,.76f);
        ivory=Finish("Chalk","ffebcf","weathered_peeling_timber",1.87f,.66f);
        moss=Finish("Verdigris","74817b","weathered_peeling_timber",2.28f,.59f);
        oak=Finish("OldOak","95644c","weathered_brown_planks",2.34f,.73f);
        deck=Finish("Rainwood","968477","weathered_brown_planks",2.77f,.9f);
        tiles=Finish("Shingles","b3b8be","roof_slates_02",3.6f,.93f,"1k");
        brick=Finish("ChimneyBrick","b09183","worn_brick_wall",2.7f,.56f,"1k");
        bronze=Paint("TarnishedBrass","986d42",.413f);bronze.SetFloat("_Metallic",.58f);
        zinc=Paint("RainPipe","434b50",.62f);zinc.SetFloat("_Metallic",.58f);
        pane=Paint("OldGlass","10161e",.95f);
        lace=Paint("FadedLinen","6c6353",.07f);
        atticLace=Paint("AtticLinen","bf6835",0,.38f);

        bronze.SetTexture("_BaseColorMap",HouseMap("Patina",256,(u,v)=>{
            float oxidation=PerlinNoise(u*8,v*9)+.35f*PerlinNoise(u*66,v*80);
            float wear=.51f+.48f*PerlinNoise(u*139,v*173);
            float stain=SmoothStep(0,1,InverseLerp(.53f,.96f,oxidation));
            return Color.Lerp(new Color(wear,wear,wear,1),new Color(.23f,.46f,.39f,1),stain);
        }));
        bronze.SetColor("_BaseColor",new Color(.95f,.71f,.394f,1));
        HDMaterial.ValidateMaterial(bronze);
        textureScale[bronze]=.38f;
        Glazing();
        PrepareAging();
        Group("House");
        Hit(0,3.4f,7.5f,13,6.8f,9);
        Hit(-3.55f,3.4f,3,5.9f,6.8f,2.6f);
        Box(brick,0,.23f,7.5f,13.14f,.64f,9.14f);
        Box(brick,-3.55f,.23f,2.25f,6.04f,.64f,1.25f);
        Box(black,0,3.68f,7.5f,12.24f,6.32f,8.24f);
        Box(black,-3.55f,3.68f,2.76f,5.14f,6.32f,1.36f);
        Box(siding,-.66f,3.68f,2.35f,.14f,6.32f,1.3f);
        WallFace("Bay",-3.55f,1.7f,0,5.9f,new[]{-1.29f,1.29f});
        WallFace("Lobby",2.95f,3,0,7.1f,new[]{-1.55f,1.93f},true);
        WallFace("West",-6.5f,6.85f,90,10.3f,new[]{-3.36f,0,3.36f});
        WallFace("East",6.5f,7.5f,-90,9,new[]{-2.9f,0,2.9f});
        WallFace("Back",0,12,180,13,new[]{-4.78f,-1.55f,1.72f,4.74f});
        Group("Dormers");
        FinishRunoff();
        Pitch(-3.55f,1.7f,12,6.8f,2.95f,3.82f,false);
        Pitch(2.95f,3,12,6.8f,3.55f,2.83f,false);
        Sash(-3.55f,8.15f,1.7f,true,true);
        Oculus(2.95f,7.98f,2.92f);
        Stack(4.48f,7.55f,10.74f);
        Stack(-5.14f,10.5f,10.18f);
        Drain(-6.32f,1.46f,-1);Drain(6.29f,2.77f,1);
        Drain(-.81f,1.46f,1);
        Entrance();
        AgeHouse();
        RearWing();
        R.state=state;
    }

    // The original porch stays on the path at x=1.26. The ground floor
    // extends to z=33.48. The gallery and both bedrooms fit across the rear.
    void RearWing()
    {
        Group("RearWing");
        Hit(0,3.4f,23,22,6.8f,22);
        Box(brick,0,.23f,23,22.14f,.64f,22.14f);
        Box(black,0,3.68f,23,21.31f,6.32f,21.31f);
        // Reuse recessed window bays, their rain masks and aged timber meshes.
        void Bay(string source,string name,float x,float z,float yaw,float scale){
            var section=Object.Instantiate(GameObject.Find(source),root);
            section.name=name;
            section.transform.SetPositionAndRotation(new V(x,0,z),Q.Euler(0,yaw,0));
            section.transform.localScale=new V(scale,1,1);
        }
        GameObject.Find("VillaBack").SetActive(false);
        foreach(int s in new[]{-1,1}){
            Bay("VillaBay","Return "+s,s*8.75f,12,0,4.5f/5.9f);
            Bay("VillaWest","Rear "+s,s*5.5f,34,180,11/10.3f);
            foreach(float z in new[]{17.5f,28.5f})
                Bay("VillaWest","Side "+s+" "+z,s*11,z,-90*s,11/10.3f);
            Pitch(s*5.5f,12,34,6.8f,5.5f,4.02f,false);
            Drain(s*10.81f,11.74f,s);
            Box(ivory,s*11.043f,3.72f,23,.13f,6.2f,.18f);
            Stack(s*6.84f,s<0?18.4f:28.9f,11.12f);
        }
        Box(moss,0,3.72f,34.04f,.21f,6.21f,.112f);
    }

    // Local -Z points outside on every wall. Keep a real recess behind each sash.
    void WallFace(string name,float x,float z,float yaw,float w,float[] centers,bool entry=false)
    {
        Group("Villa"+name);
        StartWall(w);
        root.SetPositionAndRotation(new V(x,0,z),Q.Euler(0,yaw,0));
        void Boards(float a,float b,float low,float high){
            if(b-a<.005f||high-low<.005f)return;
            // Keep the backing recessed where a course of siding has split.
            bool broken=yaw==0 && low<1 && (entry?a>-.7f&&b<2:Abs(a+b)<.01f);
            if(broken){
                float seam=entry?1.36f:2.21f;
                float x=(a+b)*.5f;
                Box(siding,x,(low+seam)*.5f,.081f,b-a,seam-low,.162f);
                Box(siding,x,(high+seam+.17f)*.5f,.081f,b-a,high-seam-.17f,.162f);
                Box(black,x,seam+.085f,.119f,b-a,.17f,.035f);
                foreach(int s in new[]{-1,1})
                    Splinter(siding,new V(x,seam+.085f,.013f),b-a,.165f,.028f,0,s,entry?.26f:-.105f,entry?.16f:.249f);
            }else Box(siding,(a+b)/2,(low+high)/2,.081f,b-a,high-low,.162f);
            for(float y=.51f;y<high-.01f;y+=.17f)
                if(y>low)Box(siding,(a+b)/2,y,0,b-a,.016f,.025f);
        }
        foreach(float y in new[]{2.04f,5.15f}){
            float prev=-w/2,low=y<3?.53f:3.61f,high=y<3?3.61f:6.8f;
            foreach(float mid in centers){
                bool door=entry&&mid==centers[0]&&y<3;
                float half=door?.91f:.64f;
                Boards(prev,mid-half,low,high);
                if(!door){
                    Boards(mid-half,mid+half,low,y-.91f);
                    Sash(mid,y,0,false,yaw==0);
                    Stain(mid,y-.973f,2.33f,.68f+.08f*Cos(mid*3));
                    Stain(mid,y+1.47f,2.52f,.42f);
                }
                Boards(mid-half,mid+half,door?3.16f:y+.91f,high);
                prev=mid+half;
            }
            Boards(prev,w/2,low,high);
        }
        for(float column=-w*.5f+.31f;column<w*.5f;column+=1.72f){
            if(!entry||column>.18f)Stain(column,.621f,2.41f,.57f+.15f*Cos(7*column),true);
            Stain(column,6.655f,2.97f,.55f+.14f*Sin(6*column));
        }
        foreach(float y in new[]{.58f,3.64f,6.7f}){
            float len=entry&&y<1?w-2.97f:w;
            float mid=(w-len)*.5f;
            Box(moss,mid,y,-.046f,len,.144f,.113f);
            Box(ivory,mid,y+.076f,-.078f,len,.035f,.14f);
            Box(zinc,mid,y+.104f,-.071f,len,.021f,.169f);
        }
        foreach(int s in new[]{-1,1}){
            Box(moss,s*(w/2-.066f),3.63f,-.052f,.236f,6.26f,.12f);
            Box(ivory,s*(w/2-.148f),3.64f,-.121f,.035f,6.25f,.03f);
        }
    }

    void Curtain(float x,float y,float z,float w,float h,int side,bool lit)
    {
        var verts=new List<V>();var tris=new List<int>();
        float width=Rand(.27f,.94f),pull=Rand(.06f,.41f);
        if(lit)width=side<0?.59f:.48f;
        for(int j=0;j<=10;j++)for(int i=0;i<=16;i++){
            float u=i/16f,v=j/10f;
            float fold=Sin(u*23+.5f*Sin(v*5));
            float span=width*(1-pull*Sin(v*PI))+.053f*Sin(v*5);
            verts.Add(new V(x+side*w*(1-u*span),y+h*(1-1.99f*v)+.035f*v*fold,z+.031f*fold+.025f*Sin(v*PI)));
            if(i*j==0)continue;
            int k=verts.Count-1;
            if(side>0)tris.AddRange(new[]{k-18,k,k-17,k-18,k-1,k});
            else tris.AddRange(new[]{k-18,k-17,k,k-18,k,k-1});
        }
        var mesh=new Mesh();mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
        Part(lit?atticLace:lace,mesh,V.zero,V.one,Q.identity);
    }

    void Sash(float x,float y,float z,bool attic,bool ornate)
    {
        float w=attic?.48f:.64f,h=attic?.62f:.91f;
        if(attic)z-=.26f;
        Box(rainGlass,x,y,z+.022f,w*2,h*2,.004f);
        if(attic){
            var light=new Mesh();
            light.vertices=new[]{new V(-w,-h,0),new V(-w,h,0),new V(w,h,0),new V(w,-h,0)};
            light.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            light.triangles=new[]{0,1,2,2,3,0};light.RecalculateNormals();
            Part(atticGlass,light,new V(x,y,z+.19f),V.one,Q.identity);
        }else Box(pane,x,y,z+.205f,w*2+.04f,h*2+.04f,.025f);
        foreach(int s in new[]{-1,1}){
            if(attic||Rand(0,1)<.85f)Curtain(x,y,z+.108f,w,h,s,attic);
            Box(moss,x+s*w,y,z+.077f,.089f,2*h+.1f,.252f);
            Box(moss,x,y+s*h,z+.084f,2*w,.09f,.26f);
            Box(ivory,x+s*(w+.06f),y,z-.077f,.151f,2*h+.34f,.108f);
            Box(moss,x+s*(w+.12f),y,z-.141f,.042f,2*h+.28f,.045f);
            Box(ivory,x+s*w*.5f,y+h*.72f,z-.024f,.029f,h*.52f,.047f);
            if(ornate){
                Box(ivory,x+s*(w+.061f),y-h-.19f,z-.083f,.106f,.106f,.1f,45);
                Box(moss,x+s*(w+.055f),y+h,z-.154f,.119f,.119f,.058f,45);
            }
        }
        Box(ivory,x,y,z-.029f,.058f,h*2,.082f);
        Box(ivory,x,y+.46f*h,z-.032f,w*2,.076f,.092f);
        Box(moss,x,y-h-.11f,z-.092f,w*2,.16f,.091f);
        Box(ivory,x,y-h-.058f,z-.113f,w*2+.47f,.087f,.35f);
        Box(zinc,x,y-h-.007f,z-.115f,w*2+.48f,.018f,.36f);
        Box(moss,x,y+h+.084f,z-.073f,w*2+.34f,.189f,.16f);
        Box(ivory,x,y+h+.175f,z-.106f,w*2+.49f,.064f,.244f);
        Box(zinc,x,y+h+.218f,z-.095f,w*2+.55f,.033f,.303f);
        if(!ornate)return;
        for(int k=-3;k<=3;k++)
            Box(ivory,x+k*.152f,y+h+.084f,z-.167f,.074f,.074f,.034f,45);
        if(x<0&&!attic&&y<3){
            // Only the far bay was nailed shut.
            for(int k=0;k<3;k++){
                float cy=y-.58f+.46f*k,angle=k==1?13:-7;
                if(k==1){
                    foreach(int s in new[]{-1,1}){
                        float rot=s>0?angle:angle-6;
                        Splinter(deck,new V(x,cy+(s<0?-.081f:0),z-.215f),1.72f,.161f,.05f,rot,s,.06f,.31f);
                    }
                }else Box(deck,x,cy,z-.214f,1.72f,.162f,.049f,angle);
                foreach(int s in new[]{-1,1})
                    Box(zinc,x+s*.698f,cy+s*.698f*Tan(angle*Deg2Rad),z-.243f,.027f,.027f,.012f);
            }
        }
    }
}
