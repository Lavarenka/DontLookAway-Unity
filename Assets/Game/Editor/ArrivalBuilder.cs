using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;
using R = UnityEngine.Random;

public partial class ArrivalBuilder
{
    const string Dir = "Assets/Game/";
    const string ScenePath = Dir + "Arrival.unity";
    readonly Dictionary<string,Material> palette = new();
    readonly Dictionary<Material,List<CombineInstance>> parts = new();
    Mesh cube, round, ball;
    Transform root;
    Material wood, trim, roof, black, wall, warm, bark, pine, ground, road;
    static float Rand(float a,float b) => R.Range(a,b);
    static Mesh Primitive(PrimitiveType type)
    {
        var go=GameObject.CreatePrimitive(type);
        var mesh=go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return mesh;
    }
    static Transform Node(string name,Transform parent=null)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        return t;
    }
    static void Save(Object obj,string key)
    {
        string path=Dir+"Blockout/"+key+".asset";
        var existing=AssetDatabase.LoadMainAssetAtPath(path);
        if(existing) EditorUtility.CopySerialized(obj,existing);
        else AssetDatabase.CreateAsset(obj,path);
    }
    Material Paint(string id,string hex,float gloss=.24f,float glow=0)
    {
        if(palette.TryGetValue(id,out var found)) return found;
        string file=Dir+"Blockout/"+id+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(!m) {
            m=new Material(Shader.Find(glow>0?"HDRP/Unlit":"HDRP/Lit"));
            AssetDatabase.CreateAsset(m,file);
        }
        m.shader=Shader.Find(glow>0?"HDRP/Unlit":"HDRP/Lit");
        ColorUtility.TryParseHtmlString("#"+hex,out var c);
        if(glow>0) m.SetColor("_UnlitColor",c*glow);
        else {m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",gloss);}
        HDMaterial.ValidateMaterial(m);
        EditorUtility.SetDirty(m);
        return palette[id]=m;
    }
    void Part(Material m,Mesh mesh,V pos,V size,Q rot)
    {
        if(!parts.ContainsKey(m)) parts[m]=new();
        parts[m].Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(pos,rot,size)});
    }
    void Box(Material m,float x,float y,float z,float w,float h,float d,float tilt=0)
        =>Part(m,cube,new V(x,y,z),new V(w,h,d),Q.Euler(0,0,tilt));
    void Beam(Material m,V a,V b,float w,float d=0)
        =>Part(m,cube,(a+b)/2,new V(w,(a-b).magnitude,d==0?w:d),Q.FromToRotation(V.up,b-a));
    void Hit(float x,float y,float z,float w,float h,float d)
    {
        var c=root.gameObject.AddComponent<BoxCollider>();
        c.center=new V(x,y,z);c.size=new V(w,h,d);
    }
    void Group(string id)
    {
        foreach(var pair in parts) {
            string key=root.name+"_"+pair.Key.name;
            var mesh=new Mesh{name=key,indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(pair.Value.ToArray());
            ProjectUV(mesh,pair.Key);
            Save(mesh,key);
            var t=Node(pair.Key.name,root);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"Blockout/"+key+".asset");
            var mr=t.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial=pair.Key;
            if(root.name=="Sky") mr.shadowCastingMode=ShadowCastingMode.Off;
        }
        parts.Clear();
        if(id!=null) root=Node(id);
    }
    void Window(float x,float y,float z,bool lit=false,float w=1.32f,float h=1.88f)
    {
        Box(trim,x,y,z,w+.24f,h+.26f,.14f);
        Box(lit?warm:black,x,y,z-.08f,w,h,.06f);
        Box(wood,x,y,z-.13f,.064f,h,.06f);
        Box(wood,x,y+.23f,z-.13f,w,.065f,.06f);
        Box(trim,x,y-h/2-.1f,z-.09f,w+.45f,.13f,.33f);
        Box(wood,x,y+h/2+.18f,z,w+.46f,.12f,.27f);
        if(lit) for(int i=0;i<6;i++) Box(wood,x-w*.5f+.04f+i*.057f,y,z-.12f,.035f,h,.03f);
    }
    void Gable(float x,float z,float baseY,float w,float h,float depth)
    {
        for(int i=0;i<36;i++) Box(wall,x,baseY+(i+.5f)*h/36,z+depth/2,w*(1-i/36f),h/36+.003f,depth);
        foreach(int s in new[]{-1,1}) {
            V top=new V(x,baseY+h+.15f,z+depth/2);
            V end=new V(x+s*(w/2+.46f),baseY-.27f,z+depth/2);
            Beam(roof,top,end,.24f,depth+1.04f);
            Beam(trim,top-V.forward*(depth/2+.54f),end-V.forward*(depth/2+.54f),.18f,.1f);
        }
    }
    const string Art=Dir+"Yard/";
    Material stone, metal, twig, sprig, wash;
    readonly Dictionary<Material,float> textureScale=new();
    readonly Dictionary<string,Mesh> grove=new();

    void Surface(Material m,string diffuse,float meters,string normal=null,bool branches=false,string folder=Art)
    {
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+diffuse);
        if(!tex)throw new FileNotFoundException(diffuse);
        m.SetTexture("_BaseColorMap",tex);
        if(normal!=null){
            var ti=(TextureImporter)AssetImporter.GetAtPath(folder+normal);
            if(ti.textureType!=TextureImporterType.NormalMap){
                ti.textureType=TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            m.SetTexture("_NormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+normal));
            m.SetFloat("_NormalScale",.68f);
        }
        if(branches){
            m.SetFloat("_AlphaCutoffEnable",1);
            m.SetFloat("_AlphaCutoff",.41f);
            var import=(TextureImporter)AssetImporter.GetAtPath(folder+diffuse);
            if(import.mipMapsPreserveCoverage||!import.alphaIsTransparency){
                import.mipMapsPreserveCoverage=false;
                import.alphaTestReferenceValue=.54f;
                import.alphaIsTransparency=true;
                import.SaveAndReimport();
            }
            m.SetFloat("_DoubleSidedEnable",1);
            tex.mipMapBias=-.65f;
            m.enableInstancing=true;
        }
        if(meters>0)textureScale[m]=meters;
        HDMaterial.ValidateMaterial(m);
        EditorUtility.SetDirty(m);
    }
    void ProjectUV(Mesh mesh,Material m)
    {
        if(!textureScale.TryGetValue(m,out var scale))return;
        var v=mesh.vertices;var n=mesh.normals;var uv=new Vector2[v.Length];
        for(int i=0;i<v.Length;i++){
            V p=v[i]/scale,a=n[i];
            uv[i]=Abs(a.y)>.72f?new Vector2(p.x,p.z):
                new Vector2(Abs(a.x)>Abs(a.z)?p.z:p.x,p.y);
            if(m==wood && (root.name=="Boundary"||root.name=="Gate"))uv[i]=new Vector2(uv[i].y,uv[i].x);
        }
        mesh.uv=uv;mesh.RecalculateTangents();
    }
    void PrepareYard()
    {
        stone=Paint("Masonry","bfb9b2");
        metal=Paint("Patina","9f9588",.46f);
        wash=Paint("OldWhite","beb8a3");
        twig=Paint("PineSpray","aabbc5",.08f);
        sprig=Paint("FirSpray","a8bab7",.08f);
        Surface(ground,"forest_ground_04_diff_1k.jpg",3.5f,"forest_ground_04_nor_gl_1k.jpg");
        Surface(road,"gravelly_sand_diff_1k.jpg",2.8f,"gravelly_sand_nor_gl_1k.jpg");
        Surface(stone,"rustic_stone_wall_02_diff_2k.jpg",2.6f,"rustic_stone_wall_02_nor_gl_2k.jpg");
        Surface(metal,"rusty_metal_03_diff_2k.jpg",.8f,"rusty_metal_03_nor_gl_2k.jpg");
        foreach(var m in new[]{wall,wash,trim}) Surface(m,"wood_peeling_paint_weathered-Diffuse.jpg",2.25f,"wood_peeling_paint_weathered-nor_gl.jpg");
        Surface(wood,"wood_table_worn-Diffuse.jpg",1.55f,"wood_table_worn-nor_gl.jpg");
        Surface(bark,"pine_tree_01_bark_diff_1k.jpg",2);
        Surface(sprig,"fir_sapling_medium_twigs_rgba_1k.png",0,null,true);
        // Both simplified crowns are mapped to the fir atlas in the source project.
        Surface(twig,"fir_sapling_medium_twigs_rgba_1k.png",0,null,true);
        foreach(string key in new[]{"fir","fir_crown","pine","pine_crown"}){
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Art+key+".obj");
            grove[key]=asset.GetComponentInChildren<MeshFilter>().sharedMesh;
        }
    }
    void Conifer(float x,float z,float h)
    {
        string type=h>13?"pine":"fir";
        var tree=Node(type,root);
        tree.localPosition=new V(x,-.15f,z);
        tree.localRotation=Q.Euler(Rand(-3,3),Rand(0,360),Rand(-3,3));
        tree.localScale=V.one*(h/grove[type+"_crown"].bounds.max.y);

        var renderers=new List<Renderer>();
        foreach(string key in new[]{type,type+"_crown"}){
            var t=Node(key,tree);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=grove[key];
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=(key==type)?bark:(type=="pine"?twig:sprig);
            if(Abs(x)>22||Abs(z)>27)r.shadowCastingMode=ShadowCastingMode.Off;
            renderers.Add(r);
        }
        var lod=tree.gameObject.AddComponent<LODGroup>();
        lod.SetLODs(new[]{new LOD(.125f,renderers.ToArray())});
        lod.RecalculateBounds();
    }
    void Yard()
    {
        Group("Well");
        root.position=new V(-3.5f,0,-3.55f);
        Hit(0,.56f,0,1.75f,1.12f,1.75f);
        for(int level=0;level<5;level++)for(int j=0;j<16;j++){
            float a=(j+.5f*(level%2))*PI/8;
            Part(level==4?trim:stone,cube,new V(.8f*Sin(a),.11f+.214f*level,.8f*Cos(a)),
                new V(.324f,.207f,level==4?.37f:.29f),Q.Euler(0,a*Rad2Deg,0));
        }
        Part(black,round,new V(0,.54f,0),new V(1.42f,.013f,1.42f),Q.identity);
        foreach(int s in new[]{-1,1}){
            Box(wood,s*.84f,1.74f,0,.16f,1.64f,.18f);
            Box(roof,.55f*s,2.68f,0,1.35f,.12f,1.84f,-s*31);
            foreach(float z in new[]{-.87f,.87f})Box(wood,.55f*s,2.63f,z,1.38f,.12f,.12f,-s*31);
        }
        Part(wood,round,new V(0,1.75f,0),new V(.21f,1.08f,.21f),Q.Euler(0,0,90));
        for(int i=-5;i<6;i++)Part(trim,round,new V(i*.033f,1.75f,0),new V(.255f,.014f,.255f),Q.Euler(0,0,90));
        Box(trim,0,1.13f,-.11f,.025f,1.2f,.025f);
        Box(metal,1.12f,1.6f,0,.044f,.33f,.044f);Box(metal,1.22f,1.44f,0,.25f,.048f,.048f);
        Group("Swing");
        root.position=new V(5.59f,0,-2.15f);
        root.rotation=Q.Euler(0,31,0);
        Box(wash,0,2.8f,0,3.74f,.17f,.17f);
        foreach(float x in new[]{-1.51f,1.51f}){
            foreach(int s in new[]{-1,1})Beam(wash,new V(x,0,s*.98f),new V(x,2.97f,-s*.05f),.144f);
            Box(wash,x,1.18f,0,.113f,.14f,1.43f); Hit(x,1.21f,0,.2f,2.42f,1.86f);
        }
        foreach(int side in new[]{-1,1}){
            foreach(float x in new[]{-.33f,.33f}){
                float sx=.67f*side+x;
                Box(metal,sx,2.81f,0,.077f,.22f,.22f);
                Beam(wash,new V(sx,2.78f,0),new V(sx,side<0?.52f:1.35f+x,.04f),.036f);
            }
        }
        Box(trim,-.67f,.51f,.04f,.82f,.072f,.38f);
        Hit(-.67f,.4f,.04f,.82f,.8f,.35f);
        Group("Shed");
        root.position=new V(-8.56f,0,1.16f);
        root.rotation=Q.Euler(0,21,0);
        Hit(0,1.4f,0,3.22f,2.8f,3.35f);
        Box(wood,0,1.3f,0,3.2f,2.6f,3.34f);
        Gable(0,-1.68f,2.6f,3.2f,1.1f,3.36f);
        for(int i=0;i<16;i++)Box(i%4==0?trim:wood,i*.2f-1.5f,1.26f,-1.694f,.19f,2.5f,.047f);
        Box(black,-.52f,1.12f,-1.733f,1.41f,2.24f,.04f);
        Box(wood,-.61f,1.08f,-1.79f,1.12f,2.14f,.08f);
        Box(trim,-.61f,1.1f,-1.85f,.12f,2.08f,.06f,-28);
        foreach(float y in new[]{.23f,1.97f})Box(trim,-.61f,y,-1.85f,1.14f,.14f,.07f);
        Window(.85f,1.58f,-1.74f,false,.81f,.64f);
        Group("Gardening");
        // A ladder, flower pots and a stack of firewood flank the porch.
        for(int i=0;i<4;i++)for(int j=0;j<6-i;j++){
            var p=new V(3.94f+i*.135f+j*.29f,.156f+i*.24f,2.2f+Rand(-.11f,.11f));
            Part(bark,round,p,new V(.28f,.58f,.28f),Q.Euler(90,0,0));
            Part(trim,round,p-V.forward*.58f,new V(.235f,.006f,.235f),Q.Euler(90,0,0));
        }
        Hit(4.66f,.49f,2.2f,1.7f,.98f,1.21f);
        foreach(float x in new[]{-.94f,-1.57f}){
            Part(metal,round,new V(x,.234f,.55f),new V(.45f,.238f,.45f),Q.identity);
            Part(trim,round,new V(x,.437f,.55f),new V(.5f,.037f,.5f),Q.identity);
            Part(ground,round,new V(x,.477f,.55f),new V(.431f,.01f,.431f),Q.identity);
            for(int i=0;i<12;i++)Beam(bark,new V(x,.47f,.55f),new V(x+Rand(-.3f,.3f),Rand(.63f,1.06f),.55f+Rand(-.27f,.27f)),.013f);
        }
        foreach(float x in new[]{-6.19f,-5.67f})Beam(wood,new V(x,0,.57f),new V(x,3.55f,1.34f),.07f);
        for(int j=1;j<11;j++)Box(trim,-5.93f,j*.33f,.57f+j*.0716f,.55f,.053f,.08f);
        Group("Garden");
        for(int i=0;i<3;i++){
            float x=-5.2f+i*3.3f;
            Box(ground,x,.13f,14.68f,2.72f,.25f,1.48f);
            foreach(float sign in new[]{-1,1}){
                Box(wood,x+sign*1.4f,.18f,14.68f,.08f,.32f,1.64f);
                Box(wood,x,.18f,14.68f+sign*.78f,2.84f,.32f,.08f);
            }
            for(int j=0;j<22;j++){
                float xx=x+Rand(-1.3f,1.3f),zz=14.68f+Rand(-.66f,.66f);
                for(int s=0;s<4;s++)Beam(pine,new V(xx,.21f,zz),new V(xx+Rand(-.18f,.18f),Rand(.32f,.75f),zz+Rand(-.14f,.14f)),.033f);
            }
        }
        Footpath();
        for(int i=0;i<42;i++)_ = R.value;
        for(int i=0;i<96;i++){
            float x=Rand(-10,10),z=Rand(-8,16);
            if(Abs(x-1.4f)<1.43f|| (z>0&&Abs(x)<7))continue;
            float r=Rand(.07f,.29f);
            Part(stone,ball,new V(x,0,z),new V(r*1.33f,r*.84f,r),R.rotation);
        }
        Group("Details");
        Box(metal,.815f,1.58f,2.58f,.13f,.34f,.057f);
        Part(trim,ball,new V(.815f,1.63f,2.52f),V.one*.133f,Q.identity);
        Box(wood,1.4f,.522f,1.91f,1.35f,.022f,.65f);
        Box(stone,0,.25f,7.5f,13.16f,.58f,9.15f);
        Box(stone,-3.55f,.25f,3,6.03f,.58f,2.71f);
        foreach(float x in new[]{-6.36f,-.73f,6.32f}){
            float z=x<0?1.41f:2.77f;
            Part(metal,round,new V(x,3.44f,z),new V(.12f,3.22f,.12f),Q.identity);
            for(int j=0;j<5;j++)Part(metal,round,new V(x,.65f+j*1.36f,z),new V(.147f,.035f,.147f),Q.identity);
        }
        foreach(float x in new[]{-4.84f,-2.26f,4.88f}){
            float z=x<0?1.42f:2.73f;
            foreach(int s in new[]{-1,1}){
                Box(wood,x+1.135f*s,2.04f,z,.598f,2.17f,.064f);
                for(int i=0;i<16;i++)Box(trim,x+1.135f*s,.98f+i*.133f,z-.06f,.55f,.043f,.068f);
            }
        }
        foreach(float x in new[]{-.19f,2.99f}){
            Box(wash,x,.78f,.44f,.288f,.54f,.29f);
            Box(wash,x,3.22f,.44f,.35f,.21f,.35f);
            Beam(wood,new V(x,2.52f,.44f),new V(1.4f+(x-1.4f)*.52f,3.31f,.44f),.124f);
        }
        for(int i=0;i<10;i++)Box(wood,-.14f+i*.34f,3.26f,.411f,.26f,.12f,.215f);
        foreach(float y in new[]{2.869f,3.23f})Box(metal,1.4f,y,1.23f,.34f,.068f,.34f);
        foreach(float x in new[]{1.27f,1.53f})foreach(float z in new[]{1.1f,1.36f})Box(metal,x,3.04f,z,.024f,.35f,.024f);
    }

    void House()
    {
        Group("House");root.position=V.forward*3;
        Box(wall,0,3.4f,4.5f,13,6.8f,9);
        Box(wall,-3.55f,3.4f,0,5.9f,6.8f,2.6f);
        Hit(0,3.4f,4.5f,13,6.8f,9);
        Hit(-3.55f,3.4f,0,5.9f,6.8f,2.6f);
        Gable(-3.55f,-1.31f,6.8f,5.9f,3.42f,10.31f);
        Gable(2.95f,0,6.8f,7.1f,2.48f,9);
        Box(wood,4.64f,8.7f,5,1,3.8f,1);
        Box(roof,4.64f,10.61f,5,1.26f,.18f,1.26f);
        for(int i=0;i<40;i++){
            float y=i*.17f;
            Box(wood,-3.55f,y,-1.315f,5.9f,.018f,.032f);
            Box(wood,2.95f,y,-.016f,7.1f,.018f,.032f);
        }
        foreach(float y in new[]{.34f,3.68f,6.71f}){
            Box(wood,0,y,4.5f,13.23f,.19f,9.23f);
            Box(wood,-3.55f,y,-.66f,6.08f,.19f,1.54f);
        }
        foreach(float x in new[]{-6.42f,-.69f,6.42f}) Box(trim,x,3.44f,x<0?-1.36f:-.08f,.2f,6.76f,.18f);
        foreach(float y in new[]{2.04f,5.15f}){
            Window(-4.84f,y,-1.38f);Window(-2.26f,y,-1.38f);
            Window(4.88f,y,-.07f);
            if(y>3)Window(1.36f,y,-.07f);
            foreach(int side in new[]{-1,1})foreach(float z in new[]{1.8f,4.5f,7.2f}){
                Box(trim,6.53f*side,y,z,.14f,2,1.47f);
                Box(black,6.63f*side,y,z,.09f,1.79f,1.26f);
                Box(wood,6.7f*side,y,z,.07f,1.8f,.07f);
            }
        }
        Window(-3.55f,8.03f,-1.4f,true,1,1.28f);
        Window(2.95f,7.72f,-.08f,false,.78f,.85f);
        Group("Porch");root.position=V.forward*3;
        Box(trim,1.36f,1.85f,-.11f,1.94f,2.82f,.2f);
        Box(wood,1.26f,1.84f,-.23f,1.32f,2.61f,.09f);
        Box(black,2.11f,1.96f,-.24f,.26f,2.24f,.1f);
        foreach(float x in new[]{.99f,1.53f}) foreach(float y in new[]{1.25f,2.42f})Box(wall,x,y,-.29f,.44f,.93f,.05f);
        Box(trim,.73f,1.6f,-.36f,.08f,.27f,.08f);
        Box(wood,1.4f,.26f,-1.38f,3.62f,.52f,2.76f);
        Hit(1.4f,.26f,-1.38f,3.62f,.52f,2.76f);
        for(int i=0;i<3;i++){
            float h=.13f*(3-i),z=-2.94f-i*.36f;
            Box(wood,1.4f,h/2,z,2.46f,h,.36f);Hit(1.4f,h/2,z,2.46f,h,.36f);
        }
        foreach(float x in new[]{-.19f,2.99f}){
            Box(trim,x,1.96f,-2.56f,.2f,3.1f,.2f);
            Box(wood,x,1.51f,-1.42f,.16f,.14f,2.58f);
            for(int n=1;n<10;n++) Box(wood,x,1,-n*.24f,.068f,.98f,.068f);
            Hit(x,1.1f,-1.42f,.2f,2.2f,2.58f);
        }
        Part(roof,cube,new V(1.4f,3.55f,-1.4f),new V(4,.21f,3.38f),Q.Euler(-9,0,0));
        Box(warm,1.4f,3.04f,-1.77f,.19f,.28f,.19f);
    }

    void Trees(float x,float z,float h,bool fir)
    {
        if(fir){Conifer(x,z,h);if(Abs(x)<11&&z>-9&&z<17)Hit(x,2,z,.55f,4,.55f);return;}
        Snag(new V(x,0,z),h,Abs(x)<11&&z>-10&&z<17);
        if(Abs(x)<11&&z>-9&&z<14) Hit(x,2,z,.4f,4,.4f);
    }
    void Grounds()
    {
        Group("Street");
        Roadbed();
        // Preserve the original seeded layout of the trees and fences.
        for(int i=0;i<360;i++)_ = R.value;
        for(int i=0;i<6;i++){
            float z=-11-i*13;
            Box(bark,-3.4f,3.45f,z,.23f,6.9f,.23f);
            Box(wood,-3.4f,6.45f,z,1.8f,.12f,.13f);
            if(i==5)break;
            foreach(float x in new[]{-4.1f,-2.7f}) {
                V Wire(float f)=>new V(x,6.53f-.61f*Sin(f*PI),z-13*f);
                for(int j=0;j<10;j++)Beam(black,Wire(j*.1f),Wire((j+1)*.1f),.033f);
            }
        }
        Group("Boundary");
        void Fence(V a,V b)
        {
            V delta=b-a;
            int n=CeilToInt(delta.magnitude/.207f);
            bool side=Abs(delta.z)>0;
            Hit((a.x+b.x)/2,1.3f,(a.z+b.z)/2,Abs(delta.x)+.13f,3,Abs(delta.z)+.13f);
            for(int j=0;j<n;j++){
                V p=V.Lerp(a,b,(j+.5f)/n);
                float h=Rand(1.32f,1.56f);
                Box(wood,p.x,h/2,p.z,side?.07f:.166f,h,side?.166f:.07f,Rand(-1.7f,1.7f));
                if(j%12==0) Box(trim,p.x,.86f,p.z,.19f,1.72f,.19f);
            }
            foreach(float h in new[]{.38f,1.17f})Beam(bark,a+V.up*h,b+V.up*h,.104f);
        }
        Fence(new V(-11,0,-9),new V(.4f,0,-9));
        Fence(new V(2.4f,0,-9),new V(11,0,-9));
        foreach(float x in new[]{-11,11})Fence(new V(x,0,-9),new V(x,0,17));
        Fence(new V(-11,0,17),new V(11,0,17));
        foreach(float x in new[]{.4f,2.4f}) Box(trim,x,.98f,-9,.24f,1.96f,.24f);
        Group("Forest");
        for(int i=0;i<215;i++){
            float x=Rand(-49,49),z=Rand(-80,48);
            if((Abs(x)<12&&z<19&&z>-11)||Abs(x-1.4f)<4||Abs(z+15)<3.5f)continue;
            Trees(x,z,Rand(7,19),i%4!=0);
        }
        for(int i=0;i<45;i++)Trees((i%2==0?-1:1)*Rand(12,17),Rand(-10,20),Rand(8,17),i%3!=0);
        Trees(-7.8f,-4,10,false);Trees(8.67f,-3,12,false);Trees(-10.35f,8,14,true);Trees(10.39f,9,15,true);
        for(int j=0;j<62;j++){
            float x=Rand(-39,39);
            Trees(x,Rand(19,37),Rand(9,23),true);
        }
        for(int j=0;j<26;j++){
            float x=(j%2==0?1:-1)*Rand(11.8f,18.6f);
            Conifer(x,Rand(-10,18),Rand(4,8));
        }
        for(int j=0;j<46;j++){
            float x=Rand(-22,22);
            Conifer(x,Rand(17.8f,24),Rand(3,7));
        }
        Group("Weeds");
        GroundCover();
    }
    void GroundCover()
    {
        // A single static mesh of tapered, bent blades instead of thousands of cube primitives.
        var verts=new List<V>();
        var indices=new List<int>();
        for(int i=0;i<4100;i++){
            float x=Rand(-11,11),z=Rand(-11,16.7f);
            if((x< -6&&z>-1.3f&&z<3.7f)||(z<1.6f&&Abs(x-1.4f)<Rand(.82f,1.27f))||
                (Abs(x)<6.7f&&z>1.5f&&z<12.2f)||new Vector2(x+3.5f,z+3.55f).magnitude<.89f)continue;
            float height=Rand(.08f,.43f)*(.38f+PerlinNoise(x*.8f+31,z*.8f+43));
            for(int j=0;j<7;j++){
                float a=Rand(0,2*PI);
                V u=new V(Cos(a),0,Sin(a));
                V p=new V(x+Rand(-.11f,.11f),0,z+Rand(-.11f,.11f));
                V side=V.Cross(V.up,u)*Rand(.009f,.023f);
                V up=V.up*height*Rand(.6f,1.17f);
                V knee=p+up*.67f+u*.038f;
                int k=verts.Count;
                verts.Add(p-side);verts.Add(p+side);verts.Add(knee+side*.48f);
                verts.Add(knee-side*.48f);verts.Add(p+up+u*Rand(.06f,.23f));
                indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3,k+3,k+2,k+4});
            }
        }
        var blades=new Mesh{indexFormat=IndexFormat.UInt32};
        blades.SetVertices(verts);blades.SetTriangles(indices,0);blades.RecalculateNormals();
        pine.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(pine);
        Part(pine,blades,V.zero,V.one,Q.identity);
    }
    static Light Lamp(Transform t,string name,V p,LightType type,Color col,float power,float range=16)
    {
        var go=Node(name,t);
        go.localPosition=p;
        var l=go.gameObject.AddComponent<Light>();l.type=type;
        go.gameObject.AddComponent<HDAdditionalLightData>();
        l.color=col;l.range=range;
        l.lightUnit=type==LightType.Directional?LightUnit.Lux:LightUnit.Candela;
        l.intensity=power;
        return l;
    }
    void Props(ArrivalWalk walk)
    {
        Box(black,2.46f,1.06f,-8.81f,.09f,.16f,.135f);
        Group("Gate");
        walk.gate=root;root.position=new V(.4f,0,-9);
        for(int i=0;i<10;i++)Box(wood,.17f+i*.184f,.74f,0,.154f,1.38f,.072f);
        foreach(float y in new[]{.23f,1.14f})Box(trim,1,y,.05f,1.86f,.115f,.069f);
        Beam(trim,new V(.16f,.23f,.05f),new V(1.84f,1.14f,.05f),.12f,.075f);
        walk.barrier=root.gameObject.AddComponent<BoxCollider>();
        walk.barrier.center=new V(1,1.45f,0);walk.barrier.size=new V(2.2f,3,.23f);
        Box(black,1.76f,1.06f,.17f,.065f,.166f,.124f);
        Group("Latch");
        walk.bolt=root;root.SetParent(walk.gate,false);root.localPosition=new V(2.03f,1.06f,.1f);
        Box(Paint("Iron","a8a49c",.63f),-.09f,0,.06f,.46f,.068f,.073f);
        Box(black,-.21f,-.063f,.13f,.043f,.16f,.074f);
        Group("Car");
        walk.car=root;root.position=new V(1.4f,0,-15.24f);
        var steel=Paint("CarPaint","233138",.55f);
        Box(steel,0,.59f,0,1.92f,.62f,4.45f);
        Box(black,0,.94f,.76f,1.87f,.18f,.44f);
        Box(steel,0,1.69f,-.23f,1.88f,.1f,2.26f);
        Box(steel,0,1.1f,-1.65f,1.9f,.34f,.83f);
        foreach(int s in new[]{-1,1}){
            Beam(black,new V(.94f*s,.84f,1.4f),new V(.91f*s,1.66f,.89f),.092f);
            Box(black,.91f*s,1.21f,-.6f,.086f,.86f,.14f);
            Box(black,.91f*s,1.25f,-1.36f,.12f,.84f,.13f);
            foreach(float z in new[]{-1.42f,1.41f})Part(black,round,new V(.91f*s,.34f,z),new V(.68f,.12f,.68f),Q.Euler(0,0,90));
            Box(trim,.63f*s,.74f,2.24f,.36f,.17f,.06f);
        }
        for(int j=0;j<24;j++){
            V Wheel(int i)=>new V(-.46f+.194f*Cos(i*PI/12),.92f+.194f*Sin(i*PI/12),.465f);
            Beam(black,Wheel(j),Wheel(j+1),.032f);
        }
        Box(black,0,1.56f,.71f,.32f,.09f,.044f);
        walk.headlights=new Light[2];
        for(int i=0;i<2;i++){
            var l=Lamp(root,"Headlight",new V(i==0?-.64f:.64f,.74f,2.3f),LightType.Spot,new Color(1,.86f,.68f),620,30);
            l.spotAngle=64;l.innerSpotAngle=25;l.transform.localRotation=Q.Euler(5,0,0);l.enabled=false;
            walk.headlights[i]=l;
        }
        Group("DriverDoor");
        walk.door=root;root.SetParent(walk.car,false);root.localPosition=new V(-.96f,0,.76f);
        Box(steel,0,.69f,-.68f,.095f,.55f,1.36f);
        Box(black,0,1.29f,-1.3f,.06f,.69f,.067f);
        Box(black,0,1.59f,-.67f,.07f,.06f,1.33f);
        Group(null);
    }

    static AudioClip Recording(string file)
    {
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Art+file);
        if(!clip)throw new FileNotFoundException(file);
        return clip;
    }
    void Lighting()
    {
        Group("Sky");
        Part(Paint("Moon","e2efff",glow:2.4f),ball,new V(14,32,29),V.one*2.87f,Q.identity);
        Group(null);
        var sun=Lamp(null,"Moonlight",V.up*20,LightType.Directional,new Color(.56f,.72f,1),1.8f);
        sun.transform.rotation=Q.Euler(29,202,0);sun.shadows=LightShadows.Soft;
        var fill=Lamp(null,"Sky bounce",V.up*18,LightType.Directional,new Color(.58f,.73f,.97f),2.25f);
        fill.transform.rotation=Q.Euler(41,22,0);
        Lamp(null,"Cool haze through the birches",new V(-8.5f,3.15f,-5.65f),LightType.Point,new Color(.4f,.67f,1),17,8);
        Lamp(null,"Reflected sky",new V(-3.55f,4,-4.1f),LightType.Point,new Color(.58f,.77f,1f),38,11);
        Lamp(null,"Swing rim",new V(5.4f,3.2f,-4.5f),LightType.Point,new Color(.54f,.71f,.94f),24,8);
        Lamp(null,"Gate spill",new V(2.52f,2.45f,-7.93f),LightType.Point,new Color(.63f,.78f,1),1.85f,4);
        Lamp(null,"Porch light",new V(1.4f,2.82f,1.15f),LightType.Point,new Color(1,.57f,.32f),15,6);
        Lamp(null,"Attic glow",new V(-3.55f,8,.64f),LightType.Point,new Color(1,.51f,.22f),2,3);
        string path=Dir+"Blockout/Night.asset";
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);}
        T FX<T>() where T:VolumeComponent {
            if(!profile.TryGet(out T component)){component=profile.Add<T>();AssetDatabase.AddObjectToAsset(component,profile);}
            EditorUtility.SetDirty(component);return component;
        }
        FX<VisualEnvironment>().skyType.Override((int)SkyType.HDRI);
        var sky=FX<HDRISky>();
        var cloud=AssetDatabase.LoadAssetAtPath<Cubemap>(ForestArt+"October.exr");
        if(!cloud)throw new System.Exception("Cloud panorama is missing");
        sky.hdriSky.Override(cloud);
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sky.multiplier.Override(.72f);
        sky.exposure.Override(0);
        sky.rotation.Override(73);
        sky.updateMode.Override(EnvironmentUpdateMode.OnDemand);
        var exposure=FX<Exposure>();exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(-.74f);
        var fog=FX<Fog>();fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);
        fog.meanFreePath.Override(22);fog.maximumHeight.Override(9);fog.depthExtent.Override(65);
        fog.albedo.Override(new Color(.5f,.61f,.78f));
        FX<Bloom>().intensity.Override(.25f);
        FX<Vignette>().intensity.Override(.34f);
        EditorUtility.SetDirty(profile);
        var v=Node("October night").gameObject.AddComponent<Volume>();v.isGlobal=true;v.priority=99;v.sharedProfile=profile;
    }
    public static void Build()
    {
        var state=R.state;
        try{new ArrivalBuilder().Run();}finally{R.state=state;}
    }
    void Run()
    {
        R.InitState(2004);
        if(!AssetDatabase.IsValidFolder("Assets/Game/Blockout"))AssetDatabase.CreateFolder("Assets/Game","Blockout");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        cube=Primitive(PrimitiveType.Cube);round=Primitive(PrimitiveType.Cylinder);ball=Primitive(PrimitiveType.Sphere);
        wood=Paint("Timber","ab9e90");trim=Paint("Weathered","989288");roof=Paint("Slate","292c32");
        wall=Paint("Boards","a6a59b");black=Paint("Dark","0e1114");warm=Paint("Amber","ffaf61",.3f,1.85f);
        bark=Paint("Bark","978771");pine=Paint("Needles","343e28");ground=Paint("Soil","898475");road=Paint("Gravel","958f88",.38f);
        PrepareYard();House();Grounds();Yard();
        var player=Node("Misha");
        player.position=new V(1.4f,0,-7.48f);
        var cc=player.gameObject.AddComponent<CharacterController>();
        cc.height=1.76f;cc.center=V.up*.88f;cc.radius=.23f;cc.stepOffset=.23f;
        var walk=player.gameObject.AddComponent<ArrivalWalk>();
        var cam=Node("Eyes",player).gameObject.AddComponent<Camera>();
        cam.transform.localPosition=V.up*1.62f;cam.transform.localRotation=Q.Euler(-21,0,0);
        cam.tag="MainCamera";cam.fieldOfView=68;cam.nearClipPlane=.035f;cam.farClipPlane=220;
        var hdrp=cam.gameObject.AddComponent<HDAdditionalCameraData>();
        hdrp.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
        hdrp.antialiasing=HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cam.gameObject.AddComponent<AudioListener>();
        walk.eyes=cam;
        walk.torch=Lamp(cam.transform,"Flashlight",new V(.1f,-.08f,.14f),LightType.Spot,new Color(1,.92f,.78f),64,15);
        walk.torch.GetComponent<HDAdditionalLightData>().volumetricDimmer=.18f;
        walk.torch.spotAngle=48;walk.torch.innerSpotAngle=19;walk.torch.enabled=false;
        Props(walk);Woodland();Lighting();
        walk.drive=Recording("i_engine.ogg");walk.open=Recording("lock_turn.wav");
        walk.shut=Recording("i_door.ogg");walk.gateShut=Recording("door.wav");
        walk.hinge=Recording("creak.wav");walk.latch=Recording("lock_click.wav");
        walk.wind=Recording("i_wind.ogg");
        walk.steps=Enumerable.Range(0,4).Select(i=>Recording("step"+i+".wav")).ToArray();
        InstallWeather(walk);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new System.Exception("Save failed");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
        Debug.Log("ARRIVAL SAVED");
        EditorSceneManager.OpenScene(ScenePath);
        Check();
    }
    public static void Check()
    {
        var walk=Object.FindAnyObjectByType<ArrivalWalk>();
        var cam=walk.eyes;
        walk.GetComponent<CharacterController>().enabled=false;
        if(!walk.drive||!walk.open||!walk.shut||!walk.hinge||!walk.latch)throw new System.Exception("Missing audio");
        var shot=typeof(ArrivalWalk).GetMethod("Shot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
        cam.targetTexture=rt;
        foreach(var l in walk.headlights)l.enabled=true;
        foreach(float t in new[]{4f,13f,19.9f,23f,24f,25f,26f,27f,28f,29f,30f,31f,32f,33f,34f,35f}){
            shot.Invoke(walk,new object[]{t});
            if(t>23){
                cam.transform.localRotation=Q.identity;
                if(t==24)cam.transform.LookAt(new V(-4,1.55f,-2.7f));
                if(t==25)cam.transform.LookAt(new V(5.59f,1.48f,-2.15f));
                if(t==26){cam.transform.position=new V(4.95f,1.7f,-16);cam.transform.LookAt(new V(0,3.8f,1));}
                if(t==28){cam.transform.position=new V(-5.51f,1.6f,-5.4f);cam.transform.LookAt(new V(-8.5f,1.52f,1));walk.torch.enabled=true;}
                if(t==29){cam.transform.position=new V(5,1.6f,13.7f);cam.transform.LookAt(new V(-3,.86f,14.55f));}
                if(t==30){walk.torch.enabled=false;cam.transform.position=new V(-2,1.62f,-4.85f);cam.transform.LookAt(new V(-7.72f,1.41f,-5.18f));}
                if(t==31){cam.transform.position=new V(7.58f,1.55f,10.5f);cam.transform.LookAt(new V(9,1.25f,15));}
                if(t>=32)walk.torch.enabled=false;
                if(t==32){cam.transform.position=new V(1.4f,1.62f,-8.26f);cam.transform.LookAt(new V(1.4f,0,-4.72f));}
                if(t==33){cam.transform.position=new V(1.4f,1.64f,-9.77f);cam.transform.LookAt(new V(1.4f,.05f,-15.4f));}
                if(t==34){cam.transform.position=new V(4.95f,1.7f,-16);cam.transform.LookAt(new V(0,4,1));}
                if(t==35){cam.transform.position=new V(1.4f,1.62f,-7.31f);cam.transform.LookAt(new V(1.4f,0,-4.8f));walk.torch.enabled=true;}
                if(t==27){cam.transform.position=new V(1.4f,1.62f,-4.65f);cam.transform.LookAt(new V(1.4f,1.89f,2));}
            }
            var weather=Object.FindAnyObjectByType<ArrivalWeather>();
            if(!weather.rainfall||!weather.thunder||weather.foliage.Length<150)throw new System.Exception("Weather bindings");
            weather.ApplyWeather(t,t==34?.86f:0);
            for(int n=0;n<6;n++)cam.Render();
            RenderTexture.active=rt;
            var img=new Texture2D(1280,720,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();
            File.WriteAllBytes("Logs/Arrival"+RoundToInt(t)+".jpg",img.EncodeToJPG(92));
            Object.DestroyImmediate(img);RenderTexture.active=null;
        }
        cam.targetTexture=null;rt.Release();cam.transform.localPosition=V.up*1.62f;
        Physics.SyncTransforms();
        for(int i=0;i<360;i++){
            var dir=Q.Euler(0,i,0)*V.forward;
            if(!Physics.Raycast(new V(1.4f,1,-7.48f),dir,40))throw new System.Exception("Boundary gap "+i);
        }
        foreach(string field in new[]{"motor","air","gateNoise"})
            typeof(ArrivalWalk).GetField(field,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(walk,walk.gameObject.AddComponent<AudioSource>());
        var cc=walk.GetComponent<CharacterController>();
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        typeof(ArrivalWalk).GetField("body",flags).SetValue(walk,cc);
        foreach(float at in new[]{0f,14.3f,17.9f,23f}){
            walk.barrier.enabled=false;cc.enabled=false;
            shot.Invoke(walk,new object[]{at});
            typeof(ArrivalWalk).GetMethod("Finish",flags).Invoke(walk,null);
            Physics.SyncTransforms();
            if(!cc.enabled||!walk.barrier.enabled||walk.transform.position.z < -8)throw new System.Exception("Handoff");
            for(int step=0;step<65;step++)cc.Move(new V(0,-.025f,-.06f));
            if(walk.transform.position.z < -9 || walk.transform.position.z > -8.5f)throw new System.Exception("Latch "+walk.transform.position);
            for(int step=0;step<200;step++)cc.Move(new V(0,-.025f,.06f));
            if(walk.transform.position.z < 2 || walk.transform.position.y < .4f)throw new System.Exception("Porch "+walk.transform.position);
        }
        // Fence continuity, including the corners hidden from the starting position.
        var fence=GameObject.Find("Boundary").GetComponents<BoxCollider>();
        bool Covers(V p)=>walk.barrier.bounds.Contains(p)||fence.Any(f=>f.bounds.Contains(p));
        for(int j=0;j<=440;j++){
            float x=Lerp(-11,11,j/440f),z=Lerp(-9,17,j/440f);
            if(!Covers(new V(x,1,-9))||!Covers(new V(x,1,17))||!Covers(new V(-11,1,z))||!Covers(new V(11,1,z)))
                throw new System.Exception("Fence gap "+j);
        }
        Debug.Log("ARRIVAL CHECK OK");
    }
}