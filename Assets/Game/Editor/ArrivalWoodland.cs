using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using R=UnityEngine.Random;

public partial class ArrivalBuilder
{
    const string ForestArt=Dir+"Woodland/";
    readonly Dictionary<string,Material> forestMaterials=new();
    readonly Dictionary<string,Mesh> models=new();

    void ImportSpecies(string key,string tint,bool clipped,params int[] variants)
    {
        var m=Paint("Forest_"+key,tint,clipped?.19f:.26f);
        string tex=clipped?key+".png":key+"_diff_1k.jpg";
        Surface(m,tex,0,key+"_nor_gl_1k.jpg",clipped,ForestArt);
        m.enableInstancing=true;
        if(clipped){
            m.SetFloat("_AlphaCutoff",.42f);
            m.SetFloat("_AlphaCutoffShadow",.48f);
        }
        HDMaterial.ValidateMaterial(m);
        EditorUtility.SetDirty(m);
        forestMaterials[key]=m;
        foreach(int i in variants){
            var obj=AssetDatabase.LoadAssetAtPath<GameObject>(ForestArt+key+i+".obj");
            models[key+i]=obj.GetComponentInChildren<MeshFilter>().sharedMesh;
        }
    }

    void Place(string key,int variant,float x,float y,float z,float span,float angle,bool shadow=false)
    {
        var obj=Node(key,root);
        var model=models[key+variant];
        float size=Max(model.bounds.size.x,model.bounds.size.y,model.bounds.size.z);
        obj.localScale=V.one*(span/size);
        obj.localRotation=Q.Euler(0,angle,0);
        V center=model.bounds.center;
        center.y=model.bounds.min.y;
        obj.localPosition=new V(x,y,z)-obj.localRotation*(obj.localScale.x*center);
        obj.gameObject.AddComponent<MeshFilter>().sharedMesh=model;
        var r=obj.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial=forestMaterials[key];
        if(!shadow)r.shadowCastingMode=ShadowCastingMode.Off;
        r.lightProbeUsage=LightProbeUsage.Off;
        var lod=obj.gameObject.AddComponent<LODGroup>();
        lod.SetLODs(new[]{new LOD(span<.65f?.032f:.046f,new Renderer[]{r})});
        lod.RecalculateBounds();
    }

