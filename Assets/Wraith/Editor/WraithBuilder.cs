using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering.HighDefinition;

using System.Linq;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

public static class WraithBuilder
{
    const string Dir="Assets/Wraith/";
    const string Model=Dir+"Wraith.fbx";
    const string Scene=Dir+"WraithTest.unity";
    static T Save<T>(T data,string name) where T:U{
        T old=AssetDatabase.LoadAssetAtPath<T>(Dir+name);
        if(old){
            EditorUtility.CopySerialized(data,old);EditorUtility.SetDirty(old);
            U.DestroyImmediate(data);return old;
        }
        AssetDatabase.CreateAsset(data,Dir+name);return data;
    }
    static Texture2D Map(string key,int w,int h,System.Func<float,float,Color> sample,bool linear=false){
        var m=new Texture2D(w,h,TextureFormat.RGBA32,true,linear){name=key,anisoLevel=8};
        var pix=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)pix[y*w+x]=sample((x+.5f)/w,(y+.5f)/h);
        m.SetPixels32(pix);m.Apply();
        EditorUtility.CompressTexture(m,TextureFormat.BC7,TextureCompressionQuality.Fast);
        return Save(m,key+".asset");
    }
    static float S(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
    static float Noise(float a,float b)=>PerlinNoise(a+11.33f,b+5.28f);
    static float Strand(float x)=>Repeat(Sin(x*781.72f)*3416.27f,1);
    static Color Hair(float u,float v){
        float x=u+.016f*Sin(29*v+u*9)+.01f*Sin(16*v+u*24);
        float thin=Strand(Floor(123*x));
        float bands=Noise(x*17,v*2);
        float filaments=.52f+.48f*thin;
        float edge=S(0,.27f,Min(u,1-u));
        float a=S(.37f,.70f,.48f*thin+.32f*bands+.30f*edge)*S(1,.91f+.085f*thin,v);
        float c=(.044f+.14f*bands)*filaments;
        return new Color(c*.87f,c*.83f,c,a);
    }
    static Color Eye(float u,float v){
        float a=u*PI*2,r=v*PI;
        float rings=.5f+.2f*Cos(95*a+Sin(28*r))+.23f*Cos(169*a+2*Sin(r*8));
        float rim=S(.14f,.27f,r)*S(.54f,.39f,r);
        float light=rim*(.72f+.42f*rings);
        float sclera=S(.48f,.56f,r)*(.6f+.4f*Noise(22*u,9*v));
        return new Color(.017f+.7f*light+.38f*sclera,.014f+.8f*light+.30f*sclera,.022f+.82f*light+.27f*sclera);
    }

    static Color Linen(float u,float v){
        float g=Noise(6*u,5*v)*.44f+Noise(19*u,24*v)*.36f+.2f*Noise(98*u,90*v);
        float soil=S(.37f,0,v+g*.29f-.13f)*(.7f+.45f*Noise(u*65,v*7));
        float fleck=S(.61f,.84f,g+.08f*Noise(u*152,v*195));
        float stain=Clamp01(soil+.55f*fleck+.16f*(1-g));
        float shade=.78f+.22f*g+.043f*Cos(u*PI*700)*Sin(v*PI*710);
        Color c=Color.Lerp(new Color(.79f,.748f,.665f),new Color(.186f,.122f,.099f),stain)*shade;
        float a=2*PI*u;
        float row=Min(Abs(v-.054f),Abs(v-.771f));
        float thread=Max(S(.0015f,.0002f,Abs(row-.014f)),S(.0025f,.0007f,Abs(row-.009f*Abs(Sin(26*a)))));
        thread=Max(thread,S(.003f,.0006f,Abs(row-.022f))*S(-.65f,.1f,Sin(a*170)));
        float placket=Min(u,1-u);
        thread=Max(thread,S(.002f,.0006f,Abs(placket-.012f))*S(.77f,.82f,v));
        c=Color.Lerp(c,new Color(.235f,.155f,.107f),thread*.87f);
        c.a=S(.001f,.004f,v-.017f*Pow(Noise(u*220,3.4f),3)-.04f*Pow(Noise(u*53,.89f),6));return c;
    }
    static Color Detail(float x,float y){
        float n=Noise(x*32,y*32),u=Noise(x*120,y*120);
        return new Color(.37f+.19f*u+.07f*n,.44f+.12f*u,.24f+.53f*n,.44f+.12f*Noise(x*115,y*115));
    }
    static void Maps(){
        Map("Silk",512,1024,Hair);
        Map("Filaments",512,512,(x,y)=>{
            float u=x+.016f*Sin(29*y+x*9)+.01f*Sin(16*y+x*24);
            float band=Noise(u*13,y*3);
            float f=Strand(Floor(123*u));
            return new Color(.22f+.45f*band+.2f*f,.5f+.019f*(Noise(x*6,18*y)-.5f),.05f+.49f*band+.3f*f,.25f+.34f*band+.18f*f);
        },true);
        Map("Clouded",512,512,Eye);
        Map("Gown",1024,1024,Linen);
        Map("Grain",512,512,Detail,true);
        Map("Thread",256,256,(x,y)=>new Color(.5f+.06f*Sin(2*PI*56*x)*Cos(2*PI*44*y),.5f+.135f*Cos(2*PI*44*y),.48f,.5f+.135f*Sin(2*PI*56*x)),true);
    }
    static Texture2D Source(string name)=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Apparition/"+name+".png");
    static Texture2D Tex(string key)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+key+".asset");
    // Build a linear HDRP detail mask in the face UVs from anatomical positions.
    static Texture2D Complexion(Mesh m){
        const int n=1024;
        var uv=m.uv;var triangles=m.triangles;var v=m.vertices;
        var pixels=new Color32[n*n];
        for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(128,128,128,128);
        float Area(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        for(int i=0;i<triangles.Length;i+=3){
            int ia=triangles[i],ib=triangles[i+1],ic=triangles[i+2];
            Vector2 a=uv[ia]*n,b=uv[ib]*n,c=uv[ic]*n;
            int x0=Max(0,FloorToInt(Min(a.x,Min(b.x,c.x)))),x1=Min(n-1,CeilToInt(Max(a.x,Max(b.x,c.x))));
            int y0=Max(0,FloorToInt(Min(a.y,Min(b.y,c.y)))),y1=Min(n-1,CeilToInt(Max(a.y,Max(b.y,c.y))));
            float area=Area(b-a,c-a);
            if(Abs(area)<.001f)continue;
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                Vector2 q=new Vector2(x+.5f,y+.5f)-a;
                float s=Area(q,c-a)/area,t=Area(b-a,q)/area;
                if(s<-.005f || t<-.005f || s+t>1.005f)continue;
                V p=v[ia]*(1-s-t)+v[ib]*s+v[ic]*t;
                float k=32.07f/m.bounds.size.z;
                float z=(p.z-m.bounds.max.z)*k+168.33f;
                float u=p.x*k,d=-p.y*k;
                float dx=Abs(u-.28f)-3.16f;
                float front=S(4,8,d);
                float orbit=Exp(-dx*dx*.235f-Pow((z-156.1f)*.72f,2))*front;
                float lips=Exp(-u*u*.105f-Pow((z-149.7f)*1.07f,2))*front;
                float pore=Noise(x*.61f,y*.61f)-.5f;
                float vein=Abs(Noise(u*.7f+Noise(u,z)*.42f,z*.52f+d*.28f)-.46f);
                float network=S(.049f,.004f,vein)*S(.31f,.74f,Noise(u*.5f,z*.52f));
                float albedo=.5f-.31f*orbit-.24f*lips-.085f*network+.11f*pore+.045f*(Noise(u*2,z*3)-.5f);
                pixels[y*n+x]=new Color(albedo,.5f+.21f*pore,.44f+.39f*orbit+.23f*lips,.5f+.18f*(Noise(y*.8f,x*.8f)-.5f));
            }
        }
        var mask=new Texture2D(n,n,TextureFormat.RGBA32,true,true);
        mask.SetPixels32(pixels);mask.Apply();
        EditorUtility.CompressTexture(mask,TextureFormat.BC7,TextureCompressionQuality.Fast);
        return Save(mask,"Complexion.asset");
    }
    static Material Surface(string key){
        var m=new Material(Shader.Find("HDRP/Lit")){name=key};
        void Set(string k,float v)=>m.SetFloat("_"+k,v);
        void Tint(float r,float g,float b)=>m.SetColor("_BaseColor",new Color(r,g,b));
        void BaseMap(Texture2D t)=>m.SetTexture("_BaseColorMap",t);
        void DetailMap(string map,float scale,float strength){
            m.SetTexture("_DetailMap",Tex(map));m.SetTextureScale("_DetailMap",new Vector2(scale,scale));
            Set("DetailNormalScale",strength);Set("DetailAlbedoScale",.29f);Set("DetailSmoothnessScale",.28f);
        }
        Set("Smoothness",.21f);Set("DoubleSidedEnable",1);
        if(key=="Face" || key=="Skin"){
            string src=key=="Face"?"Face":"Fabric";
            BaseMap(Source(src));m.SetTexture("_NormalMap",Source(src+"Normal"));
            Set("NormalScale",.82f);Set("Smoothness",.316f);
            Tint(.89f,.937f,.968f); if(key=="Face"){
                DetailMap("Complexion",1,.63f);
                Set("DetailAlbedoScale",1.07f);
                Set("DetailSmoothnessScale",.46f);
            }else DetailMap("Grain",17,.51f);
        }else if(key=="Lashes" || key=="Hair" || key=="Roots"){
            if(key=="Hair")DetailMap("Filaments",1,1.24f);
            if(key=="Roots")Tint(.036f,.031f,.04f);
            else {
                BaseMap(key=="Lashes"?Source("Lashes"):Tex("Silk"));Set("AlphaCutoffEnable",1);Set("AlphaCutoff",.29f);
            }
            Set("MaterialID",4);Set("Smoothness",key=="Roots"?.19f:.31f);
            m.SetColor("_SpecularColor",new Color(.013f,.012f,.014f));
        }else if(key.StartsWith("Eye")){
            BaseMap(Tex("Clouded"));Set("Smoothness",.85f);
            m.SetTexture("_EmissiveColorMap",Tex("Clouded"));
            m.SetColor("_EmissiveColor",new Color(.38f,.54f,.61f));
        }else if(key=="Button"){Tint(.29f,.214f,.15f);Set("Metallic",.55f);Set("Smoothness",.44f);}else if(key=="Mouth"){Tint(.047f,.009f,.017f);}
        else {
            Set("MaterialID",4);m.SetColor("_SpecularColor",new Color(.06f,.05f,.046f));Tint(.79f,.795f,.783f);BaseMap(Tex("Gown"));DetailMap("Thread",key=="Dress"?11:5,.6f);
            if(key.StartsWith("Sleeve")){m.SetTextureScale("_BaseColorMap",new Vector2(.5f,-.8f));m.SetTextureOffset("_BaseColorMap",new Vector2(.24f,.88f));}
            if(key=="Dress"){Set("AlphaCutoffEnable",1);Set("AlphaCutoff",.51f);}
            if(key=="Lace")Tint(.87f,.76f,.66f);
        }
        HDMaterial.ValidateMaterial(m);
        return Save(m,key+".mat");
    }
    [MenuItem("Apartment/Open Wraith test")]
    public static void OpenPreview(){
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(Scene);
    }

    [MenuItem("Apartment/Rebuild Wraith test")]
    public static void Prepare(){
        if(!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
            !EditorUtility.DisplayDialog("Wraith","Пересоздать тестовую сцену, материалы и префаб Wraith? Все изменения этих файлов будут заменены.", "Пересоздать","Отмена"))) return;
        Maps();
        var scene=EditorSceneManager.OpenScene("Assets/Nocturne/Nocturne.unity");
        var visitor=U.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        visitor.name="Wraith";
        var clip=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
        var animator=visitor.GetComponent<Animator>();
        if(!animator)animator=visitor.AddComponent<Animator>();
        var file=Dir+"Approach.controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(file);
        if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPathWithClip(file,clip);
        animator.runtimeAnimatorController=controller;
        animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var skins=visitor.GetComponentsInChildren<SkinnedMeshRenderer>();
        Complexion(skins.First(r=>r.name=="Face").sharedMesh);
        var button=Surface("Button");
        foreach(var r in skins){
            r.sharedMaterial=r.name.StartsWith("Button")?button:Surface(r.name);
        }
        visitor.transform.position=new V(1.29f,.028f,2.03f);
        visitor.transform.rotation=Quaternion.Euler(0,193,0);
        visitor.transform.localScale=V.one*.967f;
        var cam=Camera.main;
        var player=cam.transform.parent;
        player.position=new V(.61f,.027f,-1.32f);
        player.rotation=Quaternion.Euler(0,11,0);
        cam.transform.localRotation=Quaternion.Euler(13,0,0);
        cam.fieldOfView=48f;
        clip.SampleAnimation(visitor,0);
        var bones=visitor.GetComponentsInChildren<Transform>();
        Transform B(string s)=>bones.First(b=>b.name==s || b.name.StartsWith("mixamorig_"+s+"_"));
        Transform[] Pair(string s)=>new[]{B("Left"+s),B("Right"+s)};
        var motion=visitor.AddComponent<WraithMotion>();
        motion.rig=animator;
        var o=new GameObject("Loose hair");
        o.transform.SetParent(visitor.transform,false);
        var hair=o.AddComponent<WraithHair>();
        motion.head=hair.head=B("Head");
        motion.crown=hair.crown=B("Crown");motion.brow=hair.brow=B("BrowAxis");
        motion.neck=hair.neck=B("Neck");motion.chest=hair.chest=B("Spine2");
        motion.jaw=B("Jaw");motion.eyes=new[]{B("IrisL"),B("IrisR")};
        motion.arms=hair.shoulders=Pair("Arm");motion.forearms=hair.elbows=Pair("ForeArm");motion.hands=hair.hands=Pair("Hand");
        motion.fingers=new[]{"Left","Right"}.SelectMany(s=>bones.Where(b=>b.name.StartsWith("mixamorig_"+s+"Hand") && !b.name.Contains("Hand_") && !b.name.Contains("4_") && !b.name.Contains("Thumb"))).ToArray();
        motion.face=skins.First(r=>r.name=="Face");motion.lashes=skins.First(r=>r.name=="Lashes");
        hair.hips=B("Hips");hair.waist=B("Waist");hair.sternum=B("Sternum");
        motion.dress=skins.First(r=>r.name=="Dress");motion.knees=Pair("Leg");
        motion.Bind();
        o.GetComponent<MeshRenderer>().sharedMaterial=Surface("Hair");
        o.GetComponent<MeshFilter>().sharedMesh=Save(hair.Build(),"Locks.asset");
        PrefabUtility.SaveAsPrefabAssetAndConnect(visitor,Dir+"Wraith.prefab",InteractionMode.AutomatedAction);
        EditorSceneManager.SaveScene(scene,Scene,true);
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Scene);
    }
}
