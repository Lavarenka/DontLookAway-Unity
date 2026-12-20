using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

public sealed class VisitorRig : MonoBehaviour
{
    public SkinnedMeshRenderer face,lashes;
    public VisitorHair hair;
    public VisitorGown gown;
    public Transform skull,neck,waist,chest,hips,jaw,top,front;
    public Transform[] eyes;
    public Limb[] arms,legs;
    [System.Serializable]
    public class Limb{
        public Transform socket,a,b,end,upperRoll,lowerRoll;
        public Transform[] digits;
        public Transform toe;
        public void Place(V target,V pole){
            V ray=target-a.position;
            float u=(b.position-a.position).magnitude, l=(end.position-b.position).magnitude;
            float d=Clamp(ray.magnitude,Abs(u-l)+.0002f,u+l-.0002f);
            float h=(d*d+u*u-l*l)/(2*d);
            V bend=V.ProjectOnPlane(pole,ray).normalized;
            Turn(a,b,ray.normalized*h+bend*Sqrt(Max(0,u*u-h*h)));
            Turn(b,end,target-b.position);
        }
        static void Turn(Transform p,Transform q,V dir){
            p.rotation=Q.FromToRotation(q.position-p.position,dir)*p.rotation;
        }
        // Digit arrays: thumb, index, middle, ring, little. Three joints each.
        public void Fingers(V dir,V palm,float grip,float time,bool gripEdge){
            V finger=digits[6].position-end.position;
            V across=digits[3].position-digits[12].position;
            V inward=V.Cross(finger,across).normalized;
            if(V.Dot(inward,digits[0].position-end.position)<0)inward=-inward;
            Q rot=Q.LookRotation(dir,palm)*Q.Inverse(Q.LookRotation(finger,inward));
            V axis=(end.position-b.position).normalized;
            V proj=V.ProjectOnPlane(rot*across,axis),old=V.ProjectOnPlane(across,axis);
            float twist=Clamp(V.SignedAngle(old,proj,axis),-95,95);
            lowerRoll.rotation=Q.AngleAxis(twist*.6f,axis)*lowerRoll.rotation;
            upperRoll.rotation=Q.AngleAxis(twist*.16f,b.position-a.position)*upperRoll.rotation;
            end.rotation=rot*end.rotation;
            V curl=V.Cross(dir,palm).normalized;
            for(int f=0;f<5;f++){
                float bend=grip*(.73f+.073f*f)+.053f*Sin(time*3+f*1.72f);
                if(gripEdge){
                    // Settle from index to pinky. Only the fingertips tighten at the cue.
                    float catchUp=SmoothStep(0,1,InverseLerp(1.63f+f*.065f,1.92f+f*.065f,time));
                    float tense=SmoothStep(0,1,InverseLerp(5.21f,5.44f,time));
                    bend=grip*(.3f+.39f*catchUp+.075f*(f-2)+.17f*tense)+.019f*Sin(time*4-f);
                    if(f==0)bend*=.52f;
                }
                for(int j=0;j<3;j++){
                    Transform joint=digits[f*3+j];
                    float angle=(f==0?13:j==1?41:j==2?19:17)*bend;
                    joint.rotation=Q.AngleAxis(angle,curl)*joint.rotation;
                }
            }
        }
    }
    Transform[] bones;
    Q[] initial;
    V offset;
    Dictionary<string,int> index=new(),lashIndex=new();
    public V Up=>(top.position-skull.position).normalized;
    public V Forward=>(front.position-skull.position).normalized;
    public V Center=>(eyes[0].position+eyes[1].position)*.5f;
    void Awake(){Initialize();}
    public void Initialize(){
        bones=hips.GetComponentsInChildren<Transform>();
        initial=bones.Select(t=>t.localRotation).ToArray();
        offset=hips.localPosition;
        void Cache(Mesh m,Dictionary<string,int> list){
            for(int i=0;i<m.blendShapeCount;i++)list[m.GetBlendShapeName(i)]=i;
        }
        Cache(face.sharedMesh,index);Cache(lashes.sharedMesh,lashIndex);
    }
    public void ResetPose(){
        for(int i=0;i<bones.Length;i++)bones[i].localRotation=initial[i];
        hips.localPosition=offset;
    }
    void Shape(string name,float value){
        float w=100*Clamp01(value);
        face.SetBlendShapeWeight(index[name],w);
        if(lashIndex.TryGetValue(name,out int l))lashes.SetBlendShapeWeight(l,w);
    }
    public void Expression(float t,V target,float focus,float grin,float fright,float shut,float tilt){
        V aim=(target-Center).normalized;
        V f=Forward,up=Up;
        var track=Q.RotateTowards(Q.identity,Q.FromToRotation(f,aim),36);
        Q turn=Q.AngleAxis(tilt,f)*Q.Slerp(Q.identity,track,focus*.93f);
        neck.rotation=Q.Slerp(Q.identity,turn,.34f)*neck.rotation;
        skull.rotation=Q.Slerp(Q.identity,turn,.66f)*skull.rotation;
        V axis=V.Cross(Up,Forward);
        float shiver=Sin(38*t)*fright;
        jaw.rotation=Q.AngleAxis(.88f+.38f*Sin(t*2)+grin*3+fright*24+shiver*.8f,axis)*jaw.rotation;
        Shape("Hollow",.12f+.17f*focus+.29f*fright);
        Shape("Snarl",.16f*grin+.68f*fright);
        float dart=(Floor(t*2.14f)%4==0?.94f:0)*(1-fright);
        for(int i=0;i<2;i++){
            bool left=i==0;
            Transform e=eyes[i];
            V dir=(target-e.position).normalized;
            Q look=Q.RotateTowards(Q.identity,Q.FromToRotation(Forward,dir),27);
            e.rotation=Q.AngleAxis(dart,Up)*look*e.rotation;
            float side=left?1:.41f;
            void Set(string id,float n)=>Shape(id+(left?"L":"R"),n);
            Set("Close",shut);
            Set("Wide",(1-shut)*(.32f*focus+.67f*fright)*(left?.84f:1));
            Set("Squint",(1-shut)*grin*side*.62f);
            Set("LowerLid",(1-shut)*(.11f+.33f*grin));
            Set("BrowDown",grin*.46f+fright*.53f);
            Set("BrowUp",(.12f+.11f*Sin(t*1.6f))*side+.33f*fright);
            Set("InnerUp",.27f*(1-focus)+.12f*fright);
            Set("Smile",grin*side);
            Set("Dimple",.76f*grin*side);
            Set("Sneer",.4f*grin*side+.6f*fright);
            Set("Cheek",grin*.65f*side);
            Set("Frown",(1-focus)*.34f);
            Set("Stretch",.58f*fright);
            Set("UpperLip",fright*.74f+grin*.42f*side);
            Set("LowerLip",fright*(.66f+shiver*.13f)+grin*.09f);
        }
    }
}
