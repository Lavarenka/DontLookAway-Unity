using UnityEngine;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Collections.LowLevel.Unsafe;
using V=UnityEngine.Vector3;
using M=UnityEngine.Matrix4x4;
using static UnityEngine.Mathf;

// The bodice follows the original skin. Below the waist a smaller closed cloth
// grid drives the fine render grid. All motion and contact distances are in metres.
[DefaultExecutionOrder(520)]
public sealed class VisitorGown : MonoBehaviour
{
    public const int Columns=160,Height=148;
    const int W=Columns+1,N=W*(Height+1),Width=80,Rows=32,Pin=Rows*3;
    const float Step=1f/90;
    public VisitorRig owner;
    public SkinnedMeshRenderer source;
    public Mesh pattern;
    Mesh mesh;GameObject surface;
    Transform[] bones;
    Matrix4x4[] bind;
    bool ready,wasEnabled;
    V lastHip,lastAxis;
    float clock,playback=-1;
    NativeArray<M> skin;
    NativeArray<BoneWeight> weights;
    NativeArray<V> rest,shaping,basis,current,prior,output,normals;
    NativeArray<Vector4> tangents;
    NativeArray<Barrier> barriers;
    float winding;
    // The optional surface faces the character. The normal is in world space.
    V floorNormal;float floorHeight;
    public void SetSurface(V point,V normal){
        floorNormal=normal.normalized;
        floorHeight=V.Dot(point,floorNormal);
    }
    public void ClearSurface(){floorNormal=V.zero;floorHeight=0;}
    public void PlaybackStep(float dt,bool cut){
        playback=dt;
        if(cut)ready=false;
    }
    void OnEnable(){
        if(!Application.isPlaying||!owner||!pattern||!source)return;
        bones=source.bones;bind=pattern.bindposes;
        skin=new NativeArray<M>(bones.Length,Allocator.Persistent);
        weights=new NativeArray<BoneWeight>(pattern.boneWeights,Allocator.Persistent);
        rest=new NativeArray<V>(pattern.vertices,Allocator.Persistent);
        shaping=new NativeArray<V>(N,Allocator.Persistent);
        basis=new NativeArray<V>(N,Allocator.Persistent);
        current=new NativeArray<V>(Width*(Rows+1),Allocator.Persistent);
        prior=new NativeArray<V>(current.Length,Allocator.Persistent);
        output=new NativeArray<V>(N,Allocator.Persistent);
        normals=new NativeArray<V>(N,Allocator.Persistent);
        tangents=new NativeArray<Vector4>(N,Allocator.Persistent);
        barriers=new NativeArray<Barrier>(12,Allocator.Persistent);
        // Normal displacement and the uneven hem are independent of pose.
        for(int j=0;j<=Height;j++)for(int i=0;i<=Columns;i++){
            float a=2*PI*i/Columns,v=j/(float)Height;
            float below=SmoothStep(0,1,Clamp01((.77f-v)*6));
            float crease=.0028f*Sin(29*a+3*Sin(9*v+3*a))+.0023f*Sin(37*a+13*v+Sin(16*v));
            float pinch=Exp(-Pow((v-.744f)*20,2));
            float dart=.0034f*Sin(48*a+3*v)*pinch+.0024f*Sin(188*v+3*Sin(a*2))*pinch;
            float tear=Pow(Max(0,Cos(21*a+1.3f*Sin(5*a))),9)*(.57f+.43f*Cos(8*a));
            float edge=Exp(-v*33)*(.045f*tear+.009f*Sin(49*a)+.008f*Cos(19*a));
            float seam=.0019f*Exp(-Pow(100*(v-.762f),2))+.0016f*Exp(-Pow(90*(v-.741f),2));
            float shoulders=Exp(-Pow((v-.957f)*24,2))*Pow(Abs(Sin(a)),3);
            float back=Exp(-Pow((v-.961f)*28,2))*Max(0,-Cos(a));
            shaping[j*W+i]=new V(crease*below+dart+seam+.014f*shoulders+.011f*back,
                edge-.016f*shoulders-.011f*back,Sin(5*a+13*v)+.6f*Cos(9*a-17*v));
        }
        var indices=pattern.triangles;
        winding=indices[1]==1?1:-1;
        surface=new GameObject("Linen | simulated");
        surface.transform.SetParent(transform,false);
        surface.layer=source.gameObject.layer;
        mesh=new Mesh{name="Wraith II | nightdress"};
        mesh.MarkDynamic();mesh.SetVertices(output);mesh.uv=pattern.uv;mesh.triangles=indices;
        surface.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=surface.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=source.sharedMaterial;
        renderer.shadowCastingMode=source.shadowCastingMode;
        renderer.renderingLayerMask=source.renderingLayerMask;
        wasEnabled=source.enabled;source.enabled=false;
        Simulate(0,true);
    }
    void OnDisable(){
        if(!skin.IsCreated)return;
        skin.Dispose();rest.Dispose();weights.Dispose();shaping.Dispose();basis.Dispose();
        current.Dispose();prior.Dispose();output.Dispose();normals.Dispose();tangents.Dispose();barriers.Dispose();
        if(source)source.enabled=wasEnabled;
        if(surface)Destroy(surface);
        if(mesh)Destroy(mesh);
        ready=false;
    }
    void LateUpdate(){
        if(!mesh||Time.timeScale<=0)return;
        float dt=playback<0?Time.deltaTime:playback;
        playback=-1;
        if(dt>0||!ready)Simulate(dt,false);
    }

