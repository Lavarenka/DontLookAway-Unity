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
public static class RoomBuilder
{
    const string Path="Assets/Apartment/";
    const string Scene=Path+"NightRoom.unity";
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
            var diff=AssetDatabase.LoadAssetAtPath<Texture2D>(Src+tex+"-Diffuse.jpg");
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(Src+tex+"-nor_gl.jpg");
            var arm=AssetDatabase.LoadAssetAtPath<Texture2D>(Src+tex+"-arm.jpg");
            m.SetTexture("_BaseColorMap",diff);
            m.SetTextureScale("_BaseColorMap",new Vector2(u,v));
            m.SetTexture("_NormalMap",normal);
            m.SetFloat("_NormalScale",tex=="decrepit_wallpaper"?.52f:.83f);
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
        var src=AssetDatabase.LoadAssetAtPath<GameObject>(Src+id+".fbx");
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
        hd.EnableShadows(shadow);
        hd.SetShadowResolutionOverride(true);
        hd.SetShadowResolution(1024);
        hd.volumetricDimmer=shadow?.85f:.12f;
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
    static void Branches()
    {
        var bark=Mat("Bark","1e1b22");
        var rng=new System.Random(234);
        var verts=new List<V>();var indices=new List<int>();
        float R()=>(float)rng.NextDouble();
        void Branch(V start,V dir,float len,float thick,int depth){
            var delta=dir.normalized*len;
            V end=start+delta;
            V side=V.Cross(dir,V.right).normalized*thick;
            int n=verts.Count;
            verts.AddRange(new[]{start-side,start+side,end+side*.66f,end-side*.66f});
            indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+2,n+1,n,n+3,n+2,n});
            if(depth<=0)return;
            float turn=R()*34-17;
            Branch(end,Q.Euler(turn,0,0)*dir,len*.82f,thick*.74f,depth-1);
            Branch(end,Q.Euler((R()>.5f?1:-1)*(25+R()*42),0,0)*dir,len*(.54f+R()*.24f),thick*.51f,depth-1);
        }
        Branch(new V(4.54f,-.7f,2.46f),new V(0,1,-.12f),.89f,.103f,8);
        Branch(new V(4.54f,.54f,2.275f),new V(0,1,-.54f),.56f,.044f,7);
        Branch(new V(4.54f,.184f,2.354f),new V(0,1,.38f),.78f,.047f,7);
        var tree=new Mesh{name="Winter"};tree.SetVertices(verts);tree.SetTriangles(indices,0);tree.RecalculateNormals();
        var obj=new GameObject("Bare limbs");obj.transform.parent=group;
        obj.AddComponent<MeshFilter>().sharedMesh=Save(tree,"Winter.asset");
        obj.AddComponent<MeshRenderer>().sharedMaterial=bark;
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
    static void Window()
    {
        var glass=Mat("NightSky","152134");
        Glow(glass,new Color(.34f,.56f,.95f)*.94f);
        var sash=Mat("OldEnamel","8b8070","grey_plaster");
        Box("Midnight",new(5.83f,1.7f,1.32f),new(.06f,18f,22f),glass).GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        Box("Apron",new(3.75f,.375f,1.35f),new(.25f,.75f,2.7f),wood,true);
        Box("Sill",new(3.57f,.77f,1.35f),new(.49f,.09f,2.93f),sash);
        Box("Lintel",new(3.75f,2.98f,1.35f),new(.3f,.46f,2.7f),trim);
        foreach(float z in new[]{.035f,.87f,1.83f,2.665f})
            Box("Mullion",new(3.67f,1.77f,z),new(.145f,2,.07f),sash);
        foreach(float y in new[]{.87f,2.16f,2.73f})Box("Sash",new(3.67f,y,1.35f),new(.15f,.085f,2.67f),sash);
        var cloth=Mat("Brocade","8c5550","quatrefoil_jacquard_fabric",2,4,.12f);
        cloth.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(cloth);
        for(int s=-1;s<=1;s+=2){
            Sheet("Drape"+s,96,36,(u,v)=>{
                float a=u*36+.8f*Sin(v*4+u*3);
                return new V(3.34f+.089f*Cos(a)+.027f*Sin(a*2)-.09f*Pow(1-v,6),
                    .07f+v*2.85f+.04f*Cos(a)*(1-v),1.35f+s*(.77f+u*.98f+.22f*Sin(v*PI)-.13f*v));
            },cloth);
        }
        Box("Rail",new(3.34f,2.94f,1.35f),new(.052f,.055f,3.76f),brass);
    }
    static Renderer Television()
    {
        const float x=-.35f,z=3.30f;
        Box("Console",new(x,.51f,z),new(1.62f,.59f,.61f),wood,true);
        Box("Upper lip",new(x,.83f,z),new(1.71f,.065f,.71f),trim);
        Box("Plinth",new(x,.2f,z),new(1.66f,.068f,.65f),trim);
        foreach(int s in new[]{1,-1}){
            foreach(int k in new[]{1,-1})
                Box("Foot",new(x+s*.69f,.09f,z+k*.24f),new(.072f,.18f,.072f),wood);
            Box("Veneer",new(x+s*.393f,.51f,z-.313f),new(.767f,.51f,.026f),trim);
            Box("Pull",new(x+s*.09f,.53f,z-.36f),new(.024f,.12f,.04f),brass);
        }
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
        Glow(signal,new Color(2.5f,4.3f,7.4f),Save(tex,"Broadcast.asset"));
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
        var art=AssetDatabase.LoadAssetAtPath<Texture2D>(Path+"Met"+id+".jpg");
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
        pile.SetTexture("_BaseColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path+"Met447487.jpg"));
        pile.SetTextureScale("_BaseColorMap",new Vector2(.863f,.94f));
        pile.SetTextureOffset("_BaseColorMap",new Vector2(.083f,.032f));
        pile.SetTexture("_MaskMap",null);HDMaterial.ValidateMaterial(pile);EditorUtility.SetDirty(pile);
        var border=Mat("Binding","513629","quatrefoil_jacquard_fabric",13,15,.1f);
        Box("Rug seam",new(-.16f,.008f,.24f),new(3.25f,.016f,4.47f),border);
        Box("Medallion",new(-.16f,.017f,.24f),new(3.22f,.006f,4.44f),pile);
        Prop("Sofa_01",-3.08f,0,.09f,90,1.51f,true,"beaca3");
        Prop("ArmChair_01",-.78f,.025f,-.49f,13,1.15f,true,"cebfb4");
        Prop("CoffeeTable_01",-1.83f,.024f,.78f,86,.81f,true,"c98868");
        Prop("antique_ceramic_vase_01",-1.98f,.449f,.97f,21,.7f,false);
        Prop("brass_vase_03",-1.82f,.449f,.63f,14,.83f,false);
        Prop("GothicCabinet_01",-2.53f,0,3.15f,180,1.07f);
        Prop("drawer_cabinet",2.38f,0,-3.5f,0,1.13f);
        Prop("Chandelier_02",0,2.24f,.55f,31,1.13f,false);
        Prop("Rockingchair_01",2.13f,.005f,2.79f,215,1.12f);
        Prop("antique_ceramic_vase_01",1.1f,0,3.51f,40,1.42f,false);
        Prop("desk_lamp_arm_01",2.79f,.815f,-1.19f,21,.93f,false,"b59f82");
        Box("Writing desk",new(2.98f,.775f,-1.24f),new(.89f,.08f,1.76f),wood,true);
        foreach(int e in new[]{1,-1})foreach(int k in new[]{1,-1})
            Box("Desk leg",new(2.98f+e*.35f,.365f,-1.24f+.7f*k),new(.085f,.73f,.08f),trim);
        var leather=Mat("Spine","54251b");
        var paper=Mat("Pages","b3976c");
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
            float y=.473f+i*.05f;
            Box("Cover",new(-1.8f,y,.36f),new(.236f,.048f,.16f),leather,false,5*i+8);
            Box("Book",new(-1.8f,y,.36f),new(.239f,.034f,.155f),paper,false,5*i+8);
        }
        Box("Doorframe",new(-.45f,1.16f,-3.82f),new(1.45f,2.32f,.15f),trim);
        Box("Door",new(-.45f,1.105f,-3.73f),new(1.25f,2.21f,.05f),wood);
        foreach(int s in new[]{-1,1})for(int i=0;i<2;i++)
            Box("Panel",new(-.45f+s*.29f,.55f+i*1.04f,-3.69f),new(.48f,.9f,.044f),trim);
        Box("Handle",new(.035f,1,-3.63f),new(.18f,.04f,.078f),brass);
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
        indirect.reflectionLightingMultiplier.Override(.0001f);
        var ev=FX<Exposure>();ev.mode.Override(ExposureMode.Fixed);ev.fixedExposure.Override(-.48f);
        FX<Tonemapping>().mode.Override(TonemappingMode.ACES);
        FX<Bloom>().intensity.Override(.32f);
        var vignette=FX<Vignette>();vignette.intensity.Override(.34f);vignette.smoothness.Override(.5f);
        var ao=FX<ScreenSpaceAmbientOcclusion>();ao.intensity.Override(2.1f);ao.radius.Override(.47f);
        var fog=FX<Fog>();fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);
        fog.meanFreePath.Override(44);fog.depthExtent.Override(16);fog.maximumHeight.Override(4);
        fog.albedo.Override(C("bbcce0"));fog.anisotropy.Override(.33f);
        var v=new GameObject("Midnight grade").AddComponent<Volume>();v.isGlobal=true;v.sharedProfile=p;
        EditorUtility.SetDirty(p);return v;
    }
    [MenuItem("Apartment/Rebuild visual test")]
    public static void Build()
    {
        materials.Clear();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Section("Shell");
        wood=Mat("Oak","956444","wood_table_worn",1,1,.48f);
        trim=Mat("Moulding","694536","wood_table_worn",2,1,.44f);
        brass=Mat("Brass","ae8453","",1,1,.65f,.71f);
        Box("Herringbone",new(0,-.06f,0),new(7.6f,.12f,8),Mat("Parquet","c29872","herringbone_parquet",2.8f,3,.52f),true);
        Box("Plaster",new(0,3.25f,0),new(7.6f,.10f,8),Mat("Ceiling","b3a798","grey_plaster",3,3));
        Wall(0,4,7.6f,0);Wall(0,-4,7.6f,180);Wall(-3.8f,0,8,-90);
        Wall(3.8f,-2,4,90);Wall(3.8f,3.35f,1.3f,90);
        Window();Branches();
        Section("Furniture");Furniture();
        Section("Signal");var crt=Television();
        Section("Light");
        var moon=Lamp("Moon",new(5.55f,2.95f,1.63f),"95c2ff",1140,11,true,new V(-.7f,.28f,.1f),82);
        var tv=Lamp("Picture tube",new(-.46f,1.36f,2.73f),"a6d7ff",39,5,true,new V(-.36f,.73f,0),124);
        Lamp("Phosphor spill",new(-.45f,1.78f,3.25f),"96caff",7.8f,2.5f);
        Lamp("Window return",new(2.56f,2.32f,1.12f),"85a8dd",24,5);
        Lamp("Ceiling return",new(-1.42f,2.6f,.13f),"9fa8bd",18,6);
        Lamp("Door return",new(.37f,1.9f,-2.41f),"eca06e",11,5);
        Lamp("Screen return",new(-.43f,1.24f,2.41f),"9fc9ff",2.3f,3.2f);
        Lamp("Under the door",new(-.48f,.1f,-3.54f),"ff9c50",3.1f,2.1f);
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
        var torch=Lamp("Torch",cam.transform.position,"ffedce",34,8,true,cam.transform.position+cam.transform.forward,46);
        torch.transform.SetParent(cam.transform,false);torch.transform.localPosition=new V(.09f,-.09f,.1f);
        torch.transform.localRotation=Q.identity;torch.innerSpotAngle=18;
        var walk=player.AddComponent<NightWalk>();
        walk.eyes=cam;walk.torch=torch;walk.cathode=tv;walk.moon=moon;walk.screen=crt;walk.atmosphere=volume;
        EditorSceneManager.SaveScene(scene,Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        AssetDatabase.SaveAssets();
        Debug.Log("NIGHT SCENE SAVED");
    }
    public static void Preview()
    {
        Build();
        var cam=Camera.main;
        var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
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
        cam.transform.position=new V(.52f,1.51f,1.22f);cam.transform.LookAt(new V(-.47f,1.24f,3.4f));Shot("crt");
        cam.GetComponentInChildren<Light>().enabled=false;
        cam.transform.position=new V(1.54f,1.54f,-2.9f);cam.transform.LookAt(new V(-.95f,1.25f,1.93f));Shot("moon");
        cam.targetTexture=null;rt.Release();
    }
}
