using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

[DefaultExecutionOrder(300)]
public sealed class WraithMotion : MonoBehaviour
{
    public Transform head,neck,jaw,crown,brow,chest;
    public Transform[] eyes,arms,forearms,hands,fingers;
    public SkinnedMeshRenderer face,lashes,dress;
    public Transform[] knees;
    int swayLeft,swayRight;
    float sweep,velocity;
    public Animator rig;
    public Camera viewer;
    float clock,shock=-30;
    bool paused;
    public bool Paused=>paused;
    Q jawBind;
    Q[] eyeBind;
    int blink,glare,snarl,lashBlink,lashGlare;
    public void Bind(){
        rig.keepAnimatorStateOnDisable=true;
        jawBind=jaw.localRotation;
        eyeBind=new[]{eyes[0].localRotation,eyes[1].localRotation};
        swayLeft=dress.sharedMesh.GetBlendShapeIndex("SweepLeft");
        swayRight=dress.sharedMesh.GetBlendShapeIndex("SweepRight");
        blink=face.sharedMesh.GetBlendShapeIndex("Blink");
        glare=face.sharedMesh.GetBlendShapeIndex("Hollow");
        snarl=face.sharedMesh.GetBlendShapeIndex("Snarl");
        lashBlink= lashes.sharedMesh.GetBlendShapeIndex("Blink");
        lashGlare= lashes.sharedMesh.GetBlendShapeIndex("Hollow");
        if(blink<0 || glare<0 || snarl<0 || lashBlink<0 || lashGlare<0)Debug.LogError("Missing face channels");
    }
    void Start(){Bind();if(!viewer)viewer=Camera.main;}
    void Update(){
        if(Input.GetKeyDown(KeyCode.R)){
            clock=sweep=velocity=0;shock=-30;paused=false;rig.enabled=true;rig.speed=1;rig.Play(0,0,0);
        }
        if(Input.GetKeyDown(KeyCode.Space)){
            paused=!paused;rig.enabled=!paused;
        }
        if(Input.GetKeyDown(KeyCode.J)){paused=false;rig.enabled=true;shock=clock;}
        if(!paused)clock+=Time.deltaTime;
    }
    void LateUpdate(){
        if(paused)return;
        Pose(clock,clock-shock);
        float step=V.Dot(transform.forward,knees[0].position-knees[1].position);
        float lean=V.Dot(chest.position-rig.transform.position,transform.right);
        float target=Clamp(step*4.4f+lean*.67f+.085f*Sin(clock*2.7f),-1,1);
        sweep=SmoothDamp(sweep,target,ref velocity,.18f);
        dress.SetBlendShapeWeight(swayLeft,100*Max(sweep,0));
        dress.SetBlendShapeWeight(swayRight,100*Max(-sweep,0));
    }
    static float Ramp(float v,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,v));
    static float Pulse(float t,float a,float b,float c,float d)=>Ramp(t,a,b)*(1-Ramp(t,c,d));
    public void Pose(float t,float cue=50){
        float scream=Max(Pulse(t,8.53f,8.83f,9.58f,10.32f),Pulse(cue,0,.26f,1,1.6f));
        float look=.19f+.68f*Ramp(t,1.65f,3.25f)+.12f*Sin(.7f*t);
        float jolt=Pulse(t,4.14f,4.25f,4.43f,5.64f);
        float twitch=jolt*Sin(29*t)*2+scream*Sin(t*41)*1.6f;
        float breath=Sin(t*2.05f)*.69f;
        V up=(crown.position-head.position).normalized;
        V front=(brow.position-head.position).normalized;
        V right=V.Cross(up,front).normalized;
        V aim=viewer?(viewer.transform.position-head.position).normalized:transform.forward;
        float yaw=Clamp(Atan2(V.Dot(right,aim),V.Dot(front,aim))*Rad2Deg,-36,36);
        float pitch=Clamp(-Asin(Clamp(V.Dot(aim,up),-1,1))*Rad2Deg,-35,35);
        Q turn=Q.AngleAxis(yaw*look*.74f+twitch,up)*Q.AngleAxis(pitch*look*.86f-5*scream+breath,right)
            *Q.AngleAxis(-14*jolt+Sin(t*1.19f)*3.1f,front);
        float lift=Clamp01(.28f*look+.62f*scream);
        Q align=Q.LookRotation(aim,V.up)*Q.Inverse(Q.LookRotation(front,up));
        turn=Q.Slerp(turn,Q.RotateTowards(Q.identity,align,52),lift);
        neck.rotation=Q.Slerp(Q.identity,turn,.26f)*neck.rotation;
        head.rotation=Q.Slerp(Q.identity,turn,.74f)*head.rotation;
        up=(crown.position-head.position).normalized;
        front=(brow.position-head.position).normalized;
        right=V.Cross(up,front).normalized;
        jaw.localRotation=jawBind;
        jaw.rotation=Q.AngleAxis(1.2f+breath+2*Ramp(t,5,7.8f)+scream*(27+Sin(t*34)*1.2f),right)*jaw.rotation;
        for(int i=0;i<2;i++){
            var eye=eyes[i];eye.localRotation=eyeBind[i];
            if(viewer){
                V focus=(viewer.transform.position-eye.position).normalized;
                Q q=Q.RotateTowards(Q.identity,Q.FromToRotation(front,focus),24);
                eye.rotation=Q.AngleAxis(2*Sin(Floor(t*2.5f)*8)* (1-scream),up)*q*eye.rotation;
            }
        }
        float shut=Max(Pulse(t,1.38f,1.45f,1.48f,1.56f),Pulse(t,5.76f,5.88f,5.97f,6.09f))*(1-scream);
        float horror=Clamp01(.12f+.48f*Ramp(t,2.4f,5.5f)+.45f*scream)*(1-shut);
        face.SetBlendShapeWeight(blink,100*shut);lashes.SetBlendShapeWeight(lashBlink,100*shut);
        face.SetBlendShapeWeight(glare,100*horror);lashes.SetBlendShapeWeight(lashGlare,100*horror);
        face.SetBlendShapeWeight(snarl,86*scream+13*jolt);
        for(int i=0;i<2;i++){
            float sign=i==0?-1:1;
            float reach=Max(Pulse(t,7.2f+i*.27f,8.96f,9.48f,10.47f),scream*.91f);
            arms[i].rotation=Q.AngleAxis(breath,transform.right)*Q.AngleAxis(sign*10,transform.forward)*arms[i].rotation;
            V shoulderToElbow=forearms[i].position-arms[i].position;
            V raised=transform.forward*.84f-V.up*(.47f+.12f*i)+transform.right*sign*.36f;
            arms[i].rotation=Q.Slerp(Q.identity,Q.FromToRotation(shoulderToElbow,raised),reach)*arms[i].rotation;
            V wrist=hands[i].position-forearms[i].position;
            V grab=transform.forward*.87f+V.up*(.6f+.09f*i)-transform.right*sign*.32f;
            forearms[i].rotation=Q.Slerp(Q.identity,Q.FromToRotation(wrist,grab),reach)*forearms[i].rotation;
            hands[i].rotation=Q.AngleAxis(sign*(reach*19f+3*Sin(t*3.1f)+twitch),transform.forward)*hands[i].rotation;
        }
        for(int i=0;i<fingers.Length;i++){
            var f=fingers[i];float side=i<fingers.Length/2?1:-1;
            f.rotation=Q.AngleAxis(side*(2+3*Sin(t*3.6f+i*1.24f)+12*scream+4*jolt),transform.forward)*f.rotation;
        }
    }
}