    struct Barrier{
        public V a,d,low,high;
        public float inv,r;
        public Barrier(V p,V q,float radius){
            a=p;d=q-p;inv=1/Max(1e-9f,d.sqrMagnitude);r=radius;
            low=V.Min(a,q)-V.one*radius;high=V.Max(a,q)+V.one*radius;
        }
        public void Push(ref V p,V fallback,float margin){
            if(p.x<low.x-margin||p.x>high.x+margin||p.y<low.y-margin||p.y>high.y+margin||
                p.z<low.z-margin||p.z>high.z+margin)return;
            V delta=p-a;
            delta-=d*Clamp01(V.Dot(d,delta)*inv);
            float l=delta.sqrMagnitude,rs=r+margin;
            if(l>=rs*rs)return;
            p+=l<1e-11f?fallback*rs:delta*(rs/Sqrt(l)-1);
        }
    }
    public void Simulate(float dt,bool reset){
        if(!mesh)return;
        V hip=owner.hips.position;
        V right=(owner.legs[1].a.position-owner.legs[0].a.position).normalized;
        V down=V.ProjectOnPlane(hip-owner.waist.position,right).normalized;
        V front=V.Cross(right,down).normalized;
        float scale=V.Distance(owner.top.position,owner.skull.position)/.192f;
        for(int i=0;i<bones.Length;i++)skin[i]=bones[i].localToWorldMatrix*bind[i];
        for(int i=0;i<2;i++){
            var leg=owner.legs[i];var arm=owner.arms[i];int j=i*6;
            V a=leg.a.position,b=leg.b.position,c=leg.end.position;
            V mid=V.Lerp(a,b,.60f);
            barriers[j]=new Barrier(a,mid,.094f*scale);
            barriers[j+1]=new Barrier(mid,b,.073f*scale);
            barriers[j+2]=new Barrier(b,c,.063f*scale);
            barriers[j+3]=new Barrier(c,leg.toe.position,.05f*scale);
            barriers[j+4]=new Barrier(arm.b.position,arm.end.position,.061f*scale);
            barriers[j+5]=new Barrier(arm.end.position,arm.digits[8].position,.042f*scale);
        }
        reset|=!ready||dt>.2f||V.Dot(lastAxis,down)<.5f||(hip-lastHip).sqrMagnitude>.0625f*scale*scale;
        lastHip=hip;lastAxis=down;ready=true;
        clock=(reset?4*Step:clock)+Min(dt,.067f);
        int count=FloorToInt(clock/Step);
        clock-=count*Step;
        V knees=(owner.legs[0].b.position+owner.legs[1].b.position)*.5f;
        V plane=floorNormal;float limit=floorHeight;
        // Other scenes can supply a contact plane explicitly, or let bent poses
        // pick up the collider in front of the pelvis. Ignore trigger volumes.
        if(plane.sqrMagnitude<.5f && V.Dot(knees-hip,front)>.14f*scale &&
            Physics.Raycast(hip,front,out RaycastHit hit,.62f*scale,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && V.Dot(front,hit.normal)<-.75f){
            plane=hit.normal;limit=V.Dot(hit.point,plane);
        }
        if(owner.hair)owner.hair.SetSupport(plane*limit,plane);
        var job=new Drape{
            skin=skin,weights=weights,rest=rest,shaping=shaping,basis=basis,barriers=barriers,
            current=current,prior=prior,output=output,normals=normals,tangents=tangents,
            hip=hip,right=right,down=down,front=front,scale=scale,gravity=Physics.gravity*Step*Step*scale,
            surfaceN=plane,height=limit,steps=count,reset=reset,inv=transform.worldToLocalMatrix,
            bend=Clamp01((V.Dot(knees-hip,front)/scale-.045f)/.225f),winding=winding
        };
        // One writer per row, with a barrier before bending and normal generation.
        job.phase=0;
        JobHandle handle=job.Schedule(Height+1,8);
        job.phase=1;handle=job.Schedule(1,1,handle);
        job.phase=2;handle=job.Schedule(Height+1,6,handle);
        job.phase=3;job.Schedule(Height+1,8,handle).Complete();
        mesh.SetVertices(output);mesh.SetNormals(normals);mesh.SetTangents(tangents);
        mesh.bounds=new Bounds(transform.InverseTransformPoint(hip),V.one*2.7f*scale/Max(.001f,transform.lossyScale.x));
    }
    [BurstCompile(CompileSynchronously=true)]
    struct Drape:IJobParallelFor{
        public int phase;
        [ReadOnly] public NativeArray<M> skin;
        [ReadOnly] public NativeArray<BoneWeight> weights;
        [ReadOnly] public NativeArray<Barrier> barriers;
        [ReadOnly] public NativeArray<V> rest,shaping;
        [NativeDisableParallelForRestriction] public NativeArray<V> current,prior,basis,output,normals;
        [NativeDisableParallelForRestriction] public NativeArray<Vector4> tangents;
        public V hip,right,down,front,gravity,surfaceN;
        public float scale,bend,height,winding;
        public int steps;
        public bool reset;
        public M inv;
        static int Vertex(int i,int j)=>j*3*W+i*2;
        static float Ease(float t){t=Clamp01(t);return t*t*(3-2*t);}
        void Target(int j){
            for(int i=0;i<Columns;i++){
                int k=j*W+i;
                var w=weights[k];V v=rest[k];
                V p=skin[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+skin[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1;
                V local=p-hip;
                float ax=V.Dot(local,down)/scale;
                V radial=local-down*(ax*scale);
                V outward=radial.normalized;
                p+=scale*(outward*shaping[k].x-down*shaping[k].y);
                // A bent thigh shortens the distance to the knee. Gather spare
                // fabric above it, allowing the back of the dress to follow the calves.
                if(j<Pin){
                    float pull=bend*Ease((ax+.045f)/.42f);
                    float facing=V.Dot(outward,front);
                    float flow=shaping[k].z;
                    float fold=.008f*Sin(46*ax+facing*4+flow*2)+.004f*Sin(93*ax+V.Dot(outward,right)*4+flow);
                    p+=scale*pull*(front*(.185f-.101f*facing)+outward*fold-down*(.024f+.03f*facing));
                }
                basis[k]=p;
            }
        }
        void Contact(ref V p,V goal,float pad){
            V dir=V.ProjectOnPlane(goal-hip,down).normalized;
            for(int pass=0;pass<2;pass++){
                for(int b=0;b<barriers.Length;b++)barriers[b].Push(ref p,dir,pad);
                float floor=height+pad-V.Dot(p,surfaceN);
                if(floor>0)p+=surfaceN*floor;
            }
        }
        // Distance constraints use the tailored rest distances instead of a flat sheet.
        void Link(int a,int b,int ia,int ib,bool pinned){
            V d=current[b]-current[a];
            float len=Max(.000001f,d.magnitude);
            float wish=(basis[ib]-basis[ia]).magnitude;
            float f=(len-wish)/len*(len>wish?.78f:.38f);
            V delta=d*f;
            current[a]+=delta*(pinned?1:.5f);
            if(!pinned)current[b]-=delta*.5f;
        }
        void Integrate(){
            if(reset){
                for(int j=0;j<=Rows;j++)for(int i=0;i<Width;i++){
                    int a=j*Width+i;
                    V start=basis[Vertex(i,j)];
                    Contact(ref start,start,scale*.005f);
                    current[a]=prior[a]=start;
                }
            }
            for(int i=0;i<Width;i++)current[Rows*Width+i]=basis[Vertex(i,Rows)];
            for(int step=0;step<steps;step++){
                for(int j=0;j<Rows;j++){
                    float free=Ease(1-j/(float)Rows);
                    for(int i=0;i<Width;i++){
                        int k=j*Width+i;
                        V p=current[k],goal=basis[Vertex(i,j)];
                        V speed=V.ClampMagnitude((p-prior[k])*(.86f+.076f*free),.018f*scale);
                        prior[k]=p;
                        V offset=V.ClampMagnitude(p-goal,.084f*scale*free);
                        current[k]=goal+offset*(.78f+.198f*free)+free*(speed+gravity*.83f);
                    }
                }
                for(int pass=0;pass<4;pass++){
                    for(int j=Rows-1;j>=0;j--)for(int c=0;c<Width;c++){
                        int i=(pass%2==0)?c:Width-1-c;
                        int k=j*Width+i,idx=Vertex(i,j),r=(i+1)%Width;
                        Link(k,k+Width,idx,idx+W*3,j==Rows-1);
                        Link(k,j*Width+r,idx,Vertex(r,j),false);
                        if((pass&1)==1)Link(k,(j+1)*Width+r,idx,Vertex(r,j+1),j==Rows-1);
                        if(pass==1||pass==3){
                            V before=current[k],p=before;
                            Contact(ref p,basis[idx],.006f*scale);
                            prior[k]+=(p-before)*.77f;
                            current[k]=p;
                        }
                    }
                }
            }
        }
        V Shift(int i,int j)=>current[j*Width+i]-basis[Vertex(i,j)];
        public void Execute(int j){
            if(phase==0){Target(j);return;}
            if(phase==1){Integrate();return;}
            if(phase==2){
                for(int i=0;i<Columns;i++){
                    int k=j*W+i;
                    V p=basis[k];
                    if(j<Pin){
                        int a=i/2,b=(a+1)%Width,c=j/3;
                        float u=(i&1)*.5f,v=(j%3)/3f;
                        p+=V.Lerp(V.Lerp(Shift(a,c),Shift(b,c),u),V.Lerp(Shift(a,c+1),Shift(b,c+1),u),v);
                        Contact(ref p,basis[k],.0045f*scale);
                    }
                    output[k]=inv.MultiplyPoint3x4(p);
                }
                output[j*W+Columns]=output[j*W];
            }else{
                for(int i=0;i<Columns;i++){
                    int k=j*W+i;
                    V u=(output[k+1]-output[j*W+(i+Columns-1)%Columns]).normalized;
                    V v=output[Min(Height,j+1)*W+i]-output[Max(0,j-1)*W+i];
                    normals[k]=V.Cross(u,v).normalized*winding;
                    tangents[k]=new Vector4(u.x,u.y,u.z,winding);
                }
                normals[j*W+Columns]=normals[j*W];
                tangents[j*W+Columns]=tangents[j*W];
            }
        }
    }
}