    bool ClearForPlants(float x,float z)
    {
        if(z>1.1f&&z<12.5f&&Abs(x)<6.9f)return false;
        if(z>11.45f&&z<34.5f&&Abs(x)<11.5f)return false;
        if(z>-.85f&&z<3.6f&&x<-6.34f)return false;
        if(z>13.6f&&z<15.75f&&x<3.25f)return false;
        if(z<1.5f&&Abs(x-1.4f)<1.18f)return false;
        if(z>-4.44f&&z< -2.65f&&Abs(x+3.5f)<.91f)return false;
        if(z>-3.38f&&z<-.82f&&Abs(x-5.59f)<1.65f)return false;
        return true;
    }
    void Woodland()
    {
        var old=R.state;
        R.InitState(421);
        const string fern="fern_02", shrub="shrub_02", grass="grass_medium_01", nettle="nettle_plant";
        const string stone="rock_moss_set_01", stump="tree_stump_01", log="dead_tree_trunk_02";
        ImportSpecies(fern,"d3bf93",true,0,2);
        ImportSpecies(shrub,"b89a7e",true,1,3);
        ImportSpecies(grass,"d2b38c",true,3,4,12);
        ImportSpecies(nettle,"c5b297",true,0);
        ImportSpecies(stone,"9a9d95",false,2,5);
        ImportSpecies(stump,"bfaa91",false,0);
        ImportSpecies(log,"ac9f87",false,0);
        Group("Woodland edge");
        for(int i=0;i<86;i++){
            float z=Rand(-11.2f,18.4f);
            float x=(i%2==0?-1:1)*Rand(11.5f,15.3f);
            if(i%3==0){x=Rand(-14,14);z=Rand(39.5f,42);}
            if(z>9)x+=Sign(x)*4;
            Place(shrub,i%4<2?1:3,x,-.125f,z,Rand(1.62f,3.54f),Rand(0,360));
        }
        for(int i=0;i<50;i++){
            float z=Rand(-57,-18.65f);
            float x=1.4f+(i%2==0?-1:1)*Rand(4.35f,8.25f);
            Place(shrub,3,x,-.12f,z,Rand(1.52f,3.4f),Rand(0,360));
        }
        // The playable path stays flat. Banks rise beyond the perimeter and the road.
        for(int i=0;i<46;i++){
            float z=Rand(-69,36),x=(i%2==0?-1:1)*Rand(17,38);
            if(i%4==0){x=Rand(-36,36);z=Rand(26,40);}
            if(Abs(z+15)<8)z-=Sign(-15-z)*8;
            float width=Min(Rand(9,23),Max(9,Abs(z+15)*1.75f));
            if(z>10&&Abs(x)<25)x+=Sign(x)*10;
            if(z>20&&Abs(x)<15)z+=24;
            Part(ground,ball,new V(x,-1.55f,z),new V(Min(width,Abs(x)+10),Rand(5,10),width),Q.identity);
        }
        Group("Understory");
        for(int j=0;j<12;j++){
            float z=-7.6f+j*1.93f;
            if(z>=10)z+=24;
            foreach(int s in new[]{-1,1}){
                Place(shrub,3,s*Rand(9.91f,10.51f),-.045f,z,Rand(1.85f,2.6f),Rand(0,360));
                Place(fern,0,s*Rand(9.12f,9.55f),-.04f,z,1.37f,Rand(0,360));
            }
        }
        Place(stump,0,-5.46f,-.072f,-4.93f,1.03f,65,true);
        Place(stump,0,7.71f,-.1f,.54f,1.28f,265,true);
        Place(log,0,-8.85f,-.17f,-6.37f,3.44f,30,true);
        Place(log,0,13.14f,-.17f,15.38f,3.51f,30,true);
        Hit(-5.46f,.18f,-4.93f,.6f,.53f,.58f);
        Hit(7.71f,.24f,.54f,.77f,.64f,.75f);
        foreach(V p in new[]{new V(-8.85f,0,-6.37f),new V(13.14f,0,15.38f)}){
            var t=Node("Fallen trunk",root);t.localPosition=p;t.localRotation=Q.Euler(0,30,0);
            var c=t.gameObject.AddComponent<BoxCollider>();c.center=V.up*.17f;c.size=new V(3,.52f,.53f);
        }
        for(int i=0;i<72;i++){
            float x=Rand(-10.5f,10.5f),z=Rand(-8.55f,16.75f);
            if(!ClearForPlants(x,z))continue;
            bool edge=Abs(x)>9||z>15.8f||z< -7.76f||Abs(x)<6.23f&&z>.66f;
            if(edge)Place(shrub,i%2==0?3:1,x,-.074f,z,Rand(.95f,1.85f),Rand(0,360),true);
            Place(stone,i%2==0?2:5,x,-.11f,z,Rand(.23f,.61f),Rand(0,360));
        }
        foreach(V p in new[]{new V(-5.2f,0,.91f),new V(-2.7f,0,.76f),new V(4.26f,0,1.35f),new V(6.1f,0,1.91f),
              new V(-7.16f,0,-5.32f),new V(-4.42f,0,-3.99f),new V(8.29f,0,-2.34f),new V(4.8f,0,-7.84f),
              new V(-4.96f,0,-8.16f),new V(9.86f,0,-6.07f),new V(-9.91f,0,5.47f)}){
            Place(shrub,1,p.x,-.11f,p.z,Rand(1.27f,1.91f),Rand(0,360),true);
            Place(fern,0,p.x+.4f,-.035f,p.z-.52f,1.11f,Rand(0,360));
        }
        for(int k=0;k<12;k++) {
            float a=Rand(0,2*PI);
            Place(fern,k%2==0?0:2,-3.5f+1.17f*Sin(a),-.037f,-3.55f+1.17f*Cos(a),Rand(.62f,1.18f),Rand(0,360));
        }
        Group("Roadside grass");
        for(int j=0;j<110;j++){
            float x=1.4f+(j%2==0?1:-1)*Rand(3.06f,4.6f);
            Place(grass,j%2+3,x,-.02f,Rand(-54,-18.3f),Rand(.43f,.86f),Rand(0,360));
        }
        Group("Ground flora");
        for(int i=0;i<125;i++){
            float x=Rand(-10.5f,10.5f),z=Rand(-8.7f,16.6f);
            if(!ClearForPlants(x,z))continue;
            float span=Rand(.53f,1.23f);
            Place(fern,i%2==0?0:2,x,-.044f,z,span,Rand(0,360));
            if(i%3==1) Place(nettle,0,x+.23f,-.03f,z+.15f,Rand(.35f,.65f),Rand(0,360));
            for(int j=0;j<3;j++){
                Place(grass,3+j%2,x+Rand(-.49f,.49f),-.015f,z+Rand(-.38f,.38f),Rand(.25f,.68f),Rand(0,360));
            }
        }
        for(int j=0;j<140;j++){
            float x=1.4f+(j%2==0?1:-1)*Rand(.83f,1.6f);
            float z=Rand(-11.7f,-1.22f);
            if(z>-10.2f&&z< -7.2f)continue;
            Place(grass,j%3==0?12:4,x,-.018f,z,Rand(.18f,.45f),Rand(0,360));
        }
        Group(null);
        R.state=old;
    }
    // Tapered trunks and forked limbs share the same baked forest mesh.
    void Snag(V pos,float height,bool close)
    {
        var points=new List<V>();
        var faces=new List<int>();
        int sides=close?7:4;
        void Limb(V a,V b,float w,float tip){
            var axis=(b-a).normalized;
            var u=V.Cross(axis,Abs(axis.y)>.92f?V.forward:V.up).normalized;
            var v=V.Cross(axis,u);
            int start=points.Count;
            for(int k=0;k<sides;k++){
                float angle=2*PI*k/sides;
                var offset=(u*Cos(angle)+v*Sin(angle))*Rand(.88f,1.14f);
                points.Add(a+offset*w);points.Add(b+offset*tip);
                int p=start+k*2,q=start+(k+1)%sides*2;
                faces.AddRange(new[]{p,q,p+1,p+1,q,q+1});
            }
        }
        void Branch(V a,V dir,float len,float radius,int depth){
            V b=a+dir*len;
            Limb(a-dir*radius*.52f,b,radius,radius*(depth>0?.66f:.12f));
            if(depth==0)return;
            var turn=V.Cross(dir,V.up).normalized;
            Branch(b,(dir+R.insideUnitSphere*.41f+V.up*.13f).normalized,len*.78f,radius*.71f,depth-1);
            var split=(dir*.63f+turn*(R.value>.5f?1:-1)*.78f+V.up*.43f).normalized;
            Branch(V.Lerp(a,b,.8f),split,len*.64f,radius*.54f,depth-1);
        }
        V p=V.zero;
        float thick=height*.018f;
        for(int j=0;j<10;j++){
            V end=p+new V(Rand(-.024f,.024f),.1f,Rand(-.021f,.021f))*height;
            Limb(p-V.up*.04f,end,thick*(1.08f-.098f*j),thick*(.98f-.097f*j));
            if(j>=2){
                float a=j*2.39f+Rand(-.5f,.5f);
                V dir=new V(Cos(a),Rand(.02f,1f),Sin(a));
                Branch(p,dir.normalized,height*Rand(.058f,.117f),thick*(.53f-.041f*j),close?4:2);
            }
            p=end;
        }
        var mesh=new Mesh();
        mesh.SetVertices(points);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
        Part(bark,mesh,pos,V.one,Q.identity);
    }
}
