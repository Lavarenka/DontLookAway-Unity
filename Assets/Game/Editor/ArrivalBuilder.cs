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

public class ArrivalBuilder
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
        V b=new V(x,0,z);
        V top=b+new V(Rand(-.85f,.85f),h,Rand(-.6f,.6f));
        Beam(bark,b,top,h*.019f);
        if(!fir){
            for(int i=0;i<11;i++){
                float a=i*2.4f;
                V v=new V(Cos(a),0,Sin(a));
                V from=V.Lerp(b,top,Rand(.23f,.84f));
                V elbow=from+(v*.14f+V.up*.08f)*h;
                V end=elbow+(v*.09f+V.up*Rand(.09f,.27f))*h;
                Beam(bark,from,elbow,.105f);Beam(bark,elbow,end,.064f);
                Beam(bark,elbow,elbow+(V.up*.13f+V.Cross(v,V.up)*.09f)*h,.043f);
            }
        } else for(int i=0;i<8;i++){
            float level=.26f+.095f*i;
            V p=V.Lerp(b,top,level);
            float w=h*(1-level)*.41f;
            for(int j=0;j<5;j++){
                float a=(i+j*72)*Deg2Rad+i;
                V tip=p+new V(w*.51f*Cos(a),-w*.24f,w*.51f*Sin(a));
                Beam(pine,p+V.up*w*.13f,tip,w*.32f,w*.44f);
            }
        }
        if(Abs(x)<11&&z>-9&&z<14) Hit(x,2,z,.4f,4,.4f);
    }
    void Grounds()
    {
        Group("Street");
        Box(ground,0,-.13f,-20,220,.24f,240);Hit(0,-.13f,-20,220,.24f,240);
        Box(road,1.4f,0,-48,5.7f,.02f,70);
        Box(road,0,0,-15,150,.025f,5.5f);
        Box(road,1.4f,0,-8,2.22f,.02f,15);
        var wet=Paint("Wet","272b2b",.82f);
        for(int i=0;i<90;i++){
            float z=Rand(-69,-4);
            float x=1.4f+(i%2==0?1:-1)*Rand(.54f,.87f);
            Part(wet,round,new V(x,.014f,z),new V(Rand(.21f,.5f),.003f,Rand(.61f,2.6f)),Q.identity);
        }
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
        for(int i=0;i<285;i++){
            float x=Rand(-49,49),z=Rand(-80,48);
            if((Abs(x)<12&&z<19&&z>-11)||Abs(x-1.4f)<4||Abs(z+15)<3.5f)continue;
            Trees(x,z,Rand(7,19),i%4!=0);
        }
        for(int i=0;i<45;i++)Trees((i%2==0?-1:1)*Rand(12,17),Rand(-10,20),Rand(8,17),i%3!=0);
        Trees(-7.8f,-4,10,false);Trees(8,-3,12,false);Trees(-9,8,12,true);Trees(9,9,10,true);
        Group("Weeds");
        for(int i=0;i<1500;i++){
            float x=Rand(-12,12),z=Rand(-12,13);
            if(Abs(x-1.4f)<1.34f|| (Abs(x)<6.7f&&z>1.5f&&z<12.2f))continue;
            for(int j=0;j<3;j++)Beam(pine,new V(x,0,z),new V(x+Rand(-.16f,.16f),Rand(.09f,.46f),z+Rand(-.12f,.12f)),.035f);
        }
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

    static AudioClip Sound(string name,float seconds,int type)
    {
        string file=Dir+"Blockout/"+name+".wav";
        int n=(int)(seconds*22050);
        using(var w=new BinaryWriter(File.Create(file))){
            w.Write(0x46464952);w.Write(36+n*2);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);w.Write(0x00010001);
            w.Write(22050);w.Write(44100);w.Write(0x00100002);w.Write(0x61746164);w.Write(n*2);
            float phase=0,low=0;
            for(int i=0;i<n;i++){
                float t=i/22050f,u=t/seconds;
                float noise=Rand(-1,1);low=Lerp(low,noise,.12f);
                phase+=(type==0?53-29*u:480+91*Sin(9*t)+27*Sin(43*t))*2*PI/22050f;
                float a=type==0?(.17f*Sin(phase)+.076f*Sin(phase*2)+.62f*low)*(1-u*.74f):
                    type==1?.28f*Sin(PI*u)*(Sin(phase)+.3f*Sin(phase*2)+low)*(.57f+.34f*Sin(t*29)):
                    type==2?(.38f*Sin(410*t)+low)*Exp(-13*t):
                    (noise*.48f+Sin(t*5810)*.21f+Sin(t*9480)*.11f)*(Exp(-61*t)+(t>.092f?Exp(-40*(t-.092f)):0));
                w.Write((short)(Clamp(a,-1,1)*Min(1,(1-u)*25)*28000));
            }
        }
        AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(file);
    }
    void Lighting()
    {
        Group("Sky");
        Part(Paint("Moon","e2efff",glow:2.4f),ball,new V(14,34,29),V.one*3.55f,Q.identity);
        Group(null);
        var sun=Lamp(null,"Moonlight",V.up*20,LightType.Directional,new Color(.56f,.72f,1),1.8f);
        sun.transform.rotation=Q.Euler(29,202,0);sun.shadows=LightShadows.Soft;
        var fill=Lamp(null,"Sky bounce",V.up*18,LightType.Directional,new Color(.55f,.7f,1),1.14f);
        fill.transform.rotation=Q.Euler(41,22,0);
        Lamp(null,"Gate spill",new V(2.52f,2.45f,-7.93f),LightType.Point,new Color(.63f,.78f,1),1.85f,4);
        Lamp(null,"Porch light",new V(1.4f,2.82f,1.15f),LightType.Point,new Color(1,.51f,.23f),6,6);
        Lamp(null,"Attic glow",new V(-3.55f,8,.88f),LightType.Point,new Color(1,.51f,.22f),2,3);
        string path=Dir+"Blockout/Night.asset";
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);}
        T FX<T>() where T:VolumeComponent {
            if(!profile.TryGet(out T component)){component=profile.Add<T>();AssetDatabase.AddObjectToAsset(component,profile);}
            EditorUtility.SetDirty(component);return component;
        }
        FX<VisualEnvironment>().skyType.Override((int)SkyType.Gradient);
        var sky=FX<GradientSky>();sky.top.Override(new Color(.028f,.05f,.103f));
        sky.middle.Override(new Color(.14f,.24f,.38f));sky.bottom.Override(new Color(.009f,.012f,.017f));sky.gradientDiffusion.Override(3);
        var exposure=FX<Exposure>();exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(-.74f);
        var fog=FX<Fog>();fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);
        fog.meanFreePath.Override(61);fog.maximumHeight.Override(17);fog.depthExtent.Override(65);
        fog.albedo.Override(new Color(.5f,.61f,.78f));
        FX<Bloom>().intensity.Override(.19f);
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
        wood=Paint("Timber","49392e");trim=Paint("Weathered","88796a");roof=Paint("Slate","292c32");
        wall=Paint("Boards","746657");black=Paint("Dark","0e1114");warm=Paint("Amber","ffae56",.3f,2.5f);
        bark=Paint("Bark","282424");pine=Paint("Needles","152421");ground=Paint("Soil","36382e");road=Paint("Gravel","55504a",.38f);
        House(); Grounds();
        var player=Node("Misha");
        player.position=new V(1.4f,0,-7.48f);
        var cc=player.gameObject.AddComponent<CharacterController>();
        cc.height=1.76f;cc.center=V.up*.88f;cc.radius=.23f;cc.stepOffset=.23f;
        var walk=player.gameObject.AddComponent<ArrivalWalk>();
        var cam=Node("Eyes",player).gameObject.AddComponent<Camera>();
        cam.transform.localPosition=V.up*1.62f;cam.transform.localRotation=Q.Euler(-21,0,0);
        cam.tag="MainCamera";cam.fieldOfView=68;cam.nearClipPlane=.035f;cam.farClipPlane=220;
        cam.gameObject.AddComponent<HDAdditionalCameraData>().clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
        cam.gameObject.AddComponent<AudioListener>();
        walk.eyes=cam;
        walk.torch=Lamp(cam.transform,"Flashlight",new V(.1f,-.08f,.14f),LightType.Spot,new Color(1,.92f,.78f),64,15);
        walk.torch.spotAngle=48;walk.torch.innerSpotAngle=19;walk.torch.enabled=false;
        Props(walk);Lighting();
        walk.drive=Sound("Engine",7.1f,0);walk.open=Sound("Handle",.37f,3);walk.shut=Sound("Impact",.5f,2);
        walk.hinge=Sound("Hinge",1.28f,1);walk.latch=Sound("Latch",.4f,3);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new System.Exception("Save failed");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
        Debug.Log("ARRIVAL SAVED");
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
        foreach(float t in new[]{2f,4f,9f,13f,16f,19.9f,23f}){
            shot.Invoke(walk,new object[]{t});
            for(int n=0;n<5;n++)cam.Render();
            RenderTexture.active=rt;
            var img=new Texture2D(1280,720,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();
            File.WriteAllBytes("Logs/Arrival"+RoundToInt(t)+".jpg",img.EncodeToJPG(92));
            Object.DestroyImmediate(img);RenderTexture.active=null;
        }
        cam.targetTexture=null;rt.Release();
        Physics.SyncTransforms();
        for(int i=0;i<360;i++){
            var dir=Q.Euler(0,i,0)*V.forward;
            if(!Physics.Raycast(new V(1.4f,1,-7.48f),dir,40))throw new System.Exception("Boundary gap "+i);
        }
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
        Debug.Log("ARRIVAL CHECK OK");
    }
}