using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

// Local axes of casework and door mouldings: +Z faces into the room.
public static class PatinaJoinery
{
    const string Folder="Assets/Patina/Joinery/";
    const string Scene="Assets/Patina/Patina.unity";
    static readonly V X=V.right,Y=V.up,Z=V.forward;
    static readonly Q Top=Q.Euler(-90,0,0),Down=Q.Euler(90,0,0);
    static Transform root;
    static Material walnut,shadow,rail,oak,gilt,bronze,iron,velvet,welt,ivory,plaster,hide,inlay,cloth,leaf;
    static Material Finish(string id,string source,string tint,float repeats,float smoothness,float normal=.65f){
        string path=Folder+id+".mat";
        var src=AssetDatabase.LoadAssetAtPath<Material>("Assets/Nocturne/"+source+".mat");
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(src);AssetDatabase.CreateAsset(m,path);}else m.CopyPropertiesFromMaterial(src);
        ColorUtility.TryParseHtmlString("#"+tint,out var c);
        m.SetColor("_BaseColor",c);
        m.SetTextureScale("_BaseColorMap",Vector2.one*repeats);
        m.SetTextureOffset("_BaseColorMap",Vector2.zero);
        m.SetFloat("_Smoothness",smoothness);
        m.SetFloat("_NormalScale",normal);
        m.SetFloat("_SmoothnessRemapMin",smoothness*.32f);
        m.SetFloat("_SmoothnessRemapMax",Min(1,smoothness+.22f));
        HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);return m;
    }
    static void Finishes(){
        walnut=Finish("Oiled walnut","Chestnut","ceac92",.91f,.53f,.46f);
        rail=Finish("Polished cherry","Rosewood","a38672",1.13f,.51f,.63f);
        shadow=Finish("Dark bead","Chestnut","6e5849",1.1f,.42f);
        oak=Finish("Fielded oak","Chestnut","d8c0a6",.74f,.4f,.55f);
        gilt=Finish("Old brass","Brass","c49d5d",1,.65f);
        bronze=Finish("Antique bronze","Brass","6e4928",1,.51f);
        iron=Finish("Rebate","Brass","231d19",1,.27f);
        velvet=Finish("Oxblood wool","Velvet","946962",2.6f,.16f,.95f);
        welt=Finish("Braided edging","Velvet","c6a08d",2.6f,.23f);
        ivory=Finish("Stucco","Ceiling","ded7c9",.72f,.21f,.14f);
        plaster=Finish("Limewash","Ceiling","e1ded5",2.65f,.23f,.24f);
        hide=Finish("Pine leather","Ceiling","425348",3.3f,.42f,.38f);
        inlay=Finish("Gilt tooling","Brass","d2a455",1,.54f);
        cloth=Finish("Bookcloth","Ceiling","844933",2,.19f);
        leaf=Finish("Book block","Ceiling","c5a674",1.7f,.23f);
    }
    class Part
    {
        public string label;
        readonly List<V> vs=new();
        readonly List<Vector2> uv=new();
        readonly Dictionary<Material,List<int>> subs=new();
        float seed;
        public Part(string name){label=name;}
        List<int> Indices(Material m){
            if(!subs.TryGetValue(m,out var tri)){tri=new();subs.Add(m,tri);}return tri;
        }
        public void Face(Material m,V a,V b,V c,V d,bool vertical=false){
            var e=V.Cross(b-a,d-a);
            if(e.sqrMagnitude<1e-18f)return;
            var ax=Abs(e.x);var ay=Abs(e.y);var az=Abs(e.z);
            V u=ax>ay&&ax>az?Z:X;
            V v=ay>ax&&ay>az?Z:Y;
            if(vertical)(u,v)=(v,u);
            int i=vs.Count;
            void Add(V p){vs.Add(p);uv.Add(new Vector2(V.Dot(p,u)+seed,V.Dot(p,v)+seed*.4f));}
            Add(a);Add(b);Add(c);Add(d);
            var t=Indices(m);
            t.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
        }
        public void Sheet(Material m,int nu,int nv,Func<float,float,V> f,float w,float h,bool flip=false){
            var t=Indices(m);
            for(int j=0;j<=nv;j++)for(int i=0;i<=nu;i++){
                float u=(float)i/nu,v=(float)j/nv;
                int k=vs.Count;
                vs.Add(f(u,v));uv.Add(new Vector2(w*u,h*v));
                if(i==nu||j==nv)continue;
                int next=k+nu+1;
                if(flip)t.AddRange(new[]{k,next,k+1,k+1,next,next+1});
                else t.AddRange(new[]{k,k+1,next,k+1,next+1,next});
            }
        }
        // Chamfered slab with a mitred shoulder on either side.
        public void Slab(Material m,V p,float w,float h,float d,float bevel=.002f,bool upright=false,Q? orientation=null){
            seed=Repeat(seed+.3171f,1);
            var q=orientation??Q.identity;
            float b=Min(bevel,Min(w,Min(h,d))*.41f);
            V C(int i,float cut,float z)=>p+q*new V(((i&3)==0||(i&3)==3?-1:1)*(w*.5f-cut),((i&3)<2?-1:1)*(h*.5f-cut),z);
            float a=d*.5f;
            Face(m,C(0,b,a),C(1,b,a),C(2,b,a),C(3,b,a),upright);
            Face(m,C(3,b,-a),C(2,b,-a),C(1,b,-a),C(0,b,-a),upright);
            for(int j=0;j<4;j++){
                void Strip(float c0,float z0,float c1,float z1)=>Face(m,C(j,c0,z0),C(j+1,c0,z0),C(j+1,c1,z1),C(j,c1,z1),upright);
                Strip(0,-a+b,0,a-b);
                if(b>0){Strip(0,a-b,b,a);Strip(b,-a,0,-a+b);}
            }
        }
        // Profile pairs are inset and relief, in metres.
        public void Frame(Material m,V p,float w,float h,float[] curve,Q? orientation=null,bool open=false){
            var q=orientation??Q.identity;
            V P(int index,int j){
                int corner=index%4;
                float x=(corner==0||corner==3?-1:1)*(w*.5f-curve[j]);
                float y=(corner<2?-1:1)*(h*.5f-(open&&corner<2?0:curve[j]));
                return p+q*new V(x,y,curve[j+1]);
            }
            for(int i=open?1:0;i<4;i++){
                seed=Repeat(seed+.281f,1);
                for(int k=0;k+3<curve.Length;k+=2)
                    Face(m,P(i,k),P(i+1,k),P(i+1,k+2),P(i,k+2),i%2!=0);
            }
        }
        public void Turn(Material m,V p,Q q,int n,params float[] zr){
            float Point(int k)=>zr[k];
            for(int j=0;j+3<zr.Length;j+=2){
                float z=Point(j),r=Point(j+1),z2=Point(j+2),r2=Point(j+3);
                float len=Vector2.Distance(new Vector2(z,r),new Vector2(z2,r2));
                Sheet(m,n,1,(u,v)=>{
                    float radius=Max(.00008f,Lerp(r,r2,v));
                    float a=2*PI*u;
                    return p+q*new V(radius*Cos(a),radius*Sin(a),Lerp(z,z2,v));
                },Max(r,r2)*2*PI,len);
            }
        }
        public void Pipe(Material m,Func<float,V> f,float r,int n,int sides=7){
            Sheet(m,sides,n,(u,v)=>{
                V tangent=(f(Min(1,v+.001f))-f(Max(0,v-.001f))).normalized;
                V basis=Abs(V.Dot(tangent,Z))>.97f?X:Z;
                var rot=Q.LookRotation(tangent,basis);
                return f(v)+rot*new V(Cos(2*PI*u)*r,Sin(2*PI*u)*r,0);
            },2*PI*r,1);
        }
        public GameObject Save(V pos,float yaw=0,bool lightmap=true){
            var go=new GameObject(label);
            go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(pos,Q.Euler(0,yaw,0));
            var mesh=new Mesh{name=label};
            if(vs.Count>62000)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vs);mesh.SetUVs(0,uv);mesh.subMeshCount=subs.Count;
            int sub=0;
            foreach(var t in subs.Values)mesh.SetTriangles(t,sub++);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            if(lightmap)Unwrapping.GenerateSecondaryUVSet(mesh);
            string path=Folder+label+".asset";
            var stored=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!stored){AssetDatabase.CreateAsset(mesh,path);stored=mesh;}
            else{EditorUtility.CopySerialized(mesh,stored);EditorUtility.SetDirty(stored);U.DestroyImmediate(mesh);}
            go.AddComponent<MeshFilter>().sharedMesh=stored;
            go.AddComponent<MeshRenderer>().sharedMaterials=subs.Keys.ToArray();
            Debug.Log("JOIN "+label+" "+stored.vertexCount);
            return go;
        }
    }
    static void Collider(GameObject go,V origin,V size){
        var c=go.AddComponent<BoxCollider>();c.size=size;c.center=origin;
    }
    static float[] Edge(float b,float d)=>new[]{0f,0f,.07f*b,d*.55f,.18f*b,d*.72f,.23f*b,d,.37f*b,d,.44f*b,d*.72f,.48f*b,d*.49f,.58f*b,d*.32f,.78f*b,d*.24f,.84f*b,d*.41f,.92f*b,d*.46f,b,0};

    static void Desk(){
        var p=new Part("Writing bureau");
        var trim=new Part("Desk fittings");
        var feet=new Part("Turned legs");
        V site=new(2.98f,0,-1.24f);
        p.Slab(walnut,new(0,.776f,0),1.775f,.06f,.881f,.010f);
        p.Slab(shadow,new(0,.745f,0),1.73f,.023f,.84f,.005f);
        p.Slab(rail,new(0,.735f,0),1.714f,.014f,.828f,.003f);
        p.Slab(walnut,new(0,.808f,0),1.759f,.012f,.873f,.004f);
        p.Frame(rail,new(0,.814f,0),1.746f,.855f,new[]{0f,0,.003f,.002f,.011f,.002f,.014f,0},Top);
        p.Slab(hide,new(0,.8141f,0),1.45f,.002f,.628f,.0005f);
        foreach(float k in new[]{0f,.006f,.031f}){
            trim.Frame(inlay,new(0,.8152f,0),1.422f-k*2,.600f-k*2,new[]{0f,0,k==0?.0021f:.001f,0},Top);
        }
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
            V mark=new(.669f*i,.8155f,.258f*j);
            trim.Turn(inlay,mark,Top,24,0,.020f,0,.018f);
            for(int a=0;a<4;a++){
                float ang=a*PI/2;
                trim.Pipe(inlay,t=>mark+Top*new V(.013f*Cos(ang)+.009f*Cos(ang+t*2*PI),.013f*Sin(ang)+.009f*Sin(ang+t*2*PI),0),.00075f,14,4);
            }
        }
        p.Slab(shadow,new(0,.646f,-.01f),1.61f,.164f,.764f,.004f);
        p.Slab(rail,new(0,.558f,0),1.656f,.023f,.809f,.004f);
        p.Slab(shadow,new(0,.542f,0),1.645f,.013f,.794f,.003f);
        for(int i=-1;i<=1;i++){
            float w=i==0?.594f:.409f,x=i*.524f;
            V mid=new(x,.649f,.393f);
            p.Slab(oak,mid,w,.139f,.036f,.0045f);
            p.Frame(walnut,mid+Z*.017f,w-.014f,.125f,Edge(.019f,.009f));
            p.Slab(walnut,mid+Z*.020f,w-.056f,.087f,.008f,.003f);
            foreach(float dx in (i==0 ?new[]{-.157f,.157f}:new[]{0f})){
                var grip=mid+new V(dx,.009f,.025f);
                foreach(float s in new[]{-1f,1f}){
                    V pivot=grip+X*(s*.045f);
                    trim.Turn(bronze,pivot,Q.identity,16,-.002f,.016f,.003f,.016f,.006f,.012f,.007f,.008f);
                    trim.Turn(gilt,pivot,Q.identity,14,.005f,.009f,.015f,.007f,.024f,.010f,.027f,0);
                }
                trim.Pipe(gilt,t=>grip+new V(.045f*Cos(PI*t),-.037f*Sin(PI*t),.019f+.01f*Sin(t*PI)),.004f,22,8);
            }
            if(i==0){
                trim.Turn(bronze,mid+Z*.025f,Q.identity,24,0,.019f,.002f,.019f,.003f,0);
                trim.Turn(iron,mid+Z*.028f,Q.identity,14,0,.004f,.0005f,0);
                trim.Slab(iron,mid+new V(0,-.006f,.0285f),.004f,.011f,.001f,0);
            }
        }
        foreach(int s in new[]{-1,1}){
            p.Frame(walnut,new V(s*.808f,.645f,0),.647f,.133f,Edge(.022f,.014f),Q.Euler(0,s*90,0));
            foreach(int k in new[]{-1,1}){
                V v=new(.77f*s,0,.347f*k);
                p.Slab(walnut,v+Y*.643f,.108f,.183f,.109f,.006f,true);
                feet.Turn(walnut,v,Top,24, .008f,.023f,.016f,.03f,.024f,.036f,.042f,.038f,.057f,.03f,.064f,.022f,.084f,.019f,.095f,.024f,.106f,.024f,.111f,.02f,.345f,.035f,.380f,.037f,.390f,.041f,.403f,.041f,.408f,.033f,.417f,.031f,.428f,.038f,.452f,.05f,.463f,.052f,.479f,.048f,.505f,.031f,.52f,.039f,.531f,.045f,.55f,.045f);
                feet.Turn(bronze,v,Top,18,0,.025f,.012f,.026f,.017f,.03f);
                foreach(float y in new[]{.102f,.401f,.524f})
                    feet.Turn(gilt,v+Y*y,Top,20,-.003f,y<.2f?.025f:.042f,.002f,y<.2f?.025f:.042f);
            }
        }
        // The imported articulated lamp has a post but no base.
        var lamp=GameObject.Find("desk_lamp_arm_01 pivot").transform;
        lamp.position=new V(3.145f,.815f,-1.045f);
        Physics.SyncTransforms();
        var foot=lamp.GetComponentsInChildren<Renderer>().First(r=>r.name=="geo_pivot-holder").bounds.center;
        V socket=new(foot.z-site.z,.815f,site.x-foot.x);
        var baseplate=new Part("Desk lamp plinth");
        baseplate.Turn(bronze,V.zero,Top,48,0,.101f,.003f,.105f,.01f,.104f,.013f,.096f,.014f,.089f,.022f,.068f,.026f,.035f,.031f,.023f,.031f,0);
        baseplate.Turn(gilt,V.zero,Top,48,.009f,.1042f,.011f,.103f);
        baseplate.Turn(gilt,V.zero,Top,40,.023f,.05f,.026f,.049f,.028f,.038f,.036f,.029f,.036f,0);
        baseplate.Save(site+Q.Euler(0,-90,0)*socket,0,false);
        foreach(var r in lamp.GetComponentsInChildren<Renderer>()){
            if(r.name.Contains("_wire")){
                r.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }
        var glass=GameObject.Find("mantel_clock_01_glass");
        if(glass){
            var renderer=glass.GetComponent<Renderer>();
            renderer.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        var model=p.Save(site,-90);
        Collider(model,new V(0,.679f,0),new V(1.77f,.273f,.88f));
        foreach(float x in new[]{-.77f,.77f})foreach(float z in new[]{-.347f,.347f})Collider(model,new V(x,.27f,z),new V(.095f,.54f,.095f));
        feet.Save(site,-90,false);trim.Save(site,-90,false);
        var stack=new Part("Bound journals");
        for(int i=0;i<3;i++){
            float w=.205f-i*.012f,d=.287f-i*.016f;
            V pos=new(-.52f,.816f+i*.041f,.105f);
            var q=Q.Euler(0,7-11*i,0);
            var cover=i==0?cloth:i==1?hide:walnut;
            void Page(Material m,V local,float a,float b,float c,float bevel=.001f)=>stack.Slab(m,pos+q*local,a,b,c,bevel,false,q);
            Page(leaf,new V(0,.020f,-.002f),w-.012f,.032f,d-.012f);
            foreach(float y in new[]{.002f,.038f})Page(cover,Y*y,w,.004f,d);
            Page(cover,new V(w/2-.004f,.02f,0),.012f,.039f,d,.004f);
            foreach(float z in new[]{-.37f*d,-.318f*d,.318f*d,.37f*d})Page(gilt,new V(w/2+.001f,.02f,z),.004f,.036f,.003f);
            stack.Frame(inlay,pos+Y*.0403f,w-.025f,d-.026f,new[]{0f,0,.0014f,0},q*Top);
        }
        stack.Save(site,-90);
        var bounce=U.Instantiate(GameObject.Find("Moonlight on the entrance"),root);
        bounce.name="Desk window bounce";
        bounce.transform.position=new V(2.36f,1.48f,-.85f);
        var l=bounce.GetComponent<Light>();
        l.range=2.65f;l.intensity=9.7f;l.color=new Color(.62f,.77f,1f);
        bounce.GetComponent<HDAdditionalLightData>().affectSpecular=true;
    }

    static void Door(){
        V at=new(-.45f,0,-3.742f);
        var leaf=new Part("Four panel oak door");
        var jamb=new Part("Cased door opening");
        var lockset=new Part("Mortise and knob");
        // The stiles and rails sit proud of the recessed field. Preserve the light gap.
        leaf.Slab(shadow,new(0,1.117f,.004f),1.246f,2.2f,.045f,.004f);
        foreach(int side in new[]{-1,1}){
            leaf.Slab(walnut,new(side*.552f,1.117f,.032f),.139f,2.199f,.032f,.003f,true);
            foreach(bool upper in new[]{false,true}){
                float y=upper?1.604f:.55f,h=upper?.975f:.765f;
                V middle=new(side*.26f,y,.026f);
                leaf.Frame(rail,middle,.449f,h,Edge(.042f,.03f));
                leaf.Frame(shadow,middle+Z*.001f,.37f,h-.08f,new[]{0f,.005f,.007f,.008f,.014f,.001f});
                leaf.Frame(oak,middle,.348f,h-.098f,new[]{0f,0,.009f,.002f,.031f,.018f,.034f,.020f});
                leaf.Slab(oak,middle+Z*.009f,.28f,h-.166f,.022f,.001f,true);
            }
            var post=new V(side*.702f,1.116f,.009f);
            jamb.Slab(shadow,post,.15f,2.232f,.142f,.004f,true);
            jamb.Slab(walnut,new V(side*.705f,.118f,.021f),.176f,.236f,.168f,.006f,true);
            jamb.Slab(rail,new V(side*.705f,.239f,.029f),.18f,.018f,.169f,.003f);
            jamb.Slab(walnut,new V(side*.705f,2.302f,.019f),.165f,.164f,.155f,.005f);
            jamb.Frame(rail,new V(side*.705f,2.302f,.095f),.142f,.142f,Edge(.015f,.009f));
            jamb.Turn(walnut,new V(side*.705f,2.302f,.096f),Q.identity,36,0,.052f,.008f,.051f,.012f,.044f,.004f,.039f,.007f,.031f,.015f,.02f,.02f,0);
        }
        leaf.Slab(walnut,new(0,1.117f,.032f),.073f,2.199f,.032f,.002f,true);
        foreach(var r in new[]{new Vector2(.092f,.15f),new Vector2(1.024f,.186f),new Vector2(2.154f,.126f)})
            leaf.Slab(walnut,new V(0,r.x,.032f),.966f,r.y,.032f,.002f);
        // Top and side casings, continuous ogee, cap, lintel.
        jamb.Slab(shadow,new V(0,2.302f,.01f),1.25f,.161f,.136f,.002f);
        jamb.Frame(walnut,new(0,1.186f,.078f),1.542f,2.372f,
            new[]{0f,0,.007f,.013f,.019f,.02f,.028f,.018f,.032f,.009f,.035f,.007f,.042f,.013f,.049f,.009f,.063f,.002f,.077f,.001f,.093f,.005f,.106f,.016f,.118f,.017f,.126f,.006f,.131f,.004f,.136f,.009f,.142f,.003f},null,true);
        jamb.Slab(shadow,new(0,2.403f,.035f),1.6f,.046f,.128f,.004f);
        jamb.Slab(walnut,new(0,2.44f,.038f),1.652f,.033f,.153f,.004f);
        jamb.Slab(rail,new(0,2.466f,.045f),1.678f,.024f,.158f,.005f);
        foreach(float y in new[]{.265f,1.064f,1.961f}){
            V a=new(-.626f,y,.058f);
            lockset.Turn(bronze,a,Top,14,-.074f,0,-.071f,.012f,-.059f,.012f,-.055f,.009f,.055f,.009f,.058f,.012f,.071f,.012f,.074f,0);
            for(int j=-1;j<=1;j++)lockset.Turn(gilt,a+Y*(.034f*j),Top,12,-.001f,.0096f,.001f,.0096f);
        }
        V p=new(.552f,1.026f,.049f);
        lockset.Slab(bronze,p,.073f,.223f,.008f,.003f);
        lockset.Frame(gilt,p+Z*.004f,.066f,.215f,new[]{0f,0,.002f,.001f,.004f,0});
        foreach(int s in new[]{-1,1}){
            V boss=p+new V(0,.109f*s,.001f);
            lockset.Turn(bronze,boss,Q.identity,28,-.002f,.033f,.003f,.033f,.005f,.029f,.005f,0);
            lockset.Turn(gilt,boss+Y*(s*.012f),Q.identity,16,.005f,.006f,.007f,.006f,.009f,0);
            lockset.Slab(iron,boss+Y*(s*.012f)+Z*.009f,.007f,.001f,.001f,0,false,Q.Euler(0,0,20*s));
        }
        V knob=p+Y*.037f;
        lockset.Turn(gilt,knob,Q.identity,36,.003f,.034f,.009f,.034f,.012f,.03f,.01f,.026f,.015f,.023f,.021f,.018f,.022f,.013f,.044f,.014f,.047f,.019f,.051f,.019f);
        lockset.Turn(bronze,knob,Q.identity,40,.05f,.017f,.055f,.027f,.062f,.034f,.071f,.036f,.078f,.036f,.088f,.033f,.095f,.028f,.099f,.022f,.1f,.013f,.101f,0);
        lockset.Turn(gilt,knob,Q.identity,40,.071f,.0362f,.074f,.037f,.077f,.0365f);
        lockset.Turn(gilt,knob,Q.identity,32,.097f,.024f,.1f,.023f,.101f,.019f,.099f,.016f);
        V key=p-Y*.057f;
        lockset.Turn(gilt,key,Q.identity,28,.004f,.021f,.007f,.021f,.009f,.017f,.008f,0);
        lockset.Turn(iron,key+Y*.006f,Q.identity,18,.009f,.006f,.01f,0);
        lockset.Face(iron,key+new V(-.005f,-.012f,.0095f),key+new V(.005f,-.012f,.0095f),key+new V(.002f,.006f,.0095f),key+new V(-.002f,.006f,.0095f));
        var door=leaf.Save(at);Collider(door,new V(0,1.115f,.016f),new V(1.25f,2.2f,.08f));
        jamb.Save(at);lockset.Save(at,0,false);
    }

    static void Wall(string name,V p,float yaw,float length,bool low=true,bool high=true){
        var body=new Part(name);
        // Paired y and depth samples sweep the profile along the wall.
        void Run(Material m,params float[] section){
            float w=length*.5f;
            for(int k=0;k+3<section.Length;k+=2){
                V a=new V(-w,section[k],section[k+1]),b=new V(-w,section[k+2],section[k+3]);
                body.Face(m,a,a+X*length,b+X*length,b);
            }
        }
        if(low){
            Run(shadow,0,.085f,.012f,.085f,.019f,.077f,.024f,.065f,.026f,.058f);
            Run(walnut,.023f,.06f,.117f,.06f,.121f,.058f,.126f,.049f,.136f,.044f,.141f,.042f,.147f,.046f,.152f,.047f,.156f,.044f,.16f,.026f);
            Run(rail,.153f,.031f,.161f,.03f,.167f,.028f,.17f,.017f);
            if(high){
                Run(walnut,.642f,.017f,.657f,.021f,.66f,.032f,.664f,.041f,.67f,.044f,.678f,.035f,.681f,.045f,.694f,.048f,.712f,.051f,.72f,.054f,.731f,.064f,.743f,.065f,.748f,.061f,.751f,.036f);
                Run(rail,.748f,.05f,.755f,.052f,.759f,.071f,.765f,.074f,.781f,.075f,.788f,.07f,.792f,.062f,.792f,-.024f);
            }
            int count=Max(1,RoundToInt(length/.682f));
            float period=length/count;
            float y=high?.405f:.44f,h=high?.489f:.56f;
            for(int i=0;i<count;i++){
                float x=-length/2+(i+.5f)*period;
                body.Slab(walnut,new V(x,y,.0075f),period-.005f,h,.017f,.0018f,true);
                body.Frame(rail,new(x,y,.015f),period-.071f,h-.043f,Edge(.023f,.016f));
                body.Frame(oak,new(x,y,.0161f),period-.122f,h-.094f,new[]{0f,0,.012f,.001f,.029f,.008f,.034f,.009f});
                body.Slab(oak,new(x,y,.021f),period-.19f,h-.162f,.0085f,.001f,true);
                body.Slab(shadow,new V(x-period*.5f+.012f,y,.014f),.024f,h,.019f,.002f,true);
                body.Slab(shadow,new V(x+period*.5f-.012f,y,.014f),.024f,h,.019f,.002f,true);
            }
        }
        if(high){
            Run(ivory,3.026f,-.024f,3.026f,.002f,3.033f,.012f,3.043f,.012f,3.047f,.009f,3.054f,.004f,3.073f,.004f,3.077f,.021f,3.085f,.025f,3.098f,.023f,3.102f,.019f,3.114f,.023f,3.13f,.032f,3.144f,.046f,3.154f,.063f,3.16f,.087f,3.162f,.109f,3.171f,.123f,3.18f,.125f,3.183f,.155f,3.189f,.168f,3.202f,.169f);
        }
        body.Save(p,yaw);
    }
    static void Architecture(){
        Wall("South short",new(-2.455f,0,-3.88f),0,2.45f);
        Wall("South long",new(2.005f,0,-3.88f),0,3.35f);
        Wall("North",new(0,0,3.88f),180,7.36f);
        Wall("West",new(-3.68f,0,0),90,7.76f);
        Wall("East desk",new(3.68f,0,-1.94f),-90,3.88f);
        Wall("East corner",new(3.68f,0,3.29f),-90,1.18f);
        Wall("Window skirting",new(3.68f,0,1.35f),-90,2.7f,true,false);
        // Continue the cornice above the door and window using the same section.
        Wall("Overdoor crown",new(-.45f,0,-3.88f),0,1.56f,false);
        Wall("Window crown",new(3.68f,0,1.35f),-90,2.7f,false);
        GameObject.Find("Plaster").GetComponent<Renderer>().sharedMaterial=plaster;
        var plasterwork=new Part("Plaster ceiling rose");
        plasterwork.Turn(ivory,V.zero,Down,72,0,.426f,.006f,.425f,.01f,.42f,.011f,.414f,.008f,.41f,.008f,.389f,.014f,.382f,.024f,.375f,.024f,.365f,.02f,.36f,.014f,.354f,.013f,.342f,.009f,.335f,.009f,.165f,.016f,.158f,.02f,.148f,.013f,.136f,.015f,.124f,.024f,.111f,.027f,.096f,.028f,.064f,.025f,0);
        for(int i=0;i<20;i++){
            float a=i*PI/10;
            V ray=new(Cos(a),0,Sin(a)),side=new(-Sin(a),0,Cos(a));
            plasterwork.Sheet(ivory,8,16,(u,v)=>{
                float r=.167f+.163f*v;
                float s=(u*2-1),amp=Sin(PI*v);
                float bump=.019f*amp*(1-s*s)*(.92f+.22f*Cos(PI*s*3));
                return ray*r+side*(.039f*s*Pow(Max(0,amp),.73f)) -Y*(.008f+bump);
            },.078f,.16f,true);
        }
        plasterwork.Save(new V(0,3.2f,.55f),0,false);
    }

    static void Upholstery(){
        var p=new Part("Folded velvet throw");
        var seam=new Part("Blanket stitching");
        var couch=GameObject.Find("Sofa_01 pivot").GetComponentInChildren<MeshFilter>();
        var collider=couch.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh=couch.sharedMesh;
        Physics.SyncTransforms();
        // Height samples come from the actual cushion mesh. Roll the cloth over
        // a rounded corner, then constrain the hanging portion from the front.
        V Point(float u,float v){
            float z=-.829f+.677f*u+.023f*Sin(v*5.1f+u*2)+.006f*Sin(11*u+4*v);
            float a=u*PI*2+.14f*Sin(v*6+u*8)+.087f*Sin(17*u+3*v);
            float lift=.004f+.015f*Pow(.5f+.5f*Sin(5*a+v*4),2)+.008f*Pow(.5f+.5f*Cos(9*a+v*3),3);
            float x,y;
            if(v<=.37f){
                x=Lerp(-3.13f+.033f*Sin(3*a),-2.718f,v/.37f);
                y=.576f;
                if(collider.Raycast(new Ray(new V(x,.68f,z),V.down),out var hit,.2f))y=hit.point.y;
                y+=lift;
            }else if(v<.555f){
                float f=(v-.37f)/.185f;
                float angle=f*PI*.5f;
                float top=.576f;
                if(collider.Raycast(new Ray(new V(-2.718f,.68f,z),V.down),out var h,.2f))top=h.point.y;
                x=-2.718f+(.159f+lift)*Sin(angle);
                y=.438f+(top-.438f+lift)*Cos(angle);
            }else{
                float t=(v-.555f)/.445f;
                y=.438f-t*(.362f+.024f*Sin(3*a+.25f)+.014f*Cos(a));
                x=-2.559f+lift+t*(.016f+.019f*Cos(4*a+.42f*t)+.011f*Sin(7*a));
                if(collider.Raycast(new Ray(new V(-2.29f,y,z),-X),out var h,.32f))x=Max(x,h.point.x+.005f);
            }
            return new V(x,y,z);
        }
        p.Sheet(velvet,96,104,Point,.68f,1.04f);
        foreach(float u in new[]{.002f,.998f})seam.Pipe(welt,t=>Point(u,t),.0035f,95,6);
        foreach(float v in new[]{.944f,.958f,.996f})seam.Pipe(welt,t=>Point(t,v)+X*.001f,.0025f,110,6);
        for(int n=0;n<74;n++){
            float u=(n+.5f)/74;
            V b=Point(u,1);
            seam.Pipe(welt,t=>b+new V(.005f*Sin(t*3+n)*t,-(.023f+.008f*Sin(n*4))*t,.004f*t*Sin(n*15)),.0015f,4,4);
        }
        U.DestroyImmediate(collider);
        p.Save(V.zero,0,false);seam.Save(V.zero,0,false);
        for(int i=0;i<2;i++){
            var pad=new Part("Cushion "+i);
            float sign=i==1?-1:1;
            V C(float u,float v,int side){
                float a=u*2-1,b=v*2-1;
                float puff=Pow(Max(0,(1-a*a)*(1-b*b)),.49f);
                float shift=.004f*Sin(a*21+b*3)*Cos(7*b)+.003f*Sin(b*17+a*6);
                float tuft=.031f*Exp(-19*(a*a+b*b));
                float x=.083f*puff-tuft+shift*puff+.003f;
                return new V(-.081f*b+side*x,.229f*b*(1+.09f*a*a),.244f*a*(1+.087f*b*b)+.016f*sign*b);
            }
            pad.Sheet(velvet,48,48,(u,v)=>C(u,v,1),.5f,.5f,true);
            pad.Sheet(velvet,24,24,(u,v)=>C(u,v,-1),.5f,.5f);
            foreach(float q in new[]{0f,1f}){
                pad.Pipe(welt,t=>C(t,q,1),.005f,44,6);
                pad.Pipe(welt,t=>C(q,t,1),.005f,44,6);
            }
            pad.Turn(welt,C(.5f,.5f,1),Q.Euler(0,90,0),16,0,.013f,.006f,.013f,.01f,0);
            pad.Save(new V(-3.141f,i==0?.816f:.83f,i==0?.815f:-.611f),sign*8,false);
        }
    }
    [MenuItem("Apartment/Refit Patina furniture")]
    public static void Build(){
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||
            !EditorUtility.DisplayDialog("Patina","Заменить стол, дверь, панели, обивку и потолок в Patina? После обновления нужно заново запечь свет.","Обновить","Отмена")))return;
        var scene=EditorSceneManager.OpenScene(Scene);
        if(!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/Patina","Joinery");
        Finishes();
        var previous=GameObject.Find("Patina handcrafted interior");
        if(previous)U.DestroyImmediate(previous);
        root=new GameObject("Patina handcrafted interior").transform;
        string[] retire={"Door","Doorframe","Architrave","Header","Stile","Panel","Recess","Hardware","Writing desk","Desk leg","Millwork","Thrown velvet","Pillow0","Pillow1","Loose sheets"};
        foreach(var r in U.FindObjectsByType<MeshRenderer>()){
            if(!r.transform.parent || !(r.transform.parent.name=="Shell"||r.transform.parent.name=="Furniture"))continue;
            if(r.name=="Panels")r.sharedMaterial=shadow;
            if(retire.Contains(r.name)||(r.name=="Rail" && r.transform.position.z< -3)||
                (r.name=="Binding"&&r.transform.position.x>2))U.DestroyImmediate(r.gameObject);
        }
        Desk();Door();Architecture();Upholstery();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }
}
