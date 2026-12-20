using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

// The roots are combed in head space. Free lengths use damped position based
// dynamics in world space. Four different fibre layers follow each simulated lock.
[DefaultExecutionOrder(600)]
[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class VisitorHair : MonoBehaviour
{
    public VisitorRig rig;
    public Transform sternum;
    const int Strands=72, Layers=4, Root=11, Rows=35;
    const float Step=1f/90;
    struct Strand {
        public float x,z,phase,length,depth,wave;
        public V outward;
        public int front,fine;
    }
    struct Fibre {public float width,bias,phase,twist,lift,splay;}
    struct Capsule {
        public V a,d; public float inv,r;
        public void Set(V p,V q,float radius){
            a=p; d=q-p; r=radius; inv=1/Max(d.sqrMagnitude,1e-9f);
        }
        public bool Near(V p,float pad){
            float x=p.x-a.x,y=p.y-a.y,z=p.z-a.z;
            float t=(x*d.x+y*d.y+z*d.z)*inv;
            if(t>1)t=1;else if(t<0)t=0;
            x-=t*d.x;y-=t*d.y;z-=t*d.z;
            float limit=r+pad;
            return x*x+y*y+z*z<limit*limit;
        }
        public void Push(ref V p,float gap){
            float x=p.x-a.x,y=p.y-a.y,z=p.z-a.z;
            float t=(x*d.x+y*d.y+z*d.z)*inv;
            if(t>1)t=1;else if(t<0)t=0;
            x-=t*d.x;y-=t*d.y;z-=t*d.z;
            float l=x*x+y*y+z*z,rad=r+gap;
            if(l>=rad*rad)return;
            if(l<1e-12f){p.y-=rad;return;}
            float delta=rad/Sqrt(l)-1;
            p.x+=x*delta;p.y+=y*delta;p.z+=z*delta;
        }
    }
    const int Hull=24;
    NativeArray<Capsule> body;
    NativeArray<Strand> locks;
    NativeArray<Fibre> fibres;
    NativeArray<V> points,previous,target,positions,normals;
    NativeArray<Vector4> tangents;
    NativeArray<int> near;
    float scale,remainder;
    float overrideStep=-1;
    public void PlaybackStep(float seconds,bool cut){
        overrideStep=seconds;
        if(cut)ResetMotion();
    }
    V lastHead,lastFront,head,up,forward,across;
    bool ready;
    V supportN;float supportD;
    public void SetSupport(V point,V normal){
        supportN=normal.normalized;supportD=V.Dot(point,supportN);
    }
    Mesh mesh;
    static float Ease(float x)=>x*x*(3-2*x);
    static float Ramp(float x,float a,float b)=>Ease(Clamp01((x-a)/(b-a)));
    void OnEnable(){
        if(!Application.isPlaying || !rig || !sternum)return;
        body=new NativeArray<Capsule>(Hull,Allocator.Persistent);
        near=new NativeArray<int>(Hull*Strands,Allocator.Persistent);
        locks=new NativeArray<Strand>(Strands,Allocator.Persistent);
        fibres=new NativeArray<Fibre>(Strands*Layers,Allocator.Persistent);
        int nodes=Strands*Rows,vertices=nodes*Layers*2;
        points=new NativeArray<V>(nodes,Allocator.Persistent);
        previous=new NativeArray<V>(nodes,Allocator.Persistent);
        target=new NativeArray<V>(nodes,Allocator.Persistent);
        positions=new NativeArray<V>(vertices,Allocator.Persistent);
        normals=new NativeArray<V>(vertices,Allocator.Persistent);
        tangents=new NativeArray<Vector4>(vertices,Allocator.Persistent);
        Build();
        GetComponent<MeshFilter>().sharedMesh=mesh;
        Simulate(0,true);
    }
    void OnDisable(){
        if(!body.IsCreated)return;
        body.Dispose();near.Dispose();locks.Dispose();fibres.Dispose();
        points.Dispose();previous.Dispose();target.Dispose();
        positions.Dispose();normals.Dispose();tangents.Dispose();
        if(mesh)Destroy(mesh);
        mesh=null;ready=false;
    }
    void LateUpdate(){
        if(!mesh||Time.timeScale<=0)return;
        float dt=overrideStep<0?Time.deltaTime:overrideStep;
        overrideStep=-1;
        if(dt>0||!ready)Simulate(dt,false);
    }
    public void ResetMotion(){ready=false;}

    void Build(){
        var rng=new System.Random(19431);
        float R()=>(float)rng.NextDouble();
        var uv=new Vector2[positions.Length];
        var faces=new int[Strands*Layers*(Rows-1)*6];
        int t=0;
        for(int g=0;g<Strands;g++){
            float sign=(g%2==0?1:-1);
            float u=(g/2+R()*.63f)/(Strands/2);
            float a=sign*(.64f+u*2.51f)+(sign>0?-.08f:.075f);
            if(g<4)a=new[]{.34f,-.51f,.49f,-.67f}[g];
            bool front=Abs(a)<1.29f;
            float length=(front?.367f:.472f)+R()*.163f+.038f*Sin(7*a);
            if(g<4)length=.206f+.047f*g+R()*.055f;
            locks[g]=new Strand{x=Sin(a),z=Cos(a),front=front?1:0,fine=g<4?1:0,length=length,
                phase=6.283f*R(),depth=R(),wave=.009f+.016f*R()};
            for(int k=0;k<Layers;k++){
                int b=g*Layers+k;
                float width=k==0?.0195f:k==1?.011f:k==2?.006f:.00105f;
                fibres[b]=new Fibre{width=width*(.78f+R()*.45f)*(g<4?.46f:1),
                    phase=6.283f*R(),bias=(R()-.5f)*(.01f+k*.0085f),twist=(R()-.5f)*(.89f+.58f*k),
                    lift=.002f*k+R()*.002f,splay=(R()-.5f)*(.008f+k*.019f)};
                int tile=k==0?rng.Next(3):k==1?rng.Next(3,6):rng.Next(6,8);
                bool flip=R()>.5f;
                if(k==3)tile=7;
                else if(tile==7)tile=6;
                for(int j=0;j<Rows;j++){
                    int i=2*(b*Rows+j);
                    float v=j/(Rows-1f);
                    uv[i]=new Vector2((tile+(flip?.998f:.002f))/8,v);
                    uv[i+1]=new Vector2((tile+(flip?.002f:.998f))/8,v);
                    if(j==Rows-1)continue;
                    faces[t++]=i;faces[t++]=i+1;faces[t++]=i+2;
                    faces[t++]=i+1;faces[t++]=i+3;faces[t++]=i+2;
                }
            }
        }
        mesh=new Mesh{name="Raven | Wraith II"};
        mesh.MarkDynamic();mesh.SetVertices(positions);mesh.uv=uv;mesh.triangles=faces;
    }

    V Skull(float y,float z)=>head+(up*y+forward*z)*scale;
    // Cross sections of the imported dress, collar and sleeves, in metres.
    void Fit(){
        head=rig.skull.position;up=rig.Up;forward=rig.Forward;
        across=V.Cross(up,forward).normalized;
        scale=V.Distance(rig.top.position,head)/.192f;
        V neck=rig.neck.position,chest=rig.chest.position,hip=rig.hips.position;
        V fore=(sternum.position-chest).normalized;
        V spine=(chest-hip).normalized,side=V.Cross(spine,fore).normalized;
        void Set(int n,V a,V b,float r){Capsule c=default;c.Set(a,b,r*scale);body[n]=c;}
        void Row(int n,V mid,float width,float radius)=>Set(n,mid-width*scale*side,mid+width*scale*side,radius);
        Set(0,Skull(.028f,.011f),Skull(.102f,.011f),.095f);
        Set(1,Skull(.011f,.057f),Skull(.081f,.054f),.054f);
        Set(2,Skull(.042f,.086f),Skull(.061f,.083f),.035f);
        Set(3,Skull(-.01f,.015f),neck,.069f);
        Row(4,neck-.036f*scale*spine,.076f,.099f);
        Row(5,chest+scale*(.009f*fore+.04f*spine),.043f,.132f);
        Row(6,chest+scale*(.017f*fore-.045f*spine),.033f,.134f);
        Row(7,rig.waist.position+scale*.016f*fore,.045f,.149f);
        Row(8,hip,.061f,.177f);
        Row(9,hip-.138f*scale*spine,.07f,.216f);
        Row(10,hip-.325f*scale*spine,.087f,.243f);
        // The gap between chest and waist is widest over the shoulder blades during a twist.
        Set(21,chest-fore*(.041f*scale),rig.waist.position-fore*(.059f*scale),.104f);
        for(int i=0;i<2;i++){
            var arm=rig.arms[i];int n=11+5*i;
            V a=arm.a.position,b=arm.b.position,c=arm.end.position;
            Set(n,a,b,.08f);
            Set(n+1,b,V.Lerp(b,c,.79f),.069f);
            Set(n+2,V.Lerp(b,c,.7f),c,.054f);
            Set(n+3,c,arm.digits[6].position,.048f);
            Set(n+4,arm.digits[5].position,arm.digits[14].position,.046f);
            V thumb=arm.digits[2].position;
            Set(22+i,arm.digits[0].position,thumb+(thumb-arm.digits[1].position)*.9f,.024f);
        }
        for(int g=0;g<Strands;g++){
            Strand s=locks[g];
            V normal=across*s.x+forward*s.z;
            s.outward=normal;locks[g]=s;
            int start=g*Rows;
            for(int j=0;j<=Root;j++){
                float u=j/(float)Root;
                float angle=u*(1.345f+.077f*(1-s.z)),r=Sin(angle);
                float part=(1-r)*(.069f*s.z+.006f*Sin(s.phase));
                float volume=.002f+.008f*s.depth+.002f*Sin(6*u+s.phase);
                float lift=(.124f+volume)*Cos(angle)-.021f*s.z*s.z*(1-r);
                float w=s.x*r*(.093f+volume)+Sign(s.x)*(.006f*Sin(PI*u))+.005f*(1-r)*Sin(2*s.phase);
                V p=Skull(.084f+lift,.009f+part+s.z*r*(.109f+volume))+across*(scale*w);
                int i=start+j;
                points[i]=previous[i]=target[i]=p;
            }
            V root=points[start+Root];
            V fan=side*(s.x*(s.front!=0?.141f:.188f))+
                fore*(s.front!=0?.153f+s.depth*.021f:-.122f-.065f*Abs(s.z)-.019f*s.depth);
            for(int j=Root+1;j<Rows;j++){
                float t=(j-Root)/(Rows-Root-1f),drop=s.length*t;
                float wave=s.wave*Sin(s.phase+24*drop)*Ramp(drop,0,.105f);
                V hang=root+scale*(V.down*drop+normal*(wave+.014f*Sin(t*PI)));
                V drape=chest+scale*(fan+spine*(.319f-drop)+side*wave+fore*(.009f*Sin(36*drop+s.phase)));
                float upright=Ramp(spine.y,.15f,.85f);
                target[start+j]=V.Lerp(hang,drape,Ramp(drop,.046f,.285f)*upright*(s.fine!=0?.48f:.92f));
            }
        }
    }
    // Each worker owns a disjoint range of guide nodes, contact indices and vertices.
    // Complete before uploading the single shared mesh or releasing any native buffer.
    [BurstCompile(CompileSynchronously=true)]
    struct Solve : IJobParallelFor {
        [ReadOnly] public NativeArray<Capsule> body;
        [ReadOnly] public NativeArray<Strand> locks;
        [ReadOnly] public NativeArray<Fibre> fibres;
        [ReadOnly] public NativeArray<V> target;
        [NativeDisableParallelForRestriction] public NativeArray<V> points,previous;
        [NativeDisableParallelForRestriction] public NativeArray<int> near;
        [NativeDisableParallelForRestriction,WriteOnly] public NativeArray<V> positions,normals;
        [NativeDisableParallelForRestriction,WriteOnly] public NativeArray<Vector4> tangents;
        public float scale;
        public Matrix4x4 inv;
        public V gravity,up,supportN;
        public float supportD;
        public int steps;
        int baseIndex;

        // Cache nearby colliders for the whole tuft, not just the centre line.
        int Nearby(V p,float margin){
            int count=0;
            for(int b=0;b<body.Length;b++)if(body[b].Near(p,margin))near[baseIndex+count++]=b;
            return count;
        }
        void Resolve(ref V p,int count,float pad){
            for(int n=0;n<count;n++)body[near[baseIndex+n]].Push(ref p,pad);
            p+=supportN*Max(0,supportD+pad-V.Dot(p,supportN));
        }
        void Relax(int start,float link,int passes){
            int first=start+Root+1;
            for(int pass=0;pass<passes;pass++){
                for(int i=first;i<start+Rows;i++){
                    V d=points[i]-points[i-1];
                    V pull=d*(1-link/Max(d.magnitude,.000001f));
                    if(i>first)points[i-1]+=.36f*pull;
                    points[i]-=(i==first?1:.64f)*pull;
                    if(pass+1==passes || pass==1){
                        int count=Nearby(points[i],.039f*scale);
                        if(count>0||V.Dot(points[i],supportN)<supportD+.015f*scale){
                            V before=points[i];
                            V resolved=before;
                            Resolve(ref resolved,count,.014f*scale);
                            points[i]=resolved;
                            // Remove most of the extra velocity from contact corrections.
                            previous[i]+=(resolved-before)*.72f;
                        }
                    }
                }
            }
        }
        V Smoothed(int start,int j){
            int i=start+j;
            if(j<Root-3||j>=Rows-2)return points[i];
            return (points[i-2]+points[i+2]+(points[i-1]+points[i+1])*4+points[i]*6)*.0625f;
        }

        public void Execute(int g){
            baseIndex=g*Hull;
            int start=g*Rows;
            float link=locks[g].length*scale/(Rows-Root-1);
            for(int step=0;step<steps;step++){
                for(int i=start+Root+1;i<start+Rows;i++){
                    float u=(i-start-Root)/(Rows-Root-1f);
                    V p=points[i];
                    V v=V.ClampMagnitude((p-previous[i])*(.862f+.056f*u),.017f*scale);
                    previous[i]=p;
                    // Read both neighbours at the same instant. The node on the left
                    // has already advanced, so its old position is in previous.
                    V bend=i==start+Rows-1?V.zero:(previous[i-1]+points[i+1]-p*2)*.15f;
                    float spring=.0105f+.068f*(1-u)*(1-u);
                    points[i]=p+v+gravity+bend+(target[i]-p)*spring;
                }
                Relax(start,link,4);
            }
            if(steps==0)Relax(start,link,1);
            Strand s=locks[g];
            V acrossLock=V.Cross(-up,s.outward).normalized;
            for(int j=0;j<Rows;j++){
                V p=Smoothed(start,j);
                float t=j/(Rows-1f),u=Max(0,(j-Root)/(Rows-Root-1f));
                V down=(Smoothed(start,Min(Rows-1,j+1))-Smoothed(start,Max(0,j-1))).normalized;
                // Transport the ribbon frame along the curve, including rapid head tilts.
                V lat=V.ProjectOnPlane(acrossLock,down).normalized;
                if(lat.sqrMagnitude<.5f)lat=V.Cross(down,s.outward).normalized;
                acrossLock=lat;
                V outDir=V.Cross(lat,down).normalized;
                float taper=(.71f+.29f*Ramp(t,0,.23f))*(1-.87f*Ramp(u,.48f,1));
                float spread=Ramp(t,0,.28f);
                int count=j<Root-3?0:Nearby(p,.063f*scale);
                for(int k=0;k<Layers;k++){
                    int b=g*Layers+k,idx=2*(b*Rows+j);
                    Fibre f=fibres[b];
                    float angle=f.twist+.46f*Sin(f.phase+t*13)+.13f*Sin(t*27+s.phase);
                    float sn=Sin(angle),cs=Cos(angle);
                    V edge=lat*cs+outDir*sn;
                    float ripple=(.0017f+.0016f*k)*Sin(25*t+f.phase)+.0018f*Sin(42*t+s.phase);
                    float offset=f.bias+u*u*f.splay+ripple;
                    if(k==3)offset+=.011f*Sin(f.phase+12*t)+.0036f*Sin(33*t+s.phase);
                    float lift=f.lift+.0021f*k*Sin(17*t+f.phase)+.01f*k*Max(0,u-.57f);
                    if(k==3)lift+=.009f+.008f*Sin(t*20+f.phase);
                    V centre=p+scale*spread*(lat*offset+outDir*lift);
                    V half=edge*(scale*f.width*taper*.5f);
                    V l=centre-half,r=centre+half;
                    if(count!=0||V.Dot(p,supportN)<supportD+.068f*scale){
                        float margin=(.005f+u*u*.006f)*scale;
                        for(int pass=0;pass<2;pass++){
                            Resolve(ref l,count,margin);Resolve(ref r,count,margin);
                        }
                    }
                    positions[idx]=inv.MultiplyPoint3x4(l);positions[idx+1]=inv.MultiplyPoint3x4(r);
                    V n=inv.MultiplyVector(outDir-.77f*sn*lat).normalized;
                    V tan=inv.MultiplyVector(lat+.77f*sn*outDir).normalized;
                    normals[idx]=(n-.35f*tan).normalized;
                    normals[idx+1]=(n+.35f*tan).normalized;
                    tangents[idx]=tangents[idx+1]=new Vector4(tan.x,tan.y,tan.z,1);
                }
            }
        }
    }
    public void Simulate(float dt,bool reset){
        Fit();
        reset|=!ready || dt>.18f || (head-lastHead).sqrMagnitude>.063f*scale*scale || V.Dot(lastFront,forward)<.45f;
        lastHead=head;lastFront=forward;
        if(reset){
            points.CopyFrom(target);
            previous.CopyFrom(target);
            ready=true;
            remainder=4*Step;
        }
        remainder+=Min(dt,.06667f);
        int steps=FloorToInt(remainder/Step);
        remainder-=steps*Step;
        V gravity=Physics.gravity*(Step*Step*scale*.86f);
        var inv=transform.worldToLocalMatrix;
        var solve=new Solve{body=body,locks=locks,fibres=fibres,target=target,points=points,
            previous=previous,near=near,positions=positions,normals=normals,tangents=tangents,
            scale=scale,inv=inv,gravity=gravity,up=up,steps=steps,supportN=supportN,supportD=supportD};
        solve.Schedule(Strands,6).Complete();
        mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetTangents(tangents);
        mesh.bounds=new Bounds(inv.MultiplyPoint3x4(head),V.one*(2.35f*scale/Max(.001f,transform.lossyScale.x)));
    }
}
