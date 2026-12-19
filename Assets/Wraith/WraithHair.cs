using System;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

// One chain drives a cluster of tapered, alpha-tested locks. Values are metres.
[DefaultExecutionOrder(600)]
[RequireComponent(typeof(MeshRenderer),typeof(MeshFilter))]
public sealed class WraithHair : MonoBehaviour
{
    public Transform head,crown,brow,neck,chest,sternum,waist,hips;
    public Transform[] shoulders,elbows,hands;
    const int Guides=56, Root=9, Count=26, Locks=5;
    const float Step=1f/60f;
    struct Capsule {
        public V a,v; public float inv,r;
        public void Set(V p,V q,float radius){
            a=p;v=q-p;inv=1/Max(.000001f,v.sqrMagnitude);r=radius;
        }
        public void Project(ref V p,float margin){
            float x=p.x-a.x,y=p.y-a.y,z=p.z-a.z;
            float u=(x*v.x+y*v.y+z*v.z)*inv;
            if(u>1)u=1; else if(u<0)u=0;
            x-=u*v.x;y-=u*v.y;z-=u*v.z;
            float l=x*x+y*y+z*z, radius=r+margin;
            if(l>=radius*radius || l<1e-10f)return;
            float k=radius/Sqrt(l)-1;
            p.x+=x*k;p.y+=y*k;p.z+=z*k;
        }
    }
    struct Guide {
        public float a,length,lean,seed;
        public V normal;
        public bool front;
    }
    struct Ribbon {public float size,phase,turn,offset,splay;}
    Guide[] guides;
    Capsule[] hull;
    Ribbon[] curls;
    V[] node,last,rest,vertices,normals;
    Vector4[] tangents;
    Mesh live;
    float accumulator,scale;
    V previousHead;
    bool init;
    static int Point(int g,int j)=>g*Count+j;
    static int Strip(int g,int k,int j)=>((g*Locks+k)*Count+j)*2;
    public Mesh Build()
    {
        guides=new Guide[Guides]; curls=new Ribbon[Guides*Locks];
        hull=new Capsule[13];
        node=new V[Guides*Count];last=new V[node.Length];rest=new V[node.Length];
        vertices=new V[node.Length*Locks*2];
        normals=new V[vertices.Length];tangents=new Vector4[vertices.Length];
        var uv=new Vector2[vertices.Length];
        int[] tri=new int[Guides*Locks*(Count-1)*6];
        int t=0;
        var random=new System.Random(973);
        float R()=>(float)random.NextDouble();
        for(int g=0;g<Guides;g++){
            float sign=g%2==0?1:-1;
            float u=(g/2+R()*.38f)/(Guides/2);
            float a=sign*(.54f+u*2.64f);
            if(g==0)a=.404f;
            if(g==1)a=-.52f;
            bool front=Abs(a)<1.23f;
            float length=(front?.386f:.5f)+.134f*R()+.04f*Cos(9*a);
            if(g<2)length=.29f+g*.055f;
            guides[g]=new Guide{a=a,front=front,seed=R()*6.28f,length=length,lean=.006f+R()*.014f};
            for(int k=0;k<Locks;k++){
                int b=g*Locks+k;
                curls[b]=new Ribbon{size=(k<2?.028f:k<4?.012f:.0022f)*(.6f+R()*.7f)*(g<2?.39f:1),
                    phase=R()*6.28f,turn=(k==0?0:(R()-.5f)*2.32f),offset=(R()-.5f)*.029f,splay=(R()-.5f)*.06f};
                for(int j=0;j<Count;j++){
                    int i=Strip(g,k,j);
                    float v=j/(Count-1f);
                    uv[i]=new Vector2(0,v);uv[i+1]=new Vector2(1,v);
                    if(j==Count-1)continue;
                    tri[t++]=i;tri[t++]=i+1;tri[t++]=i+2;tri[t++]=i+1;tri[t++]=i+3;tri[t++]=i+2;
                }
            }
        }
        live=new Mesh{name="Midnight hair"};live.MarkDynamic();
        live.vertices=vertices;live.uv=uv;live.triangles=tri;
        init=false;Advance(0,true);
        return live;
    }
    void Start(){GetComponent<MeshFilter>().sharedMesh=Build();}
    void OnDestroy(){if(live && Application.isPlaying)Destroy(live);}
    WraithMotion motion;
    void LateUpdate(){
        if(!live || Time.timeScale<=0)return;
        if(!motion)motion=GetComponentInParent<WraithMotion>();
        if(motion && motion.Paused)return;
        Advance(Time.deltaTime,false);
    }
    void Body()
    {
        V h=head.position;
        V up=(crown.position-h).normalized,fw=(brow.position-h).normalized;
        V right=V.Cross(up,fw).normalized;
        V cv=chest.position, hv=hips.position;
        V fore=(sternum.position-cv).normalized,down=(hv-cv).normalized;
        scale=V.Distance(h,crown.position)*5;
        V P(float y,float z)=>h+scale*(y*up+z*fw);
        hull[0].Set(P(.039f,.006f),P(.101f,.014f),.107f*scale);
        hull[1].Set(P(.003f,.059f),P(.057f,.072f),.062f*scale);
        hull[2].Set(h,neck.position,.069f*scale);
        hull[3].Set(neck.position,cv,.097f*scale);
        hull[4].Set(cv+fore*.004f,hv,.157f*scale);
        hull[5].Set(hv,hv+.2f*scale*down,.244f*scale);
        hull[6].Set(shoulders[0].position,shoulders[1].position,.086f*scale);
        for(int n=0;n<2;n++){
            var a=shoulders[n].position;var e=elbows[n].position;var b=hands[n].position;
            hull[7+n*3].Set(a,e,.077f*scale);
            hull[8+n*3].Set(e,b,.063f*scale);
            hull[9+n*3].Set(b,b+(b-e)*.51f,.051f*scale);
        }
        V back=(hv-waist.position).normalized;
        V side=V.Cross(-down,fore).normalized;
        for(int g=0;g<Guides;g++){
            Guide guide=guides[g];
            float a=guide.a;
            float x=Sin(a),z=Cos(a);
            V normal=right*x+fw*z;
            guides[g].normal=normal;
            for(int j=0;j<=Root;j++){
                float t=(float)j/Root;
                float angle=t*(1.57f+.147f*(1-z));
                float rad=Sin(angle);
                float spread=.004f*Sin(guide.seed+3*t);
                V p=P(.081f+(.132f+spread)*Cos(angle),.013f)+scale*(
                    right*(x*rad*(.106f+spread)+Sign(x)*(.0015f+.009f*Sin(PI*t)))+fw*z*(.065f*(1-t)*(1-rad)+.117f*rad));
                if(j<4)p-=up*scale*.022f*z*z*(1-rad);
                int i=Point(g,j);
                rest[i]=node[i]=last[i]=p;
            }
            V root=node[Point(g,Root)];
            for(int j=Root+1;j<Count;j++){
                float t=(j-Root)/(float)(Count-Root-1);
                float drop=t*guide.length;
                float wave=guide.lean*Sin(guide.seed+drop*23f)*Min(1,drop*9);
                V radial=side*(x*.175f+wave)+(guide.front?fore*(.197f-.022f*Abs(x)):back*(.168f+.018f*Cos(a*11)));
                V target=cv+scale*(radial+down*(drop-.30f));
                V p=root+scale*(V.down*drop+normal*(.016f*Sin(t*PI)+wave));
                p=V.Lerp(p,target,SmoothStep(0,1,Clamp01(drop*4.8f)));
                Constrain(ref p,.015f);
                rest[Point(g,j)]=p;
            }
        }
    }
    void Constrain(ref V p,float margin){
        for(int b=0;b<hull.Length;b++)hull[b].Project(ref p,margin*scale);
    }
    void Advance(float dt,bool reset){
        Body();
        reset|=!init || (previousHead-head.position).sqrMagnitude>.09f || dt>.2f;
        previousHead=head.position;
        if(reset){Array.Copy(rest,node,node.Length);Array.Copy(rest,last,node.Length);init=true;accumulator=Step*4;}
        accumulator+=Min(dt,.066f);
        while(accumulator>=Step){
            accumulator-=Step;
            for(int g=0;g<Guides;g++){
                int i=Point(g,Root+1), end=Point(g,Count);
                for(int k=i;k<end;k++){
                    V p=node[k];V vel=(p-last[k])*.88f;
                    last[k]=p;
                    node[k]=p+V.ClampMagnitude(vel,.024f*scale)+(rest[k]-p)*.084f+V.down*(3.3f*Step*Step*scale);
                }
                float link=guides[g].length*scale/(Count-Root-1);
                for(int pass=0;pass<3;pass++)for(int k=i;k<end;k++){
                    V d=node[k]-node[k-1];float len=d.magnitude;
                    V corr=d*(1-link/Max(.00001f,len));
                    if(k>i)node[k-1]+=corr*.42f;
                    node[k]-=corr*(k>i?.58f:1f);
                    if(pass>0)Constrain(ref node[k],.016f);
                }
            }
        }
        Draw();
    }
    void Draw(){
        Matrix4x4 inv=transform.worldToLocalMatrix;
        V up=(crown.position-head.position).normalized;
        for(int g=0;g<Guides;g++){
            V radial=guides[g].normal;
            V across=V.Cross(radial,up).normalized;
            for(int j=0;j<Count;j++){
                int a=Point(g,j);
                V p=node[a];
                V along=(node[Point(g,Min(Count-1,j+1))]-node[Point(g,Max(0,j-1))]).normalized;
                V lateral=V.ProjectOnPlane(across,along).normalized;
                V outwards=V.Cross(along,lateral).normalized;
                if(V.Dot(outwards,radial)<0)outwards=-outwards;
                float t=j/(Count-1f);
                float u=Clamp01((j-Root)/(float)(Count-Root-1));
                float spread=Min(1,j*.36f);
                float thick=(1-.96f*Pow(u,2.25f))*(.48f+.52f*spread);
                for(int k=0;k<Locks;k++){
                    int i=Strip(g,k,j);
                    Ribbon curl=curls[g*Locks+k];
                    float ang=curl.turn+.26f*Sin(13*t+curl.phase);
                    V dir=lateral*Cos(ang)+outwards*Sin(ang);
                    float bias=curl.offset+u*u*curl.splay*.63f+.006f*Sin(curl.phase+21*t);
                    V center=p+scale*(lateral*bias*spread+outwards*((.0042f+.004f*Cos(t*15+curl.phase))*k*.47f)
                        +V.up*(u*u*curl.splay*.82f));
                    V edge=dir*(.5f*curl.size*thick*scale);
                    V left=center-edge,right=center+edge;
                    if(j>=Root){
                        Constrain(ref left,.006f);
                        Constrain(ref right,.006f);
                    }
                    vertices[i]=inv.MultiplyPoint3x4(left);vertices[i+1]=inv.MultiplyPoint3x4(right);
                    V n=inv.MultiplyVector(outwards-lateral*(.58f*Sin(ang))).normalized;
                    normals[i]=normals[i+1]=n;
                    V tan=inv.MultiplyVector(dir).normalized;
                    tangents[i]=tangents[i+1]=new Vector4(tan.x,tan.y,tan.z,-1);
                }
            }
        }
        live.vertices=vertices;live.normals=normals;live.tangents=tangents;
        live.bounds=new Bounds(new V(0,1.25f,.5f),new V(2,2.5f,3));
    }
}
