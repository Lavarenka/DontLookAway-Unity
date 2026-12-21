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
    Transform hatch,landing;
    GameObject guard,support;
    void Hatch(){
        const float x=3,z=31.31f;
        hatch=new GameObject("Hatch - left hinge").transform;
        hatch.SetParent(group);hatch.position=new V(2.27f,A,z);
        for(int i=0;i<7;i++){
            var plank=Box("Hatch board",wood,2.38f+.207f*i,A-.041f,z,.204f,.082f,2.709f,false);
            plank.transform.SetParent(hatch,true);
        }
        foreach(int s in new[]{-1,1}){
            var strap=Box("Iron strap",trim,x,A+.008f,z+s*.93f,1.441f,.015f,.097f,false);
            strap.transform.SetParent(hatch,true);
            Box("Jamb",trim,x+s*.76f,A-.062f,z,.065f,.159f,2.81f,false);
            Box("Sill",trim,x,A-.065f,z+s*1.395f,1.49f,.16f,.067f,false);
        }
        Box("Recessed handle",shade,3.54f,A+.018f,z,.12f,.035f,.318f,false).transform.SetParent(hatch,true);
        // An invisible floor supports the player until the lid lifts.
        support=Box("Hatch support",wood,x,A-.074f,z,1.46f,.148f,2.72f);
        support.GetComponent<Renderer>().enabled=false;
        guard=Box("Shaft guard",wood,x,A+.77f,z,1.46f,1.54f,2.72f);
        guard.GetComponent<Renderer>().enabled=false;guard.SetActive(false);
        for(int i=0;i<16;i++){
            float height=(A-U)*(15-i)/16;
            Box("Tread "+(i+1),wood,x,U+height*.5f-.006f,30.035f+.17f*i,1.46f,height+.012f,.17f);
            Box("Nosing",trim,x,U+height,30.111f+.17f*i,1.45f,.017f,.025f,false);
        }
        Lamp(2.88f,A+1.66f,29.78f,true,7,4);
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
    readonly Transform[] doors=new Transform[9];
    readonly List<StudyWalk.Beat> steps=new();
    GameObject cellar;
    void Beat(int room,float x,float y,float z,string text,GameObject reveal=null,GameObject remove=null){
        steps.Add(new StudyWalk.Beat{room=room,point=new V(x,y,z),label=text,reveal=reveal,remove=remove});
        if(reveal)reveal.SetActive(false);
    }
    GameObject Flame(float x,float y,float z){
        var light=Lamp(x+.08f,y+.065f,z,true,2.35f,2.5f);
        var flame=Box("Flame",amber,x,y,z,.036f,.09f,.036f,false);
        flame.transform.SetParent(light.transform,true);
        return light.gameObject;
    }
    // Hinges face away from the approaching player.
    Transform Gate(int after,float y,float x,float z,bool west=false){
        var hinge=new GameObject("Door after "+(after+1)).transform;
        if(after>=0)doors[after]=hinge;hinge.SetParent(group,false);
        hinge.position=new V(west?x:x-.596f,y,west?z-.596f:z);
        void Panel(Material m,float along,float up,float depth,float width,float height,float thickness,bool solid=false){
            var g=Box("Panel",m,west?x+depth:x-.596f+along,y+up,west?z-.596f+along:z+depth,
                west?thickness:width,height,west?width:thickness,solid);
            g.transform.SetParent(hinge,true);
        }
        Panel(wood,.596f,1.11f,0,1.19f,2.218f,.074f,true);
        foreach(int side in new[]{-1,1}){
            foreach(float level in new[]{.57f,1.65f}){
                Panel(trim,.596f,level,.045f*side,.986f,.886f,.03f);
                Panel(wood,.596f,level,.063f*side,.897f,.799f,.015f);
            }
            Panel(amber,1.032f,1,.085f*side,.103f,.065f,.113f);
        }
        return hinge;
    }
    void Wing(float y,float x0,float x1,float z0,float z1){
        Slab(y,x0,x1,z0,z1);Slab(y+3.11f,x0,x1,z0,z1);
    }
    void Picture(float x,float y,float z,bool side,float w=.9f,float h=1.1f){
        Box("Portrait",wood,x,y,z,side?.095f:w,h,side?w:.095f);
        Box("Canvas",shade,x,y,z,side?.135f:w-.096f,h-.105f,side?w-.096f:.135f,false);
    }
    void Bed(float x,float y,float z,float w,float d,bool canopy){
        Table("Bed",y,x,z,w,d,.49f);
        Box("Quilt",linen,x,y+.577f,z,w,.17f,d);
        Box("Headboard",trim,x,y+.61f,z+d/2, w,1.21f,.101f);
        Box("Pillow",linen,x,y+.738f,z+d/2-.355f,.938f,.15f,.48f);
        if(!canopy)return;
        foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
            Box("Oak post",wood,x+s*w*.474f,y+1.17f,z+t*d*.474f,.078f,2.34f,.078f);
        Box("Canopy",linen,x,y+2.33f,z,w+.1f,.132f,d+.09f);
        foreach(int s in new[]{-1,1}){
            Box("Valance",linen,x+s*w/2,y+2.157f,z,.045f,.29f,d);
            Box("Curtain",red,x+s*w/2,y+1.27f,z+d*.339f,.06f,2.1f,.795f);
            Box("Valance",linen,x,y+2.157f,z+s*d/2,w,.26f,.051f);
        }
    }
    GameObject ground;
    void FirstFloor(){
        ground=new GameObject("Ground floor");
        // Godot looks down -Z. The study measures forward distance along +Z.
        Group("01 Entrance");group.SetParent(ground.transform);
        Wing(G,-2,2,-6,0);Partition(G,-6,-2,2);
        foreach(int s in new[]{-1,1})Partition(G,2*s,-6,0,true);
        Box("Front door",wood,0,G+1.12f,-5.91f,1.29f,2.24f,.096f);
        Box("Mirror panel",blue,.88f,G+1.15f,-5.898f,.286f,2.18f,.081f);
        Partition(G,0,-3.34f,3.34f,false,0,1.31f);Gate(0,G,0,0);
        Box("Bench",wood,-1.62f,G+.24f,-3.38f,.56f,.48f,1.94f);
        foreach(float z in new[]{-3.94f,-3.31f})Box("Coat",shade,-1.731f,G+1.48f,z,.28f,1.254f,.54f);
        Box("Small coat",red,-1.65f,G+1.07f,-2.82f,.31f,.823f,.39f);
        Box("Mirror",blue,1.89f,G+1.42f,-2.51f,.074f,1.86f,1.1f);
        Table("Console",G,1.57f,-4.32f,.53f,1.06f);
        Lamp(1.04f,G+1.65f,-3.94f,true,16);
        Lamp(-1.38f,G+2,-.97f,false,6);
        Beat(0,-1.33f,G+1.23f,-2.82f,"Взять ключ из детского пальто");
        Group("02 Living room");group.SetParent(ground.transform);
        Wing(G,-3.34f,3.34f,0,6);
        Outer(G,-3.34f,0,6,true,1.15f,4.85f);
        Partition(G,3.34f,0,6,true);
        Partition(G,6,-3.34f,3.34f,false,0,1.31f);Gate(1,G,0,6);
        Table("TV stand",G,-2.73f,3,.72f,1.84f,.69f);
        Box("CRT",trim,-2.75f,G+1.15f,3,.571f,.92f,1.28f);
        Box("Screen",blue,-2.45f,G+1.15f,3,.038f,.719f,.96f);
        Box("Aerial",trim,-2.75f,G+1.81f,3,.024f,.41f,.024f);
        Box("Sideboard",wood,2.85f,G+1.05f,4.53f,.68f,2.1f,1.67f);
        Box("Files",amber,2.49f,G+1.17f,4.51f,.033f,.18f,.48f);
        Box("Armchair",red,1.21f,G+.286f,3,.91f,.57f,.85f);
        Box("Chair back",red,1.57f,G+.736f,3,.14f,.84f,.86f);
        Box("Sofa",red,1.67f,G+.29f,.65f,2.02f,.58f,.86f);
        Table("Clock",G,-2.15f,5.42f,1.25f,.64f);
        Box("Rug",red,-.14f,G+.007f,3,3.98f,.012f,2.72f,false);
        Lamp(-1.97f,G+1.44f,3,false,17);Lamp(1.89f,G+1.81f,4.45f,true,6);
        Beat(1,-2.26f,G+1.28f,3,"Посмотреть запись на телевизоре");
        Beat(1,2.32f,G+1.18f,4.53f,"Взять уголок зеркала и ключ из серванта");
        Group("03 Portrait passage");group.SetParent(ground.transform);
        Wing(G,-1.35f,1.35f,6,18);
        foreach(int s in new[]{-1,1})Partition(G,1.35f*s,6,18,true);
        Box("Runner",red,0,G+.009f,12,1.37f,.012f,10.5f,false);
        for(int i=0;i<3;i++){
            float z=8.77f+i*3.11f;
            Picture(-1.226f,G+1.645f,z,true);
            Box("Shelf",wood,-1.138f,G+.991f,z,.331f,.064f,1);
            Box("Candle",linen,-1.063f,G+1.113f,z,.061f,.211f,.061f);

            Beat(2,-.967f,G+1.36f,z,"Свеча "+(i+1)+" из 3   ·   "+new[]{"Степан","Аня","Вера"}[i],Flame(-1.063f,G+1.263f,z));
        }
        Table("Shelves",G,1.004f,15.722f,.41f,1.23f,1.88f);
        for(int i=0;i<3;i++)Box("Shelf",wood,.995f,G+.41f+i*.47f,15.722f,.407f,.047f,1.23f);
        Lamp(-.58f,G+1.9f,8.29f,true,2,3.8f);Lamp(0,G+2.54f,17.23f,false,9);Lamp(.6f,G+2.42f,10.44f,false,5);
        Partition(G,18,-3.42f,3.42f,false,0,1.31f);Gate(2,G,0,18);
        Group("04 Nursery");group.SetParent(ground.transform);
        Wing(G,-3.42f,3.42f,18,24.48f);
        foreach(int s in new[]{-1,1})Partition(G,3.42f*s,18,24.48f,true);
        Outer(G,24.48f,-3.42f,3.42f,false,-1.16f,1.36f);
        Box("Wardrobe",wood,2.74f,G+1.076f,19.61f,.99f,2.152f,1.72f);
        Bed(-2.321f,G,21.55f,1.42f,2.4f,false);
        Table("Desk",G,2.74f,22.831f,.78f,1.762f);
        Box("Music box",amber,2.62f,G+.878f,22.61f,.218f,.198f,.28f);
        Seat(G,-1.32f,19.04f);
        Box("Curtain",red,1.721f,G+1.38f,23.749f,.828f,2.69f,.06f);
        Box("Play mat",red,0,G+.006f,21.36f,2.16f,.012f,2.223f,false);
        Lamp(-1.26f,G+2.23f,23.379f,false,13);Lamp(2.19f,G+1.189f,22.93f,true,5);
        Beat(3,2.455f,G+1.17f,22.61f,"Открыть шкатулку с картинками");
        Beat(3,-1.53f,G+.57f,21.26f,"Прятки   ·   Заглянуть под кровать");
    }
    void Attic(){
        Group("05 Sewing loft");
        Slab(A,-4.65f,2.27f,24.65f,36.7f);Slab(A,3.73f,4.6f,24.65f,36.7f);
        Slab(A,2.27f,3.73f,24.65f,29.95f);Slab(A,2.27f,3.73f,32.67f,36.7f);
        Outer(A,24.65f,-4.65f,4.6f,false,-2.06f);
        Partition(A,36.7f,-4.65f,4.6f);
        Slab(A+3.11f,-4.65f,4.6f,24.65f,36.7f);
        foreach(int s in new[]{-1,1}){
            Partition(A,s<0?-4.65f:4.6f,24.65f,36.7f,true);
            Box("Pitch",wood,3.12f*s,A+2.43f,30.675f,3.49f,.1f,12.04f).transform.rotation=Q.Euler(0,0,-23*s);
            for(int i=0;i<6;i++)
                Box("Rafter",trim,3.12f*s,A+2.35f,25.34f+2.07f*i,3.5f,.14f,.17f).transform.rotation=Q.Euler(0,0,-23*s);
        }
        Hatch();
        Table("Sewing table",A,-2,26.58f,1.87f,.85f);
        Box("Machine base",shade,-2,A+.84f,26.58f,.61f,.12f,.31f);
        Box("Pillar",shade,-2.2f,A+.994f,26.58f,.17f,.29f,.215f);
        Box("Arm",shade,-2,A+1.164f,26.58f,.56f,.135f,.16f);
        Box("Needle",amber,-1.77f,A+1,26.58f,.018f,.19f,.02f);
        for(int i=0;i<3;i++){
            float z=28.45f+1.6f*i;
            Box("Dress form",linen,-3.74f,A+1.24f,z,.362f,.658f,.41f);
            Box("Stand",wood,-3.74f,A+.56f,z,.066f,1.12f,.066f);
        }
        Box("Trunk",wood,-1.4f,A+.36f,35,2,.72f,1.1f);
        Box("Camp bed",linen,2.33f,A+.267f,34.68f,1.25f,.534f,2.15f);
        Lamp(-1.9f,A+1.87f,25.57f,false,19);Lamp(-2.46f,A+1.44f,27,true,7);
        Lamp(.23f,A+2.3f,33,false,13);
        Beat(4,-2,A+1.35f,26.73f,"Осмотреть швейную машинку",remove:support);
        Beat(4,3,A+.21f,29.91f,"Люк открылся   ·   Подойти со стороны верхней ступени");
    }
    void SecondFloor(){
        Group("Landing and upper hall");
        Slab(U,-16.4f,4.6f,27,36.7f);
        Slab(A,-16.4f,-4.65f,27,36.7f);
        Partition(U,29.95f,2.20f,3.8f);
        foreach(float x in new[]{2.20f,3.8f})Partition(U,x,29.95f,34.2f,true);
        Partition(U,34.2f,-4.65f,4.6f,false,3,1.31f);
        landing=Gate(-1,U,3,34.2f);
        Partition(U,4.6f,34.2f,36.7f,true);
        Partition(U,-4.65f,27,36.7f,true,35.5f,1.31f);Gate(6,U,-4.65f,35.5f,true);
        Partition(U,36.7f,-16.4f,-4.65f);
        Partition(U,36.7f,-4.65f,-1.32f,false,-2.92f,1.31f);Gate(5,U,-2.92f,36.7f);
        Partition(U,36.7f,-1.32f,4.6f,false,.51f,1.31f);Gate(4,U,.51f,36.7f);
        // Dark panelled dado below the picture rail.
        foreach(var run in new (float a,float b)[]{(-4.65f,-3.6f),(-2.24f,-.17f),(1.19f,4.6f)})
            Span("Wainscot",wood,U+.51f,36.619f,run.a,run.b,1,.032f,false,false);
        Span("Wainscot",wood,U+.51f,34.281f,-4.65f,2.32f,1,.032f,false,false);
        foreach(float z in new[]{34.31f,36.59f})Span("Cornice",trim,U+2.801f,z,-4.65f,4.6f,.17f,.127f,false,false);
        foreach(float x in new[]{-3.56f,-.74f,1.16f})Picture(x,U+1.75f,34.329f,false,.48f,.62f);
        Picture(-1.76f,U+1.76f,36.57f,false,.39f,.48f);
        foreach(float x in new[]{-1.03f,1.84f}){
            Box("Sconce",trim,x,U+1.84f,36.51f,.155f,.34f,.166f);
            Box("Shade",linen,x,U+1.962f,36.41f,.12f,.16f,.098f);
        }
        Lamp(3,U+2.34f,33.44f,true,6,3.9f);
        Lamp(3,A-.32f,31.15f,false,5,3.4f);
        Lamp(.08f,U+2.39f,35.39f,false,11,4.1f);
        Lamp(-3.78f,U+1.96f,35.55f,true,4.5f,3.2f);
        Beat(5,.51f,U+1.2f,36.51f,"Открыть ближнюю дверь справа — кухня");
        Group("06 Kitchen");
        Wing(U,-1.32f,4.6f,36.7f,42.8f);
        Outer(U,42.8f,-1.32f,4.6f,false,.4f,2.69f);
        Partition(U,4.6f,36.7f,42.8f,true);
        Partition(U,-1.32f,36.7f,42.8f,true);
        Table("Kitchen table",U,2.27f,39.22f,1.32f,2.22f);
        Box("Place setting",linen,1.96f,U+.811f,39.18f,.328f,.06f,.328f);
        Box("Hob",trim,3.96f,U+.49f,39.21f,.98f,.98f,2.93f);
        Box("Counter",wood,1.84f,U+.451f,42.1f,3.21f,.902f,.93f);
        Box("Sink",shade,2.27f,U+.919f,42.1f,.96f,.041f,.635f);
        Lamp(1.42f,U+2.44f,38.79f,true,15);Lamp(3.66f,U+1.78f,41.54f,false,14);
        Beat(5,1.96f,U+1.032f,39.18f,"Проверить лишнюю тарелку");
        Group("07 Bathroom");
        Wing(U,-4.65f,-1.32f,36.7f,41.34f);
        Partition(U,41.34f,-4.65f,-1.32f);Partition(U,-4.65f,36.7f,41.34f,true);
        Box("Tub",linen,-3.91f,U+.3f,39.68f,1.17f,.6f,2.49f);
        Box("Water",blue,-3.91f,U+.593f,39.68f,.97f,.023f,2.26f);
        Table("Washstand",U,-2.31f,40.69f,1.41f,.82f);
        Mirror(U,-2.31f,41.17f,1.08f);
        Lamp(-2.08f,U+2.26f,40.2f,false,13);Lamp(-3.67f,U+1.35f,39.83f,true,4);
        Beat(6,-2.31f,U+1.266f,40.8f,"Через холл в ванную   ·   Ключ Веры у зеркала");
    }
    void Vera(){
        Group("08 Vera - gallery");
        Partition(U,34.3f,-14.1f,-4.65f);
        Partition(U,-16.4f,27,36.7f,true);
        Partition(U,27,-16.4f,-4.65f);
        Partition(U,-14.1f,27,34.3f,true,28.43f,1.31f);
        Box("Open oak door",wood,-13.51f,U+1.09f,27.798f,1.14f,2.18f,.075f);
        for(int i=0;i<8;i++){
            float x=-5.74f-1.355f*i;
            Picture(x,U+1.573f,36.577f,false,.788f,1.05f);
            if(i<6)Picture(x,U+1.59f,34.423f,false,.69f,.95f);
            Box("Beam",trim,x,U+2.82f,35.5f,.16f,.234f,2.4f);
        }
        for(int i=0;i<5;i++){
            float z=34.21f-1.46f*i;
            Picture(-16.268f,U+1.45f,z,true);
            Box("Beam",trim,-15.25f,U+2.82f,z,2.32f,.234f,.17f);
        }
        foreach(float x in new[]{-7.74f,-12.02f}){
            Lamp(x,U+1.88f,34.74f,true,6);
            Box("Sconce",amber,x,U+1.89f,34.49f,.092f,.263f,.108f);
        }
        Lamp(-15.23f,U+2.1f,34.51f,false,8);Lamp(-15.55f,U+1.8f,29.72f,true,6);
        var pin=Box("Hairpin",wood,-15.2f,U+.026f,31.4f,.045f,.041f,.17f,false);
        Group("08 Vera - bedroom");
        Bed(-9.04f,U,32.03f,2.29f,2.86f,true);
        Table("Nightstand",U,-11.08f,33.25f,1.08f,.76f);
        Box("Lamp",amber,-11.08f,U+1.13f,33.25f,.34f,.327f,.34f);
        Lamp(-11.26f,U+1.396f,33.06f,true,13);Lamp(-7.03f,U+2.22f,29.39f,false,15);
        Table("Candle table",U,-11.2f,30,.65f,.65f);
        Box("Candle",linen,-11.2f,U+.91f,30,.058f,.26f,.058f);
        Table("Dresser",U,-10.5f,28.03f,2.07f,.9f,.96f);
        Box("Music box",red,-10.5f,U+1.09f,28.03f,.42f,.26f,.24f);
        Box("Armoire",wood,-5.9f,U+1.181f,31.5f,1.071f,2.362f,2.65f);
        Box("Chest",wood,-13.46f,U+.42f,31.16f,.79f,.84f,1.458f);
        Box("Glass",blue,-13.86f,U+1.53f,31.16f,.075f,1.37f,1.09f);
        Seat(U,-7,28.55f);
        Box("Doll",linen,-7,U+.71f,28.55f,.25f,.48f,.19f);
        Box("Doll head",linen,-7,U+1.056f,28.55f,.219f,.219f,.218f);
        Picture(-8.11f,U+1.54f,27.13f,false,1.15f,1.38f);
        Box("Hidden safe",trim,-8.11f,U+1.52f,27.26f,.7f,.69f,.142f);
        for(int i=-1;i<=1;i++)Box("Lock",amber,-8.11f+.198f*i,U+1.52f,27.361f,.072f,.099f,.05f);
        var cover=Box("Painting over safe",shade,-8.11f,U+1.54f,27.413f,.982f,1.23f,.058f);
        Lamp(-9.88f,U+1.66f,28.27f,true,6);
        Beat(7,-11.08f,U+1.02f,32.91f,"За поворотом   ·   Взять спички у кровати");
        Beat(7,-11.2f,U+1.15f,30,"Зажечь свечу",Flame(-11.2f,U+1.084f,30));
        Beat(7,-10.5f,U+1.375f,28.03f,"Завести шкатулку");
        Beat(7,-7,U+1.285f,28.55f,"Осмотреть куклу");
        Beat(7,-6.56f,U+1.34f,31.5f,"Достать фотографию из шкафа");
        Beat(7,-5.74f,U+1.51f,36.38f,"Вернуть фото в раму у входа в галерею",pin);
        Beat(7,-15.2f,U+.146f,31.4f,"За поворотом   ·   Поднять шпильку",remove:cover);
        Beat(7,-8.11f,U+1.52f,27.51f,"Открыть тайник в спальне Веры");
    }
    void Cellar(){
        Group("09 Cellar");cellar=group.gameObject;
        Wing(B,-6.5f,6.5f,3,12);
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
        Beat(8,2.7f,B+1.45f,8.62f,"Осмотреть макет дома");
        Beat(8,-2.23f,B+1.36f,11.3f,"Вернуть уголок зеркала");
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
        FirstFloor();Attic();SecondFloor();Vera();Cellar();
        cellar.SetActive(false);
        Group("Action cue");
        var marker=Box("Target",amber,0,0,0,.078f,.078f,.078f,false).transform;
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
        walk.stops=new[]{new V(0,G,-5.31f),new V(.42f,G,1.39f),new V(0,G,6.47f),new V(0,G,19.36f),
            new V(-1.16f,A,32.61f),new V(2.7f,U,35.45f),new V(-2.92f,U,37.36f),new V(-12.98f,U,28.61f),new V(-.36f,B,4.07f)};
        walk.yaw=new[]{0f,-29f,0f,-5f,187f,-90f,8f,48f,0f};
        walk.doors=doors;walk.steps=steps.ToArray();walk.basement=cellar;walk.marker=marker;
        walk.firstFloor=ground;walk.hatch=hatch;walk.landing=landing;walk.stairGuard=guard;
        AudioClip Clip(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Yard/"+name+".wav");
        walk.footfalls=new[]{Clip("step0"),Clip("step1"),Clip("step2"),Clip("step3")};
        walk.creak=Clip("creak");walk.slam=Clip("door");walk.latch=Clip("lock_click");
        marker.position=walk.steps[0].point;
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
        void Shot(int n){
            for(int j=0;j<4;j++)cam.Render();
            RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,960,540),0,0);img.Apply();
            File.WriteAllBytes("Logs/Room"+n+".jpg",img.EncodeToJPG(92));RenderTexture.active=null;
        }
        for(int i=0;i<11;i++){
            if(i<9){
                walk.Review(i);Physics.SyncTransforms();cc.Move(V.down*.1f);
                if(Abs(walk.transform.position.y-walk.stops[i].y)>.08f)throw new System.Exception("Spawn "+i);
            }else{
                walk.Review(7);
                cam.transform.position=i==9?new V(-5.23f,U+1.62f,35.5f):new V(-15.21f,U+1.62f,35.43f);
                cam.transform.rotation=Q.Euler(0,i==9?-90:180,0);
            }
            Shot(i+1);
        }
        cam.transform.localPosition=V.up*1.62f;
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
        void Use(){
            Physics.SyncTransforms();
            if(!walk.Use())throw new System.Exception("Cannot use "+walk.marker.position+" at "+walk.transform.position);
            walk.Tick(1.15f);walk.Tick(1.15f);Physics.SyncTransforms();
        }
        walk.Review(0);Physics.SyncTransforms();
        if(walk.Use()||walk.basement.activeSelf)throw new System.Exception("Start state");
        foreach(var door in walk.doors)if(door){
            var box=door.GetComponentInChildren<BoxCollider>();
            var centre=box.bounds.center;
            var axis=box.bounds.size.x>box.bounds.size.z?V.forward:V.left;
            if(!box.Raycast(new Ray(centre-axis,axis),out _,2))throw new System.Exception("Missing gate");
        }
        Step(0,-2.82f,G);Use();
        Step(0,3,G);Step(-1.23f,3,G);Use();
        Step(-.45f,4.53f,G);Step(1.45f,4.53f,G);Use();Step(0,4.53f,G);
        for(int j=0;j<3;j++){
            Step(0,8.77f+3.11f*j,G);
            var flame=walk.steps[3+j].reveal;
            if(flame.activeSelf||walk.doors[2].localRotation!=Q.identity)throw new System.Exception("Early candle or door");
            Use();
            if(!flame.activeSelf)throw new System.Exception("Unlit candle");
        }
        Step(0,22.46f,G);Step(1.51f,22.46f,G);Use();Step(-.43f,21.26f,G);Use();
        Step(-1.86f,27.63f,A);Use();Step(3,28.94f,A);
        if(!walk.Use()||!walk.Descending||cc.enabled)throw new System.Exception("No descent");
        for(int frame=1;frame<=500;frame++){
            walk.Tick(1/30f);Physics.SyncTransforms();
            var eye=cam.transform.position;
            if(!cc.enabled&&Physics.CheckSphere(eye,.065f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                throw new System.Exception("Camera collision "+eye+" frame "+frame);
            if(frame==51)Shot(12);
            if(frame==223)Shot(13);
            if(frame==408)Shot(14);
        }
        if(walk.Chapter!=5||!cc.enabled||walk.Transitioning||walk.doors[4].localRotation!=Q.identity)
            throw new System.Exception("Hall state");
        Step(.51f,35.54f,U);Use();Step(.51f,39.18f,U);Shot(15);Use();
        Step(.51f,35.5f,U);Step(-2.92f,35.5f,U);Step(-2.92f,39.47f,U);Use();
        Step(-2.92f,35.5f,U);Step(-12.2f,35.5f,U);Step(-15.2f,35.5f,U);
        void ToBed(){
            Step(-15.2f,28.43f,U);Step(-12.23f,28.43f,U);
        }
        ToBed();Step(-12.23f,32.62f,U);Use();Step(-12.23f,30,U);Use();
        Step(-11.02f,29.09f,U);Use();Step(-8.1f,29.09f,U);Use();
        Step(-7.02f,29.47f,U);Step(-7.02f,31.5f,U);Use();
        Step(-7.02f,29.47f,U);Step(-12.23f,29.11f,U);Step(-12.23f,28.43f,U);
        Step(-15.2f,28.43f,U);Step(-15.2f,35.5f,U);Step(-5.88f,35.5f,U);Use();
        Step(-15.2f,35.5f,U);Step(-15.2f,31.57f,U);Use();
        ToBed();Step(-12.23f,29.26f,U);Step(-8.09f,29.26f,U);Use();
        Step(.57f,7.32f,B);Step(2.76f,7.32f,B);Use();Step(.46f,7.32f,B);
        Step(-2.23f,10.22f,B);Use();
        if(!walk.Finished||!walk.basement.activeSelf)throw new System.Exception("Basement");
        cam.targetTexture=null;rt.Release();Object.DestroyImmediate(img);
        Debug.Log("HOUSE ROUTE OK");
    }
}
