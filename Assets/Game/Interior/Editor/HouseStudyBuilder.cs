using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using System.Collections.Generic;
using System.IO;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public class HouseStudyBuilder
{
    const string Dir="Assets/Game/Interior/";
    const string ScenePath=Dir+"HouseStudy.unity";
    const float G=.52f,U=3.63f,A=6.74f,B=-2.59f;
    Transform group;
    Material wall,trim,wood,floor,shade,blue,amber,glass,linen,red;
    Material Mat(string name,string hex,bool glow=false){
        var path=Dir+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find(glow?"HDRP/Unlit":"HDRP/Lit"));AssetDatabase.CreateAsset(m,path);}
        ColorUtility.TryParseHtmlString("#"+hex,out var c);
        m.SetColor(glow?"_UnlitColor":"_BaseColor",c);
        if(!glow)m.SetFloat("_Smoothness",.29f);
        HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);return m;
    }
    void Group(string name){group=new GameObject(name).transform;}
    GameObject Box(string name,Material mat,float x,float y,float z,float w,float h,float d,bool solid=true){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name=name;g.transform.SetParent(group,false);
        g.transform.localPosition=new V(x,y,z);g.transform.localScale=new V(w,h,d);
        g.GetComponent<Renderer>().sharedMaterial=mat;
        if(!solid)Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }
    Light Lamp(float x,float y,float z,bool warm,float power=12,float range=5){
        var go=new GameObject(warm?"Tungsten":"Blue wash");go.transform.position=new V(x,y,z);
        go.transform.SetParent(group);
        var l=go.AddComponent<Light>();l.type=LightType.Point;
        go.AddComponent<HDAdditionalLightData>();
        l.lightUnit=LightUnit.Candela;l.intensity=power;l.range=range;
        l.color=warm?new Color(1,.606f,.31f):new Color(.46f,.69f,1);
        return l;
    }
    void Slab(float y,float x0,float x1,float z0,float z1){
        Box("Slab",floor,(x0+x1)/2,y-.08f,(z0+z1)/2,x1-x0,.16f,z1-z0);
    }
    // Along X by default. Use alongZ for the two side elevations.
    void Span(string name,Material m,float y,float axis,float a,float b,float height,float width,bool alongZ,bool solid=true){
        if(b-a<.001f)return;
        float mid=(a+b)/2;
        Box(name,m,alongZ?axis:mid,y,alongZ?mid:axis,alongZ?width:b-a,height,alongZ?b-a:width,solid);
    }
    void Partition(float y,float axis,float a,float b,bool alongZ=false,float door=100,float size=1.18f){
        void Solid(float p,float q){
            Span("Plaster",wall,y+1.475f,axis,p,q,2.95f,.13f,alongZ);
            Span("Skirt",trim,y+.09f,axis,p,q,.18f,.17f,alongZ,false);
            Span("Rail",trim,y+1.01f,axis,p,q,.047f,.16f,alongZ,false);
        }
        if(door>b){Solid(a,b);return;}
        float l=door-size/2,r=door+size/2;
        Solid(a,l);Solid(r,b);
        Span("Header",wall,y+2.59f,axis,l,r,.72f,.13f,alongZ);
        foreach(float p in new[]{l,r})Span("Jamb",trim,y+1.12f,axis,p-.052f,p+.052f,2.24f,.205f,alongZ);
        Span("Lintel",trim,y+2.225f,axis,l-.13f,r+.13f,.116f,.21f,alongZ);
        Span("Threshold",amber,y+.007f,axis,l,r,.009f,.036f,alongZ,false);
    }
    void Outer(float y,float axis,float a,float b,bool side,params float[] windows){
        float cursor=a;
        foreach(float c in windows){
            Partition(y,axis,cursor,c-.64f,side);
            Span("Sill",wall,y+.305f,axis,c-.64f,c+.64f,.61f,.14f,side);
            Span("Window",glass,y+1.52f,axis,c-.64f,c+.64f,1.82f,.07f,side);
            Span("Spandrel",wall,y+2.69f,axis,c-.64f,c+.64f,.52f,.14f,side);
            foreach(float p in new[]{c-.64f,c,c+.64f})
                Span("Frame",trim,y+1.52f,axis,p-.034f,p+.034f,1.86f,.19f,side,false);
            foreach(float h in new[]{.61f,1.94f,2.43f})
                Span("Frame",trim,y+h,axis,c-.69f,c+.69f,.063f,.22f,side,false);
            cursor=c+.64f;
        }
        Partition(y,axis,cursor,b,side);
    }
    void Shell(float y){
        Group(y==G?"First floor shell":"Upper shell");
        Outer(y,1.7f,-6.5f,-.6f,false,-4.84f,-2.26f);
        Partition(y,-.6f,1.7f,3,true);
        if(y==G){
            Partition(y,3,-.6f,2.5f,false,1.4f,1.8f);
            Box("Entrance",wood,1.26f,y+1.11f,3,1.49f,2.22f,.11f);
            Box("Narrow mirror",blue,2.144f,y+1.11f,3,.268f,2.22f,.11f);
            Outer(y,3,2.5f,6.5f,false,4.88f);
        }else Outer(y,3,-.6f,6.5f,false,1.4f,4.88f);
        Outer(y,-6.5f,1.7f,12,true,3.49f,6.85f,10.21f);
        Outer(y,6.5f,3,12,true,4.6f,7.5f,10.4f);
        Outer(y,12,-6.5f,6.5f,false,-4.74f,-1.72f,1.55f,4.78f);
        // Leave an opening for the long stair on both floors.
        Slab(y,-6.5f,-.6f,1.7f,6.82f);
        if(y==G)Slab(y,-6.5f,-.6f,6.82f,12);
        else {
            Slab(y,-6.5f,-4.92f,6.82f,12);
            Slab(y,-4.92f,-2.16f,6.82f,7.98f);
            Slab(y,-2.16f,-.6f,6.82f,12);
            Slab(y,-4.92f,-2.16f,10.76f,12);
        }
        Slab(y,-.6f,6.5f,3,9.53f);Slab(y,-.6f,6.5f,11.13f,12);
        Slab(y,-.6f,.95f,9.53f,11.13f);Slab(y,4.97f,6.5f,9.53f,11.13f);
    }
    void Stairs(string name,V a,V b,float width){
        // A thin walkable slope underneath the visible treads also leaves
        // headroom for the basement flight directly underneath the main one.
        V delta=b-a,flat=new V(delta.x,0,delta.z);
        int count=18;
        Q yaw=Q.LookRotation(flat);
        for(int i=0;i<count;i++){
            V p=a+delta*((i+.5f)/count);
            Box(name,wood,p.x,p.y,p.z,width,delta.y/count,flat.magnitude/count+.002f,false).transform.rotation=yaw;
        }
        var ramp=Box("Slope",trim,(a.x+b.x)/2,(a.y+b.y)/2-.094f,(a.z+b.z)/2,width,.14f,delta.magnitude);
        ramp.transform.rotation=Q.LookRotation(delta);
        var rail=(yaw*V.right)*width*.47f;
        foreach(int s in new[]{-1,1}){
            V p=(a+b)*.5f+rail*s+V.up*.91f;
            Box("Banister",trim,p.x,p.y,p.z,.06f,.075f,delta.magnitude,false).transform.rotation=ramp.transform.rotation;
            for(int i=0;i<=10;i++){
                V t=V.Lerp(a,b,i*.1f)+rail*s;
                Box("Spindle",wood,t.x,t.y+.446f,t.z,.05f,.92f,.05f,false);
            }
            p-=V.up*.49f;
            var g=Box("Rail collision",wood,p.x,p.y,p.z,.08f,.97f,delta.magnitude,false);
            g.transform.rotation=ramp.transform.rotation;
            g.GetComponent<Renderer>().enabled=false;g.AddComponent<BoxCollider>();
        }
    }
    void Table(string n,float y,float x,float z,float w,float d,float h=.78f){
        Box(n,wood,x,y+h-.043f,z,w,.086f,d);
        foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})
            Box("Leg",trim,x+a*(w*.5f-.075f),y+h*.5f,z+b*(d*.5f-.075f),.087f,h,.087f);
    }
    void Seat(float y,float x,float z){
        Box("Velvet seat",red,x,y+.236f,z,.85f,.47f,.8f);
        Box("Back",red,x,y+.7f,z-.33f,.85f,.66f,.14f);
        foreach(int s in new[]{-1,1})Box("Arm",trim,x+s*.39f,y+.5f,z,.13f,.45f,.82f);
    }
    void Mirror(float y,float x,float z,float w){
        Box("Frame",trim,x,y+1.32f,z,w,2.05f,.12f);
        Box("Mirror proxy",blue,x,y+1.32f,z-.072f,w-.14f,1.87f,.045f);
    }
    void Populate(){
        Group("01 Hall");
        Partition(G,-.6f,3,6.82f,true,5.34f);
        Partition(G,-.6f,6.82f,9.53f,true,8.43f);
        Partition(G,-.6f,9.53f,12,true);
        Partition(G,3.32f,3,7.45f,true,6.39f);
        Partition(G,7.45f,3.32f,6.5f);
        Partition(G,6.82f,-6.5f,-.6f);
        Box("Bench",wood,2.96f,G+.231f,4.63f,.53f,.46f,1.65f);
        foreach(float z in new[]{4.23f,4.79f})Box("Coats",shade,3.01f,G+1.44f,z,.31f,1.27f,.48f);
        Box("Child coat",red,2.93f,G+1.09f,5.16f,.31f,.77f,.32f);
        Box("Mirror frame",trim,-.48f,G+1.27f,3.89f,.124f,2.16f,1.13f);
        Box("Reflection proxy",blue,-.407f,G+1.27f,3.89f,.033f,1.97f,.975f);
        Lamp(1.21f,G+2.41f,5.34f,true,16);Lamp(2.31f,G+2.04f,8.5f,false);
        Group("02 Television");
        Table("TV stand",G,-3.46f,6.335f,1.84f,.64f,.69f);
        Box("CRT",trim,-3.46f,G+1.15f,6.318f,1.28f,.92f,.571f);
        Box("Screen",blue,-3.54f,G+1.15f,6.019f,.96f,.719f,.038f);
        Box("Aerial",trim,-3.46f,G+1.81f,6.34f,.024f,.41f,.024f);
        Box("Sideboard",wood,-1.13f,G+1.05f,3.49f,.68f,2.1f,1.67f);
        Box("Files",amber,-1.49f,G+1.17f,3.5f,.033f,.18f,.48f);
        Seat(G,-3.55f,3.1f);
        Box("Sofa",red,-5.73f,G+.29f,3.61f,.886f,.58f,2.58f);
        Box("Upholstery",red,-6.11f,G+.72f,3.61f,.2f,.66f,2.58f);
        Table("Gramophone",G,-5.49f,5.89f,.95f,.65f);
        Box("Clock",wood,-4.63f,G+1.65f,6.55f,.48f,.58f,.27f);
        Lamp(-3.55f,G+1.31f,5.45f,false,21);Lamp(-2.53f,G+2.1f,2.69f,false,8);
        Box("Rug",red,-3.51f,G+.007f,4.31f,2.87f,.012f,2.78f,false);
        Group("Main staircase");
        Partition(G,9.53f,-.6f,2,false,.17f,1.23f);
        Partition(G,9.53f,2,6.5f,false,5.57f,1.23f);
        // Entry at the left of this wall leads upstairs.
        Stairs("Up to portraits",new V(.95f,G,10.33f),new V(4.97f,U,10.33f),1.6f);
        Stairs("Cellar",new V(.95f,B,10.33f),new V(4.97f,G,10.33f),1.6f);
        foreach(float y in new[]{G,U})Box("Back rail",trim,2.96f,y+.5f,11.15f,4.14f,1,.09f);
        Lamp(3.81f,U+.75f,10.33f,true,9);
        Group("03 Portrait gallery");
        Partition(U,-.6f,3,6.82f,true,5.16f);
        Partition(U,6.82f,-6.5f,3.77f);
        Partition(U,3.77f,6.82f,9.53f,true);
        Partition(U,9.53f,-.6f,4.97f);
        Partition(U,-.6f,6.82f,12,true);
        foreach(float x in new[]{.39f,1.62f,2.85f}){
            Box("Portrait",wood,x,U+1.69f,6.69f,.83f,1.22f,.097f);
            Box("Canvas",shade,x,U+1.69f,6.624f,.69f,1.066f,.042f);
            Box("Shelf",trim,x,U+.985f,6.58f,.97f,.07f,.32f);
            Box("Candle",amber,x,U+1.125f,6.48f,.048f,.223f,.048f);
        }
        Box("Blind corner",wall,.49f,U+1.475f,3.74f,.138f,2.95f,1.41f);
        Lamp(5.36f,U+2.31f,6.52f,false,13);
        Lamp(1.59f,U+1.47f,6.05f,true,12);
        Group("04 Nursery");
        Box("Wardrobe",wood,-1.265f,U+1.076f,3.33f,1,2.152f,1.43f);
        Table("Bed",U,-5.46f,5.26f,1.41f,2.33f,.49f);
        Box("Quilt",linen,-5.46f,U+.577f,5.26f,1.4f,.17f,2.31f);
        Box("Headboard",trim,-5.46f,U+.61f,6.42f,1.44f,1.21f,.101f);
        Box("Pillow",linen,-5.46f,U+.738f,5.995f,.938f,.15f,.48f);
        Table("Desk",U,-2.37f,6.305f,1.58f,.696f);
        Box("Music box",amber,-2.24f,U+.847f,6.189f,.256f,.137f,.19f);
        Seat(U,-2.31f,2.64f);
        Box("Curtain",red,-4.49f,U+1.38f,2.235f,.82f,2.69f,.06f);
        Box("Play mat",red,-3.36f,U+.006f,4.3f,2.27f,.012f,2.11f,false);
        Lamp(-3.71f,U+2.24f,3.32f,false,15);Lamp(-2.4f,U+1.14f,5.94f,true,5);
        Group("05 Loft");
        Slab(A,-6.5f,-.6f,1.7f,7.98f);
        Slab(A,-6.5f,-4.92f,7.98f,12);Slab(A,-2.16f,-.6f,7.98f,12);
        Slab(A,-.6f,6.5f,3,12);
        foreach(int s in new[]{-1,1}){
            float x=-3.55f+1.475f*s;
            Box("Rafter slope",wood,x,A+1.91f,6.85f,4.86f,.117f,10.3f).transform.rotation=Q.Euler(0,0,-s*52.31f);
            Box("Knee wall",trim,-3.55f+1.82f*s,A+.69f,6.85f,.11f,1.38f,10.3f);
        }
        Box("Gable",wall,-3.55f,A+1.93f,1.72f,5.9f,3.86f,.15f);
        Box("Light window",amber,-3.55f,A+1.41f,1.81f,.96f,1.24f,.06f);
        Box("Rear gable",wall,-3.55f,A+1.93f,11.965f,5.9f,3.86f,.11f);
        Table("Sewing table",A,-4.568f,5.1f,.79f,1.97f);
        Box("Trunk",wood,-2.44f,A+.287f,6.34f,.78f,.574f,1.04f);
        foreach(float x in new[]{-4.42f,-3.51f,-2.58f}){
            Box("Stand",trim,x,A+.418f,3.39f,.052f,.835f,.052f);
            Box("Dress form",linen,x,A+1.141f,3.39f,.404f,.69f,.266f);
            Box("Neck",wood,x,A+1.548f,3.39f,.122f,.179f,.119f);
        }
        Lamp(-3.61f,A+2,2.44f,true,12);Lamp(-3.34f,A+2.15f,6.32f,false,16);
        Group("Service staircase");
        Stairs("From kitchen",new V(-4.23f,G,7.98f),new V(-4.23f,U,10.76f),1.38f);
        Stairs("To loft",new V(-2.85f,U,10.76f),new V(-2.85f,A,7.98f),1.38f);
        foreach(float x in new[]{-4.94f,-2.14f})foreach(float y in new[]{U,A})
            Box("Guard",wood,x,y+.49f,9.96f,.085f,.98f,4.07f);
        Box("Landing guard",wood,-4.23f,A+.49f,7.98f,1.38f,.98f,.078f);
        Box("Guard",wood,-2.85f,U+.49f,7.98f,1.38f,.98f,.078f);
        Box("Bottom guard",wood,-2.85f,G+.49f,7.98f,1.38f,.98f,.078f);
        Lamp(-3.6f,U+1.83f,10.96f,false,14);
        Group("06 Kitchen");
        Table("Supper",G,-1.54f,10.18f,1.12f,1.76f);
        foreach(float z in new[]{9.7f,10.2f,10.7f})Box("Jar",amber,-1.65f,G+.907f,z,.19f,.254f,.19f);
        Box("Counter",wood,-5.928f,G+.439f,9.42f,.89f,.878f,3.6f);
        Lamp(-1.78f,G+2.32f,9.88f,true,19);Lamp(-5.19f,G+2.35f,8.46f,false,9);
        Group("07 Bath");
        Box("Enamel",linen,5.762f,G+.32f,4.92f,1.02f,.64f,2.24f);
        Box("Water",shade,5.762f,G+.645f,4.92f,.84f,.03f,2.02f);
        Box("Wash basin",linen,4.51f,G+.47f,6.971f,1.17f,.94f,.624f);
        Mirror(G,4.51f,7.266f,1.25f);
        Lamp(4.88f,G+2.41f,5.98f,false,16);
        Group("08 Basement");
        Slab(B,-6.5f,6.5f,3,12);
        foreach(float z in new[]{3,12})Partition(B,z,-6.5f,6.5f);
        foreach(float x in new[]{-6.5f,6.5f})Partition(B,x,3,12,true);
        Table("Miniature",B,2.7f,8.62f,1.75f,1);
        Box("House model",wood,2.7f,B+1.04f,8.62f,.887f,.52f,.668f);
        foreach(float x in new[]{1.9f,-4.73f})foreach(float z in new[]{5.3f,8.09f})
            Box("Pillar",trim,x,B+1.475f,z,.34f,2.95f,.34f);
        Mirror(B,-2.23f,11.573f,2.64f);
        Box("Threshold proxy",amber,-2.23f,B+.01f,4.55f,2.05f,.02f,.09f,false);
        Box("Plinth",wood,-2.23f,B+.147f,11.52f,2.85f,.294f,.44f);
        Box("Mirror corner",amber,-3.432f,B+.462f,11.459f,.125f,.2f,.035f,false);
        Lamp(-2.23f,B+1.89f,10.24f,false,10);Lamp(2.67f,B+1.58f,8.17f,true,14);
        Lamp(-1.99f,B+2.43f,4.38f,false,6);
    }
    [MenuItem("Dont Look Away/Interior/Create layout study")]
    public static void Build(){
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        new HouseStudyBuilder().Create();
    }
    void Create(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        wall=Mat("Plaster","a89d89");wood=Mat("Wood","69503b");floor=Mat("Floor","56483d");
        trim=Mat("Trim","382d2a");red=Mat("Velvet","6a3735");
        shade=Mat("Dark","191924");linen=Mat("Linen","c5b798");
        blue=Mat("Blue","4a779e",true);amber=Mat("Amber","ea944c",true);glass=Mat("Glass","3f5879",true);
        Shell(G);Shell(U);Populate();
        Group("Review lighting");
        var fill=Lamp(0,12,0,false,1);
        fill.type=LightType.Directional;fill.lightUnit=LightUnit.Lux;fill.intensity=1.33f;
        fill.transform.rotation=Q.Euler(51,27,0);
        var volume=group.gameObject.AddComponent<Volume>();
        volume.isGlobal=true;volume.priority=100;
        string path=Dir+"Review.asset";
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);}
        if(!profile.TryGet(out Exposure exp)){exp=profile.Add<Exposure>();AssetDatabase.AddObjectToAsset(exp,profile);}
        if(!profile.TryGet(out VisualEnvironment env)){env=profile.Add<VisualEnvironment>();AssetDatabase.AddObjectToAsset(env,profile);}
        env.skyType.Override(0);EditorUtility.SetDirty(env);
        exp.mode.Override(ExposureMode.Fixed);exp.fixedExposure.Override(.68f);
        EditorUtility.SetDirty(exp);EditorUtility.SetDirty(profile);volume.sharedProfile=profile;
        Group("Misha - layout review");
        var controller=group.gameObject.AddComponent<CharacterController>();
        controller.radius=.217f;controller.height=1.76f;controller.center=V.up*.88f;
        controller.skinWidth=.019f;controller.stepOffset=.24f;controller.slopeLimit=56;controller.minMoveDistance=0;
        var walk=group.gameObject.AddComponent<StudyWalk>();
        walk.stops=new[]{new V(1.38f,G,3.55f),new V(-2.65f,G,2.05f),new V(5.56f,U,4.86f),new V(-1.17f,U,5.13f),
            new V(-3.51f,A,7.25f),new V(-4.48f,G,7.44f),new V(3.88f,G,6.13f),new V(-.13f,B,6.34f)};
        walk.yaw=new[]{0f,-13f,-90f,-110f,180f,54f,137f,-22f};
        group.position=walk.stops[0];
        var eye=new GameObject("Eyes");eye.transform.SetParent(group,false);eye.transform.localPosition=V.up*1.62f;
        var cam=eye.AddComponent<Camera>();cam.fieldOfView=69;cam.nearClipPlane=.04f;cam.farClipPlane=60;
        cam.tag="MainCamera";eye.AddComponent<AudioListener>();
        eye.AddComponent<HDAdditionalCameraData>().antialiasing=HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        walk.eyes=cam;
        walk.torch=Lamp(0,0,0,true,31,12);walk.torch.transform.SetParent(eye.transform,false);
        walk.torch.transform.localPosition=new V(.08f,-.04f,.16f);walk.torch.color=new Color(1,.91f,.81f);
        walk.torch.type=LightType.Spot;walk.torch.spotAngle=58;walk.torch.innerSpotAngle=21;walk.torch.enabled=false;
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new System.Exception("Study not saved");
        if(Application.isBatchMode)Check();
    }

    public static void Check(){
        EditorSceneManager.OpenScene(ScenePath);
        var walk=Object.FindAnyObjectByType<StudyWalk>();
        var cc=walk.GetComponent<CharacterController>();
        var cam=walk.eyes;
        Physics.SyncTransforms();
        var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
        var img=new Texture2D(960,540,TextureFormat.RGB24,false);
        cam.targetTexture=rt;
        for(int i=0;i<9;i++){
            if(i==8){
                cam.transform.position=new V(-4.23f,G+2.91f,9.13f);
                cam.transform.LookAt(new V(-1.56f,G+1.23f,10.05f));
            }else{
            walk.Jump(i);cc.Move(V.down*.1f);
            if(Abs(walk.transform.position.y-walk.stops[i].y)>.08f)throw new System.Exception("Spawn "+i);
            }
            for(int j=0;j<4;j++)cam.Render();
            RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,960,540),0,0);img.Apply();
            File.WriteAllBytes("Logs/Room"+(i+1)+".jpg",img.EncodeToJPG(92));RenderTexture.active=null;
        }
        cam.transform.localPosition=V.up*1.62f;
        cam.targetTexture=null;rt.Release();Object.DestroyImmediate(img);
        void Step(float x,float z,float y){
            var dest=new V(x,0,z);
            for(int i=0;i<320;i++){
                var p=walk.transform.position;p.y=0;
                if((dest-p).magnitude<.04f)break;
                cc.Move((dest-p).normalized*.036f-V.up*.056f);
            }
            cc.Move(V.down*.13f);
            if(V.Distance(walk.transform.position,new V(x,y,z))>.14f)
                throw new System.Exception("Blocked en route to "+new V(x,y,z)+" at "+walk.transform.position);
        }
        walk.Jump(0);Step(1.32f,5.34f,G);Step(-2,5.34f,G);Step(1.35f,5.34f,G);
        Step(1.35f,8.46f,G);Step(.17f,8.46f,G);Step(.17f,10.33f,G);Step(5.57f,10.33f,U);
        Step(5.57f,5.16f,U);Step(-2.53f,5.16f,U);
        walk.Jump(4);Step(-2.85f,7.31f,A);Step(-2.85f,11.31f,U);
        Step(-4.23f,11.31f,U);Step(-4.23f,7.43f,G);
        Step(-1.51f,7.43f,G);Step(-1.51f,8.43f,G);Step(1.25f,8.43f,G);
        Step(1.25f,6.39f,G);Step(4.13f,6.39f,G);Step(1.25f,6.39f,G);
        Step(1.25f,8.42f,G);Step(5.57f,8.42f,G);Step(5.57f,10.33f,G);
        Step(.32f,10.33f,B);Step(-2.23f,10.33f,B);Step(-2.23f,4.55f,B);
        // Check the view between open doors, and from the bottom flight.
        void Sight(V from,V to){
            foreach(var hit in Physics.RaycastAll(from,(to-from).normalized,(to-from).magnitude)){
                var r=hit.collider.GetComponent<Renderer>();
                if(r&&r.enabled)throw new System.Exception("Sight blocked by "+r.name+" "+hit.point);
            }
            Debug.Log("SIGHT CLEAR "+to);
        }
        Sight(new V(-1.28f,G+1.62f,8.47f),new V(3.75f,G+1.62f,6.3f));
        Sight(new V(-4.23f,G+2.91f,9.13f),new V(-1.56f,G+1.23f,10.05f));
        walk.Jump(5);
        Step(-4.23f,7.43f,G);Step(-4.23f,11.31f,U);Step(-2.85f,11.31f,U);Step(-2.85f,7.31f,A);
        Debug.Log("HOUSE ROUTE OK");
    }
}
