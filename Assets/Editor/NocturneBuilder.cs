using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static UnityEngine.Mathf;
using U = UnityEngine.Object;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class NocturneBuilder
{
    const string Path="Assets/Nocturne/";
    const string Scene=Path+"Nocturne.unity";
    const string Src="Assets/Haven/";
    static Dictionary<string,Material> materials=new();
    static Transform group;
    static Color C(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
    static void Section(string name){group=new GameObject(name).transform;}
    static T Save<T>(T obj, string file) where T:U
    {
        var p=Path+file;
        var old=AssetDatabase.LoadAssetAtPath<T>(p);
        if(old){EditorUtility.CopySerialized(obj,old);U.DestroyImmediate(obj);EditorUtility.SetDirty(old);return old;}
        AssetDatabase.CreateAsset(obj,p);
        return obj;
    }
    static Material Mat(string key,string tint="ffffff",string tex="",float u=1,float v=1,float gloss=.32f,float metal=0)
    {
        if(materials.TryGetValue(key,out var existing))return existing;
        var m=new Material(Shader.Find("HDRP/Lit")){name=key};
        m.SetColor("_BaseColor",C(tint));
        m.SetFloat("_Smoothness",gloss);
        m.SetFloat("_Metallic",metal);
        if(tex!="")
        {
            var diff=AssetDatabase.LoadAssetAtPath<Texture2D>(Source(tex+"-Diffuse.jpg"));
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(Source(tex+"-nor_gl.jpg"));
            var arm=AssetDatabase.LoadAssetAtPath<Texture2D>(Source(tex+"-arm.jpg"));
            m.SetTexture("_BaseColorMap",diff);
            m.SetTextureScale("_BaseColorMap",new Vector2(u,v));
            m.SetTexture("_NormalMap",normal);
            m.SetFloat("_NormalScale",tex=="decrepit_wallpaper"?.52f:tex=="ArmChair_01"?.48f:.83f);
            var mp=Path+tex+"Mask.asset";
            var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(mp);
            if(arm && !mask)
            {
                var p=arm.GetPixels32();
                for(int i=0;i<p.Length;i++)p[i]=new Color32(p[i].b,p[i].r,255,(byte)(255-p[i].g));
                mask=new Texture2D(arm.width,arm.height,TextureFormat.RGBA32,true,true);
                mask.SetPixels32(p);mask.Apply();
                EditorUtility.CompressTexture(mask,TextureFormat.BC7,TextureCompressionQuality.Fast);
                AssetDatabase.CreateAsset(mask,mp);
            }
            if(mask){
                m.SetTexture("_MaskMap",mask);
                m.SetFloat("_SmoothnessRemapMin",gloss*.4f);
                m.SetFloat("_SmoothnessRemapMax",Min(1,gloss+.36f));
            }
        }
        HDMaterial.ValidateMaterial(m);
        materials[key]=Save(m,key+".mat");
        return materials[key];
    }
    static void Glow(Material m,Color c,Texture2D map=null){
        m.SetTexture("_EmissiveColorMap",map);m.SetColor("_EmissiveColor",c);
        HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
    }
    static GameObject Box(string name,V pos,V size, Material mat,bool solid=false,float yaw=0)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name=name;o.transform.parent=group;o.transform.position=pos;
        o.transform.rotation=Q.Euler(0,yaw,0);o.transform.localScale=size;
        o.GetComponent<Renderer>().sharedMaterial=mat;
        if(!solid)U.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }
    static GameObject Prop(string id,float x,float y,float z,float angle,float scale=1,bool solid=true,string tint="ffffff")
    {
        var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source(id+".fbx"));
        var o=(GameObject)PrefabUtility.InstantiatePrefab(src);
        var holder=new GameObject(id+" pivot").transform;
        holder.parent=group;o.transform.SetParent(holder,true);
        var rs=o.GetComponentsInChildren<Renderer>();
        var bounds=rs[0].bounds;
        foreach(var r in rs){
            r.sharedMaterials=Enumerable.Repeat(Mat(id,tint,id),r.sharedMaterials.Length).ToArray();
            bounds.Encapsulate(r.bounds);
        }
        o.transform.position-=new V(bounds.center.x,bounds.min.y,bounds.center.z);
        if(solid){
            var b=holder.gameObject.AddComponent<BoxCollider>();
            b.size=bounds.size* .94f; b.center=V.up*bounds.extents.y;
        }
        holder.localScale=V.one*scale;
        holder.SetPositionAndRotation(new V(x,y,z),Q.Euler(0,angle,0));
        Debug.Log("PROP "+id+" "+(bounds.size*scale).ToString("F3")+" "+bounds.center.ToString("F3"));
        return holder.gameObject;
    }
    static Light Lamp(string name,V pos,string color,float intensity,float range,bool shadow=false,V? look=null,float angle=70)
    {
        var o=new GameObject(name);o.transform.SetParent(group);o.transform.position=pos;
        var l=o.AddComponent<Light>();
        l.type=look.HasValue?LightType.Spot:LightType.Point;
        if(look.HasValue)o.transform.LookAt(look.Value);
        var hd=o.AddComponent<HDAdditionalLightData>();
        l.color=C(color);l.range=range;l.spotAngle=angle;l.innerSpotAngle=angle*.56f;
        l.lightUnit=LightUnit.Candela;l.intensity=intensity;
        l.shapeRadius=range>9?.123f:.048f;
        hd.EnableShadows(shadow);
        if(shadow){hd.useContactShadow.useOverride=true;hd.useContactShadow.@override=true;}
        hd.SetShadowResolutionOverride(true);
        hd.SetShadowResolution(1024);
        hd.volumetricDimmer=shadow?1.45f:.14f;
        return l;
    }
    static Material wood,trim,brass;
    static void Wall(float x,float z,float length,float yaw)
    {
        V center=new(x,0,z);
        var turn=Q.Euler(0,yaw,0);
        void Part(string label,float t,float y,float width,float h,float d,Material m,bool solid=false)
        {
            Box(label,center+turn*new V(t,y,-d/2),new V(width,h,d),m,solid,yaw);
        }
        var paper=Mat("Paper"+length.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture),"ded2b7","decrepit_wallpaper",length/2.35f,1);
        paper.SetTexture("_BaseColorMap",Paper());HDMaterial.ValidateMaterial(paper);EditorUtility.SetDirty(paper);
        Part("Wallpaper",0,1.96f,length,2.48f,.10f,paper,true);
        Part("Panels",0,.39f,length,.78f,.12f,wood,true);
        int n=Max(1,RoundToInt(length/.65f));
        for(int i=0;i<n;i++)Part("Stile",length*((i+.5f)/n-.5f),.39f,.044f,.72f,.148f,trim);
        foreach(var p in new V[]{new(.057f,.114f,.17f),new(.144f,.021f,.15f),new(.68f,.04f,.15f),new(.74f,.07f,.165f),new(.789f,.026f,.186f),new(3.04f,.025f,.124f),new(3.086f,.056f,.158f),new(3.15f,.07f,.188f),new(3.19f,.02f,.216f)})
            Part("Millwork",0,p.x,length,p.y,p.z,trim);
    }
    static GameObject Sheet(string name,int w,int h,System.Func<float,float,V> point,Material m)
    {
        var verts=new List<V>();var uv=new List<Vector2>();var tri=new List<int>();
        for(int j=0;j<=h;j++)for(int i=0;i<=w;i++){
            float u=(float)i/w,v=(float)j/h; int a=verts.Count;
            verts.Add(point(u,v));uv.Add(new Vector2(u,v));
            if(i<w && j<h)tri.AddRange(new[]{a,a+w+1,a+1,a+1,a+w+1,a+w+2});
        }
        var mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);
        mesh.RecalculateNormals();mesh.RecalculateTangents();
        var o=new GameObject(name);o.transform.parent=group;
        o.AddComponent<MeshFilter>().sharedMesh=Save(mesh,name+".asset");
        o.AddComponent<MeshRenderer>().sharedMaterial=m;
        return o;
    }
    static void Cable(V a,V b,float sag,float width, Material mat,string key)
    {
        Sheet(key,9,24,(u,v)=>{
            var at=V.Lerp(a,b,v)-V.up*(sag*v*(1-v)*4);
            var axis=(b-a-V.up*(sag*4*(1-2*v))).normalized;
            var normal=V.Cross(axis,V.forward).normalized;
            return at+width*(Cos(u*PI*2)*normal+Sin(u*PI*2)*V.Cross(axis,normal));
        },mat);
    }
    static string Source(string file) => File.Exists(Path+"Textures/"+file)?Path+"Textures/"+file:Src+file;
    static Texture2D Paper()
    {
        var cached=AssetDatabase.LoadAssetAtPath<Texture2D>(Path+"Damask.asset");
        if(cached)return cached;
        var tile=new Texture2D(2,2);tile.LoadImage(File.ReadAllBytes(Src+"decrepit_wallpaper-Diffuse.jpg"));
        var p=tile.GetPixels32();
        int w=tile.width,h=tile.height;
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            float u=6f*i/w,v=5f*j/h;
            float y=Repeat(v+.5f,1)-.5f;
            float x=Abs(Repeat(u+Floor(v+.5f)*.5f+.5f,1)-.5f);
            float k=Sin(y*2*PI);
            float line=Abs(x-.31f-.12f*k);
            float vine=Max(0,1-Abs(line-.026f)*340f);
            float petal=0;
            for(int q=0;q<3;q++){
                float dx=x-(.08f+.06f*q),dy=y+.17f-q*.145f;
                float len=Sqrt(dx*dx+dy*dy);
                float shape=len-(.055f+.027f*Cos(5*Atan2(dy,dx)+q));
                if(shape<0 && len>.016f)petal=1;
            }
            float leaf=Abs(y+.013f)*2.5f;
            float lotus=Abs(x-.057f*Sin(leaf*PI))<.045f*Sin(leaf*PI) && leaf<1?1:0;
            float weave=Max(lotus,Max(petal,Max(vine,line<.008f?1:0)));
            float damage=PerlinNoise(i*.008f,j*.011f);
            float ink=weave*(.25f+.49f*damage);
            float t=1-.25f*damage-.08f*PerlinNoise(i*.4f,j*.06f);
            var c=p[i+j*w];
            p[i+j*w]=new Color32((byte)(c.r*t*(1-.88f*ink)),(byte)(c.g*t*(1-.76f*ink)),(byte)(c.b*t*(1-.85f*ink)),255);
        }
        tile.SetPixels32(p);tile.Apply();EditorUtility.CompressTexture(tile,TextureFormat.BC7,TextureCompressionQuality.Fast);
        return Save(tile,"Damask.asset");
    }
    static void Props()
    {
        var plant=Prop("potted_plant_02",2.97f,.01f,.24f,-60,1.21f,true,"727353");
        var leaves=Mat("Foliage","b3af83","potted_plant_02-leaves");
        var pot=Mat("Pot","a49285","potted_plant_02-pot");
        var rgb=AssetDatabase.LoadAssetAtPath<Texture2D>(Source("potted_plant_02-leaves-Diffuse.jpg"));
        var a=AssetDatabase.LoadAssetAtPath<Texture2D>(Source("potted_plant_02-leaves_alpha.jpg"));
        var albedo=new Texture2D(rgb.width,rgb.height,TextureFormat.RGBA32,true);
        var px=rgb.GetPixels32();var alpha=a.GetPixels32();
        for(int i=0;i<px.Length;i++)px[i].a=alpha[i].r;
        albedo.SetPixels32(px);albedo.Apply();
        leaves.SetTexture("_BaseColorMap",Save(albedo,"LeafCutout.asset"));
        leaves.SetFloat("_DoubleSidedEnable",1);leaves.SetFloat("_AlphaCutoffEnable",1);
        leaves.SetFloat("_AlphaCutoff",.4f);HDMaterial.ValidateMaterial(leaves);EditorUtility.SetDirty(leaves);
        foreach(var r in plant.GetComponentsInChildren<Renderer>())r.sharedMaterial=r.name.Contains("leaves")?leaves:pot;
        var camera=Prop("Camera_01",-1.72f,.452f,.873f,161,1.17f,false);
        var strap=Mat("Strap","b39c83","Camera_01-strap");
        var lens=Mat("Optics","181e26","",1,1,.93f,.78f);
        foreach(var r in camera.GetComponentsInChildren<Renderer>()){
            if(r.name.Contains("strap"))r.sharedMaterial=strap;
            else r.sharedMaterials=new[]{strap,Mat("LensBarrel","f1e7cc","Camera_01-lens_body"),lens,Mat("CameraBody","eee0d1","Camera_01-body")};
        }
        Prop("ClassicNightstand_01",-2.99f,0,-1.73f,47,1.22f);
        Prop("alarm_clock_01",-2.99f,.855f,-1.73f,52,1.15f,false);
        Prop("mantel_clock_01",2.95f,.82f,-.625f,-71,.87f,false);
        var wreath=Prop("dry_branches_medium_01",4.95f,1.4f,2.5f,0,2.25f,false,"251e20");
        wreath.transform.Rotate(0,0,90,Space.Self);
        foreach(var r in wreath.GetComponentsInChildren<Renderer>())r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
    }
    static void SoftFurniture()
    {
        var m=Mat("Velvet","997251","velour_velvet",2,2,.14f);
        m.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(m);
        var blanket=Sheet("Thrown velvet",96,120,(u,v)=>{
            float a=PI*2*u;
            float t=Clamp01((v-.42f)/.58f);
            float roll=.023f*Sin(a*3+.86f*Sin(v*6))+.009f*Sin(a*6+v*6)+.003f*Cos(12*a+v*3.2f);
            float x=-3.12f+Min(v,.42f)*1.17f+.121f*(1-Exp(-t*7))+roll*t;
            float y=.562f-.503f*Pow(t,1.29f)+roll*(1-t)+.023f*Sin(3*a)*t;
            return new V(x,y,-.87f+u*.72f+.056f*Sin(v*6+u*3));
        },m);
        for(int i=0;i<2;i++){
            var o=Sheet("Pillow"+i,64,36,(u,v)=>{
                float x=Sin((u-.5f)*PI),y=Sin((v-.5f)*PI);
                float s=Sin(u*PI)*Sin(v*PI);
                float wave=Sin(u*50+v*9)*Sin(v*12+u*8);
                return new V(-3.23f+.2f*s-.11f*y+.01f*wave, .87f+y*(.234f+.063f*x*x),.77f-i*1.51f+x*(.264f+.06f*y*y)+y*.06f);
            },m);
        }
    }
    static Renderer Dust()
    {
        var rng=new System.Random(610);
        float R()=>(float)rng.NextDouble();
        var verts=new List<V>();var uv=new List<Vector2>();var seeds=new List<Vector2>();var tri=new List<int>();
        for(int i=0;i<325;i++){
            float x=R()*3.71f-.52f;
            var p=i<240?new V(x,.12f+x*.48f+R()*.89f,.2f+x*.24f+(R()-.5f)*1.83f)
                       :new V(R()*1.7f-1.25f,.68f+R(),R()*1.8f+1);
            var seed=new Vector2(64*R(),R());
            int n=verts.Count;
            for(int k=0;k<4;k++){
                verts.Add(p);seeds.Add(seed);
                uv.Add(new Vector2((k&1)*2-1,(k&2)-1));
            }
            tri.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});
        }
        var mesh=new Mesh{name="In the beam"};
        mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetUVs(1,seeds);mesh.SetTriangles(tri,0);
        mesh.bounds=new Bounds(new V(1,1.4f,1),new V(6,4,5));
        var o=new GameObject("Dust");o.transform.parent=group;
        o.AddComponent<MeshFilter>().sharedMesh=Save(mesh,"Dust.asset");
        var r=o.AddComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;
        r.sharedMaterial=Save(new Material(Shader.Find("Nocturne/Motes")),"Motes.mat");
        return r;
    }
    static Light Candle()
    {
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Source("brass_candleholders.fbx"));
        var temp=U.Instantiate(source);
        var f=temp.GetComponentsInChildren<MeshFilter>().First(r=>r.name.Contains("_01"));
        var holder=new GameObject("Candlestick");holder.transform.parent=group;
        holder.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
        holder.transform.rotation=f.transform.rotation;holder.transform.localScale=f.transform.lossyScale;
        var glow=Mat("Fire","ffd58a");Glow(glow,new Color(89,37,7));
        var rr=holder.AddComponent<MeshRenderer>();
        rr.sharedMaterials=new[]{Mat("Tarnish","ffdda5","brass_candleholders-01"),glow};
        var b=rr.bounds;
        holder.transform.position=new V(-2.02f,.449f,1.1f)-new V(b.center.x,b.min.y,b.center.z);
        rr.shadowCastingMode=ShadowCastingMode.Off;
        U.DestroyImmediate(temp);
        var point=rr.bounds.center+V.up*(rr.bounds.extents.y-.022f);
        var flame=Lamp("Wick",point,"ff9945",3.85f,3.3f,true);
        flame.shadowNearPlane=.055f;
        flame.GetComponent<HDAdditionalLightData>().SetShadowResolution(512);
        return flame;
    }
    static void Window()
    {
        var glass=new Material(Shader.Find("Nocturne/Rain"));
        glass.SetTexture("_Forest",AssetDatabase.LoadAssetAtPath<Texture2D>(Source("misty_pines.jpg")));
        glass=Save(glass,"Storm.mat");
        var sash=Mat("OldEnamel","aaa69c","wood_peeling_paint_weathered",1,2);
        Box("Rain",new(3.71f,1.775f,1.35f),new(.01f,1.96f,2.69f),glass,true).GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        Box("Apron",new(3.75f,.375f,1.35f),new(.25f,.75f,2.7f),wood,true);
        Box("Sill",new(3.57f,.77f,1.35f),new(.49f,.09f,2.93f),sash);
        Box("Lintel",new(3.75f,2.98f,1.35f),new(.3f,.46f,2.7f),trim);
        foreach(float z in new[]{.035f,.87f,1.83f,2.665f})
            Box("Mullion",new(3.67f,1.77f,z),new(.145f,2,.07f),sash);
        foreach(float y in new[]{.87f,2.16f,2.73f})Box("Sash",new(3.67f,y,1.35f),new(.15f,.085f,2.67f),sash);
        var cloth=Mat("Brocade","602f24","velour_velvet",2,4,.12f);
        cloth.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(cloth);
        for(int s=-1;s<=1;s+=2){
            Sheet("Drape"+s,96,36,(u,v)=>{
                float a=u*45+.93f*Sin(v*5+u*4)+.8f*Cos(14*u+2*v)+.2f*Cos(43*u-9*v);
                return new V(3.34f+(.085f+.025f*Cos(v*PI*2))*Cos(a)+.027f*Sin(a*2)-.115f*Pow(1-v,6)+.036f*Sin(u*14+v*9),
                    .07f+v*2.85f+.04f*Cos(a)*(1-v),1.35f+s*(.86f+u*.97f+.16f*Sin(v*PI)-.19f*v+.025f*Sin(u*9+v*6)));
            },cloth);
        }
        Box("Rail",new(3.34f,2.94f,1.35f),new(.052f,.055f,3.76f),brass);
    }
    static Renderer Television()
    {
        const float x=-.35f,z=3.30f;
        var console=Prop("vintage_wooden_drawer_01",x,0,z,180,.79f,true,"c49e81");
        var sc=console.transform.localScale;console.transform.localScale=new V(.995f,sc.y,sc.z);
        const float scale=1.55f;
        Prop("Television_01",x,.863f,z,180,scale);
        var cord=Mat("Bakelite","231e1b");
        Cable(new V(x+.24f,1.05f,z+.23f),new V(.75f,.39f,3.76f),.19f,.007f,cord,"PlugLead");
        Box("Mains outlet",new(.75f,.39f,3.756f),new(.105f,.11f,.068f),Mat("Socket","c0a285"));
        Box("Plug",new(.75f,.39f,3.708f),new(.046f,.06f,.052f),cord);
        Box("Aerial base",new(x,1.59f,z+.15f),new(.17f,.051f,.1f),cord);
        foreach(int i in new[]{-1,1}){
            Cable(new V(x+.046f*i,1.6f,z+.15f),new V(x+.32f*i,2.12f+.08f*i,z+.15f),0,.005f,brass,"Aerial"+i);
        }
        var signal=Mat("Broadcast","0a1119");
        var tex=new Texture2D(512,384,TextureFormat.RGBA32,true);
        var rand=new System.Random(53);
        var pixels=new Color32[512*384];
        for(int i=0;i<pixels.Length;i++){
            float a=(float)rand.NextDouble();
            byte b=(byte)((i/512%3==0?.6f:1f)*(50+a*204));
            pixels[i]=new Color32(b,b,b,255);
        }
        tex.SetPixels32(pixels);tex.Apply();
        Glow(signal,new Color(1.86f,3.4f,5.8f),Save(tex,"Broadcast.asset"));
        var screen=Sheet("Cathode",44,32,(u,v)=>{
            float a=u*2-1,b=v*2-1;
            return new V(x+scale*(-.065f+.185f*a*(1-.053f*Pow(b,6))),
                .863f+scale*(.252f+b*.143f*(1-.06f*Pow(a,6))),
                z-scale*(.244f-.019f*(a*a+b*b)));
        },signal);
        return screen.GetComponent<Renderer>();
    }
    static void Painting(int id,V pos,float yaw,float width)
    {
        var art=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Apartment/Met"+id+".jpg");
        var m=Mat("Canvas"+id,"ded4c6");
        m.SetTexture("_BaseColorMap",art);HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
        float h=width*(id==10183?1.55f:.817f);
        var turn=Q.Euler(0,yaw,0);
        Box("Frame",pos,new V(width+.16f,h+.16f,.06f),trim,false,yaw);
        Box("Gold leaf",pos+turn*new V(0,0,-.035f),new V(width+.12f,h+.12f,.026f),brass,false,yaw);
        Box("Bead",pos+turn*new V(0,0,-.055f),new V(width+.092f,h+.092f,.03f),wood,false,yaw);
        Box("Liner",pos+turn*new V(0,0,-.074f),new V(width+.021f,h+.021f,.02f),brass,false,yaw);
        Box("Painting",pos+turn*new V(0,0,-.085f),new V(width,h,.009f),m,false,yaw);
    }
    static void Furniture()
    {
        Painting(10183,new V(.97f,1.97f,3.858f),0,.74f);
        Painting(436020,new V(-3.66f,2.01f,-.05f),-90,1.5f);
        var pile=Mat("Woven","c2b8ae","quatrefoil_jacquard_fabric",1,1,.08f);
        pile.SetTexture("_BaseColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Apartment/Met447487.jpg"));
        pile.SetTextureScale("_BaseColorMap",new Vector2(.863f,.94f));
        pile.SetTextureOffset("_BaseColorMap",new Vector2(.083f,.032f));
        pile.SetTexture("_MaskMap",null);HDMaterial.ValidateMaterial(pile);EditorUtility.SetDirty(pile);
        var border=Mat("Binding","513629","quatrefoil_jacquard_fabric",13,15,.1f);
        Box("Rug seam",new(-.16f,.008f,.24f),new(3.25f,.016f,4.47f),border);
        Box("Medallion",new(-.16f,.017f,.24f),new(3.22f,.006f,4.44f),pile);
        Prop("Sofa_01",-3.08f,0,.09f,90,1.51f,true,"beaca3");
        Prop("ArmChair_01",-.34f,.025f,.04f,-20,1.15f,true,"cebfb4");
        Prop("CoffeeTable_01",-1.83f,.024f,.78f,86,.81f,true,"734e3d");


        Prop("GothicCabinet_01",-2.53f,0,3.15f,180,1.07f);
        Prop("drawer_cabinet",2.38f,0,-3.5f,0,1.13f);
        Prop("Chandelier_02",0,2.24f,.55f,31,1.13f,false);
        Prop("Rockingchair_01",2.13f,.005f,2.79f,215,1.12f);
        Prop("antique_ceramic_vase_01",1.1f,0,3.51f,40,1.42f,false);
        Prop("desk_lamp_arm_01",2.79f,.815f,-1.19f,21,.93f,false,"b59f82");
        Box("Writing desk",new(2.98f,.775f,-1.24f),new(.89f,.08f,1.76f),wood,true);
        foreach(int e in new[]{1,-1})foreach(int k in new[]{1,-1})
            Box("Desk leg",new(2.98f+e*.35f,.365f,-1.24f+.7f*k),new(.085f,.73f,.08f),trim);
        var leather=Mat("Spine","54251b","grey_plaster",1,1,.22f);
        var paper=Mat("Pages","af9166","grey_plaster",1,1,.08f);
        for(int i=0;i<5;i++)
        {
            var c=new V(2.86f,.826f+i*.021f,-1.75f);
            Box("Loose sheets",c,new V(.31f,.019f,.229f),paper,false,19-6*i);
            Box("Binding",c+V.up*.01f,new V(.32f,.004f,.236f),i%2==1?leather:trim,false,19-6*i);
        }
        var bookCloth=Mat("Linen","3d4945","quatrefoil_jacquard_fabric");
        for(int i=0;i<6;i++){
            float h=.185f+.036f*Sin(i*4.22f);
            float x=-1.102f+.046f*i;
            Box("Album",new V(x,.863f+h*.5f,3.265f),new V(.043f,h,.15f),i%3==1?bookCloth:leather);
            foreach(float q in new[]{.025f,h-.03f})Box("Gilding",new V(x,.863f+q,3.187f),new V(.037f,.004f,.006f),brass);
        }
        for(int i=0;i<3;i++){
            float angle=14-24*i+i*i*10;
            var centre=new V(-1.82f,.471f+i*.044f,.362f);
            var skin=i==0?trim:i==1?bookCloth:leather;
            var q=Q.Euler(0,angle,0);
            void BookPart(V off,V size,Material m)=>Box("Binding",centre+q*off,size,m,false,angle);
            foreach(float sign in new[]{1f,-1f})BookPart(V.up*.02f*sign,new(.245f,.004f,.177f),skin);
            BookPart(new(0,0,-.004f),new(.237f,.036f,.16f),paper);
            BookPart(new(0,0,.083f),new(.243f,.041f,.013f),skin);
            foreach(float x in new[]{-.101f,-.094f,.094f,.101f})BookPart(new(x,0,.09f),new(.002f,.038f,.002f),brass);
        }
        for(int i=0;i<2;i++){
            var c=new V(-1.95f+i*.08f,.45f+i*.002f,.68f-i*.04f);
            var print=Mat("Sepia"+i,"c3956b");
            print.SetTexture("_BaseColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Apartment/Met"+(i==0?"10183":"436020")+".jpg"));
            HDMaterial.ValidateMaterial(print);EditorUtility.SetDirty(print);
            Box("Contact print",c,new(.117f,.001f,.139f),paper,false,24-41*i);
            Box("Image",c+V.up*.0008f,new(.102f,.0005f,.117f),print,false,24-41*i);
        }
        Door();
    }
    static void Door()
    {
        var dark=Mat("Rosewood","574538","rosewood_veneer_02",1,2,.41f);
        var basewood=Mat("Chestnut","90654c","wood_table_worn",1,2,.37f);
        Box("Doorframe",new(-.45f,1.16f,-3.82f),new(1.45f,2.32f,.15f),dark);
        Box("Door",new(-.45f,1.11f,-3.73f),new(1.25f,2.19f,.05f),basewood);
        for(int n=0;n<3;n++){
            float inset=n*.025f;
            foreach(float sign in new[]{1f,-1f})
                Box("Architrave",new(-.45f+sign*(.69f-inset),1.14f,-3.71f+n*.013f),new(.055f,2.28f,.08f),n==1?trim:dark);
            Box("Header",new(-.45f,2.285f-inset,-3.71f+n*.013f),new(1.43f-2*inset,.056f,.08f),n==1?trim:dark);
        }
        foreach(float sign in new[]{-1f,1f})for(int i=0;i<2;i++){
            var c=new V(-.45f+sign*.261f,i==0?.526f:1.61f,-3.702f);
            float h=i==0?.719f:.91f;
            Box("Recess",c,new(.42f,h,.015f),dark);
            Box("Panel",c+V.forward*.009f,new(.346f,h-.07f,.02f),basewood);
            foreach(float side in new[]{-1f,1f}){
                Box("Stile",c+new V(side*.207f,0,.019f),new(.026f,h+.028f,.036f),trim);
                Box("Rail",c+new V(0,side*h*.5f,.019f),new(.401f,.026f,.036f),trim);
            }
        }
        void Oval(V center,V scale,Material m){
            var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            o.name="Hardware";o.transform.parent=group;o.transform.position=center;o.transform.localScale=scale;
            U.DestroyImmediate(o.GetComponent<Collider>());o.GetComponent<Renderer>().sharedMaterial=m;
        }
        Oval(new(.092f,1,-3.698f),new(.086f,.218f,.027f),brass);
        Oval(new(.092f,1.043f,-3.67f),new(.046f,.046f,.069f),brass);
        Oval(new(.092f,1.043f,-3.618f),new(.075f,.075f,.079f),brass);
        Oval(new(.092f,.96f,-3.684f),new(.014f,.028f,.007f),dark);
        var slit=Mat("HallLight","efb15a");Glow(slit,new Color(2.9f,1.15f,.32f));
        Box("Threshold",new(-.45f,.007f,-3.713f),new(1.23f,.012f,.006f),slit);
    }
    static Volume Atmosphere()
    {
        var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Path+"Night.asset");
        if(!p){
            p=ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p,Path+"Night.asset");
        }
        T FX<T>() where T:VolumeComponent{
            if(!p.TryGet<T>(out var t)){t=p.Add<T>();AssetDatabase.AddObjectToAsset(t,p);}
            EditorUtility.SetDirty(t);return t;
        }
        FX<VisualEnvironment>().skyType.Override(0);
        var indirect=FX<IndirectLightingController>();
        indirect.indirectDiffuseLightingMultiplier.Override(0);
        indirect.reflectionLightingMultiplier.Override(.82f);
        var ssr=FX<ScreenSpaceReflection>();ssr.enabled.Override(true);ssr.reflectSky.Override(false);
        ssr.minSmoothness=.48f;ssr.smoothnessFadeStart=.64f;ssr.depthBufferThickness.Override(.09f);
        var contact=FX<ContactShadows>();contact.enable.Override(true);contact.length.Override(.17f);
        var grain=FX<FilmGrain>();grain.intensity.Override(.21f);
        var ca=FX<ColorAdjustments>();ca.saturation.Override(-23);ca.contrast.Override(8);
        var ev=FX<Exposure>();ev.mode.Override(ExposureMode.Fixed);ev.fixedExposure.Override(-.48f);
        FX<Tonemapping>().mode.Override(TonemappingMode.ACES);
        FX<Bloom>().intensity.Override(.39f);
        var vignette=FX<Vignette>();vignette.intensity.Override(.34f);vignette.smoothness.Override(.5f);
        var ao=FX<ScreenSpaceAmbientOcclusion>();ao.intensity.Override(2.1f);ao.radius.Override(.47f);
        var fog=FX<Fog>();fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);
        fog.meanFreePath.Override(20);fog.depthExtent.Override(16);fog.maximumHeight.Override(4);
        fog.albedo.Override(C("bbcce0"));fog.anisotropy.Override(.53f);
        var v=new GameObject("Midnight grade").AddComponent<Volume>();v.isGlobal=true;v.sharedProfile=p;
        EditorUtility.SetDirty(p);return v;
    }
    [MenuItem("Apartment/Rebuild Nocturne")]
    public static void Build()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        materials.Clear();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Section("Shell");
        wood=Mat("Oak","956444","rosewood_veneer_02",1,1,.48f);
        trim=Mat("Moulding","91745b","wood_table_worn",2,1,.44f);
        brass=Mat("Brass","ae8453","",1,1,.65f,.71f);
        Box("Herringbone",new(0,-.06f,0),new(7.6f,.12f,8),Mat("Parquet","a7917d","herringbone_parquet",2.8f,3,.69f),true);
        Box("Plaster",new(0,3.25f,0),new(7.6f,.10f,8),Mat("Ceiling","b3a798","grey_plaster",3,3));
        Wall(0,4,7.6f,0);Wall(0,-4,7.6f,180);Wall(-3.8f,0,8,-90);
        Wall(3.8f,-2,4,90);Wall(3.8f,3.35f,1.3f,90);
        Window();Props();var wick=Candle();SoftFurniture();
        Section("Furniture");Furniture();
        Section("Signal");var crt=Television();
        Section("Light");
        var moon=Lamp("Moon",new(5.85f,3.27f,1.31f),"92caff",1610,12,true,new V(-.7f,.18f,.1f),76);
        var tv=Lamp("Picture tube",new(-.46f,1.36f,2.73f),"7dc8ff",44,5,true,new V(-.36f,.73f,0),124);
        Lamp("Phosphor spill",new(-.45f,1.78f,3.25f),"81c4ff",5.6f,2.5f);
        Lamp("Window return",new(2.56f,2.32f,1.12f),"85b7df",25,5);
        Lamp("Ceiling return",new(-1.42f,2.6f,.13f),"a1aec1",11,6);
        Lamp("Canvas return",new(.94f,2.53f,2.87f),"b0cbe2",2.55f,2.6f,false,new V(.98f,1.73f,3.9f),89f).GetComponent<HDAdditionalLightData>().affectSpecular=false;
        Lamp("Door return",new(.37f,1.9f,-2.41f),"fa9456",8,5);
        Lamp("Screen return",new(-.43f,1.24f,2.41f),"9fc9ff",2.3f,3.2f);
        for(int n=-1;n<=1;n++)
            Lamp("Under the door",new(-.45f+.38f*n,.056f,-3.665f),"ffb273",.51f,1.15f,false,new V(-.45f+.38f*n,.01f,-3.25f),141f).GetComponent<HDAdditionalLightData>().affectSpecular=false;
        var volume=Atmosphere();
        var player=new GameObject("Visitor");
        player.transform.position=new V(-1.27f,.025f,-3.09f);
        player.transform.rotation=Q.Euler(0,16,0);
        var capsule=player.AddComponent<CharacterController>();
        capsule.height=1.76f;capsule.radius=.23f;capsule.center=V.up*.88f;
        var cam=new GameObject("Eyes").AddComponent<Camera>();cam.tag="MainCamera";
        cam.transform.SetParent(player.transform,false);cam.transform.localPosition=V.up*1.62f;
        cam.transform.localRotation=Q.Euler(6,0,0);cam.fieldOfView=54;cam.nearClipPlane=.045f;cam.farClipPlane=30;
        var data=cam.gameObject.AddComponent<HDAdditionalCameraData>();
        data.clearColorMode=HDAdditionalCameraData.ClearColorMode.Color;
        data.backgroundColorHDR=new Color(.006f,.009f,.018f);
        cam.gameObject.AddComponent<AudioListener>();
        var torch=Lamp("Torch",cam.transform.position,"ffeacf",13,8,true,cam.transform.position+cam.transform.forward,46);
        torch.transform.SetParent(cam.transform,false);torch.transform.localPosition=new V(.09f,-.09f,.1f);
        torch.transform.localRotation=Q.identity;torch.innerSpotAngle=18;
        var walk=player.AddComponent<NightWalk>();
        walk.eyes=cam;walk.torch=torch;walk.cathode=tv;walk.moon=moon;walk.screen=crt;walk.atmosphere=volume;
        var air=player.AddComponent<NocturneAir>();air.wick=wick;air.dust=Dust();
        EditorSceneManager.SaveScene(scene,Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true),new EditorBuildSettingsScene("Assets/Apartment/NightRoom.unity",false)};
        AssetDatabase.SaveAssets();
        Debug.Log("NIGHT SCENE SAVED");
    }
    public static void Preview()
    {
        Build();
        var cam=Camera.main;
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
        cam.targetTexture=rt;
        void Shot(string key)
        {
            for(int i=0;i<4;i++)cam.Render();
            RenderTexture.active=rt;var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
            File.WriteAllBytes("Logs/"+key+".jpg",img.EncodeToJPG(93));U.DestroyImmediate(img);
            RenderTexture.active=null;
        }
        Shot("entry");
        cam.transform.position=new V(-.13f,1.31f,-2.18f);cam.transform.LookAt(new V(.52f,1.18f,2.84f));Shot("hero");
        cam.transform.position=new V(.52f,1.51f,1.22f);cam.transform.LookAt(new V(-.47f,1.24f,3.4f));Shot("crt");
        cam.GetComponentInChildren<Light>().enabled=false;
        cam.transform.position=new V(1.54f,1.54f,-2.9f);cam.transform.LookAt(new V(-.95f,1.25f,1.93f));Shot("moon");
        cam.transform.position=new V(1.38f,1.51f,.12f);cam.transform.LookAt(new V(3.52f,1.67f,1.44f));Shot("rain");
        cam.transform.position=new V(-.82f,1.27f,1.62f);cam.transform.LookAt(new V(-2f,.74f,.82f));Shot("candle");
        cam.transform.position=new V(.55f,1.59f,-.8f);cam.transform.LookAt(new V(.2f,1.1f,-3.6f));Shot("door");
        cam.targetTexture=null;rt.Release();
    }
}
