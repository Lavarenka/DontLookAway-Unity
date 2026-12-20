using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
[DefaultExecutionOrder(350)]
public sealed class VisitorStudio:MonoBehaviour{
    public static readonly V Mark=new(.86f,0,.7f);
    public VisitorRig actor;
    public Camera cam;
    public Light key,rim;
    public GameObject door;
    public int shot;
    public float time;
    public bool paused,slow,manual;
    bool bright,inspect,hud=true;
    float orbit,zoom;
    float[] durations={6.4f,5.6f,5,5,5,5};
    static float E(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
    static float P(float t,float a,float b,float c,float d)=>E(t,a,b)*(1-E(t,c,d));
    void Start(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    void Update(){
        if(manual)return;
        int was=shot;float prior=time;
        for(int i=0;i<durations.Length;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))){shot=i;time=zoom=orbit=0;paused=false;}
        if(Input.GetKeyDown(KeyCode.R))time=zoom=orbit=0;
        if(Input.GetKeyDown(KeyCode.Space))paused=!paused;
        if(Input.GetKeyDown(KeyCode.H))hud=!hud;
        if(Input.GetKeyDown(KeyCode.D))inspect=!inspect;
        if(Input.GetKeyDown(KeyCode.L))bright=!bright;
        if(Input.GetKeyDown(KeyCode.S))slow=!slow;
        if(Input.GetMouseButton(1))orbit=Clamp(orbit+Input.GetAxisRaw("Mouse X")*2,-45,45);
        zoom=Clamp(zoom+Input.mouseScrollDelta.y*2,-21,17);
        if(!paused)time+=Time.deltaTime*(slow?.25f:1);
        else if(Input.GetKeyDown(KeyCode.RightArrow))time+=1f/30;
        else if(Input.GetKeyDown(KeyCode.LeftArrow))time=Max(0,time-1f/30);
        if(time>durations[shot])time=0;
        actor.gown.PlaybackStep(Abs(time-prior),was!=shot || (time==0 && prior>0));
        actor.hair.PlaybackStep(Abs(time-prior),was!=shot || (time==0 && prior>0));
    }
    void LateUpdate(){Evaluate();}
    public void Evaluate(){
        var r=actor;
        r.ResetPose();
        float t=time;
        r.gown.ClearSurface();
        if(shot>=3){FabricStudy(r,t);return;}
        bool peek=shot==0,portrait=shot==1;
        float lead=P(t,.25f,1.22f,5.69f,6.32f);
        float rise=P(t,1.11f,3.21f,5.17f,5.89f);
        float jerk=P(t,4.34f,4.48f,4.57f,5.1f);
        float smile=peek?P(t,2.64f,4.25f,4.36f,4.6f):portrait?P(t,1.61f,3.18f,3.51f,3.67f):0;
        float gasp=portrait?P(t,3.51f,3.73f,4.53f,5.14f):peek?jerk*.26f:0;
        float gaze=peek?P(t,1.74f,2.16f,5.17f,5.61f):portrait?P(t,.79f,1.28f,4.68f,5.32f):1;
        float riseArm=P(t,.65f,1.85f,3.35f,4.6f);
        float roll=peek?(-6*lead-16*rise+12*jerk):portrait?Sin(t*2)*4-11*smile+gasp*(8+Sin(36*t)):12*riseArm;
        float breath=Sin(t*2.47f);
        V anchor=peek?new V(-.41f+.181f*lead+.156f*rise,0,.252f):new V(0,0,.23f);
        r.transform.position=Mark+anchor;
        r.hips.position+=new V(peek?rise*.037f:0,-.029f+.0027f*breath,0);
        float lean=peek?-9*lead-10*rise-5*jerk:portrait?0:-6+12*riseArm;
        float bend=peek?12+3*jerk:portrait?7+9*gasp:16+8*riseArm;
        r.waist.rotation=Q.Euler(-bend*.5f,0,lean*.49f)*r.waist.rotation;
        r.chest.rotation=Q.Euler(-bend*.5f+.65f*breath,peek?6*rise:0,lean*.51f)*r.chest.rotation;
        if(!peek&&!portrait)r.neck.rotation=Q.AngleAxis(-54*P(t,1.91f,2.39f,4.14f,4.94f),V.up)*r.neck.rotation;
        float nod=peek?14-13*gaze:portrait?17-16*gaze-6*gasp:4;
        r.neck.rotation=Q.Euler(-nod,0,0)*r.neck.rotation;
        door.SetActive(!portrait);
        V stage=Mark+(peek?V.zero:new V(.622f,0,-.24f));
        door.transform.SetPositionAndRotation(stage-V.right*.622f,Q.Euler(0,peek?180:0,0));
        for(int i=0;i<2;i++){
            float sign=i==0?-1:1;
            var leg=r.legs[i];
            V toeDir=leg.toe.position-leg.end.position;
            leg.Place(Mark+new V((peek?-.24f:0)+.129f*sign,.081f,.27f-sign*.052f),V.back+V.right*sign*.22f);
            leg.end.rotation=Q.FromToRotation(leg.toe.position-leg.end.position,toeDir)*leg.end.rotation;
            var a=r.arms[i];
            V goal=a.a.position+new V(sign*.142f,-.427f,-.124f);
            V aim=new V(.12f*sign,-1,-.2f);
            V palm=new V(-sign,0,-.1f);
            float curl=.54f+.12f*Sin(t*2+i);
            if(peek && i==1){
                // Start wide of the shoulder seam, then clear the stile before curling around it. Draw the wrist back as the fingertips tighten.
                float contact=-.0155f-.004f*E(t,1.72f,2.2f)-.0015f*E(t,5.21f,5.44f);
                goal=Mark+new V(.098f-.251f*(1-E(lead,0,.56f)),1.185f+.072f*lead,Lerp(.258f,contact,E(lead,.47f,.92f)));
                aim=V.Slerp(new V(.035f,.13f,-1),new V(-1,.18f,-.49f),E(lead,.64f,1));
                palm=new V(-.47f,0,1);
                curl=.52f*lead;
            }else if(!peek&&!portrait){
                float drive=i==0?riseArm:P(t,1.71f,2.45f,3.14f,4.24f);
                goal=Mark+new V(sign*(.205f+.043f*drive),1.16f+.21f*drive+.092f*i,-.159f+.145f*drive*(1-drive));
                aim=new V(sign*.24f,1,-.18f);palm=V.back;curl=.1f+.88f*drive*(1-drive);
            }
            a.socket.rotation=Q.AngleAxis(sign*4*Sin(t*2+i),V.forward)*a.socket.rotation;
            a.Place(goal,new V(sign*.7f,-.68f,.56f));
            a.Fingers(aim.normalized,palm,curl,t+i,peek&&i==1);
        }
        V focus=Mark+(peek?new V(.102f,1.386f,.02f):portrait?new V(0,1.445f,.094f):new V(.072f,1.345f,-.043f));
        V camPos=Mark+(peek?new V(.32f,1.48f,-1.17f+.17f*rise):portrait?new V(.033f-.092f*t/5.6f,1.484f,-.57f+.044f*gasp):new V(1.22f-.14f*riseArm,1.43f,.27f-.255f*riseArm));
        if(inspect){
            if(peek)focus=Mark+new V(.015f,1.261f,-.06f);
            else if(portrait)focus=Mark+new V(.002f,1.42f,.04f);
            else focus=Mark+new V(.219f,1.39f,-.15f);
        }
        cam.transform.position=focus+Q.AngleAxis(orbit,V.up)*(camPos-focus);
        cam.transform.LookAt(focus);
        cam.fieldOfView=Clamp((inspect?(peek?12:portrait?20:19):(peek?34:portrait?29:43))-zoom,8,65);
        V watch=V.Lerp(r.Center+new V(-.45f,-.64f,-1.19f),cam.transform.position,E(gaze,0,.54f));
        float blink=portrait?P(t,.43f,.51f,.56f,.69f):peek?P(t,2.63f,2.71f,2.76f,2.89f):0;
        r.Expression(t,watch,gaze,smile,gasp,blink,roll);
        key.enabled=true;key.transform.localPosition=new V(portrait?-.19f:.11f,.125f,.01f);
        key.transform.LookAt(focus);
        key.spotAngle=73;key.innerSpotAngle=31;
        key.intensity=(bright?1.94f:1)*(peek?3.7f:portrait?1.81f:1.23f);
        rim.transform.position=Mark+new V(-.56f,1.85f,.64f);
        rim.intensity=portrait?3.1f:3.35f;
    }
    // A common contact frame lets us examine exactly the same gait on both surfaces.
    void FabricStudy(VisitorRig r,float t){
        bool wall=shot==4,standing=shot==5;
        door.SetActive(false);
        V normal=wall?V.forward:V.up,travel=wall?V.up:V.back;
        V plane=wall?new V(1.44f,1.88f,-3.895f):new V(.81f,.013f,.74f);
        r.gown.SetSurface(plane,normal);
        Q frame=standing?Q.identity:Q.LookRotation(normal,travel);
        V side=frame*V.right;
        float phase=2*PI*t/1.82f;
        float motion=t*.141f-.33f;
        V origin=plane+travel*motion;
        r.transform.position=standing?plane:origin;
        r.hips.rotation=frame*r.hips.rotation;
        r.hips.position=standing?plane+V.up*.858f:origin+normal*(.383f+.012f*Cos(phase*2))+side*(.023f*Sin(phase));
        float glance=P(t,2.01f,2.47f,3.42f,4.45f);
        r.waist.rotation=Q.AngleAxis(standing?3*Sin(t*2):4*Cos(phase),side)*r.waist.rotation;
        r.chest.rotation=Q.AngleAxis(standing?11*Sin(t*1.4f):6*Sin(phase),frame*V.up)*r.chest.rotation;
        if(!standing){
            r.neck.rotation=Q.AngleAxis(29,side)*r.neck.rotation;
            r.skull.rotation=Q.AngleAxis(wall?20:39,side)*r.skull.rotation;
            r.neck.rotation=Q.AngleAxis((wall?83:-61)*glance,travel)*r.neck.rotation;
        }
        for(int i=0;i<2;i++){
            var leg=r.legs[i];var arm=r.arms[i];
            float sign=i==0?-1:1;
            if(standing){
                V old=leg.toe.position-leg.end.position;
                leg.Place(plane+new V(.123f*sign,.081f,.04f*sign),V.back+V.right*sign*.15f);
                leg.end.rotation=Q.FromToRotation(leg.toe.position-leg.end.position,old)*leg.end.rotation;
                arm.Place(arm.a.position+new V(sign*.194f,-.426f,-.065f),V.back+V.right*sign);
                arm.Fingers(new V(.16f*sign,-1,-.1f).normalized,-sign*V.right,.37f,t+i,false);
                continue;
            }
            float step=phase+i*PI;
            // Opposite hand and knee lift together while the other palm stays planted.
            float handCycle=Repeat(step/(2*PI),1);
            float lift=Pow(Max(0,-Sin(step)),2);
            float stride=.064f*Cos(step);
            // Knees load the cloth first, then the ankle and toes trail along the plane.
            V knee=origin+side*(sign*.169f)+normal*(.128f+.048f*lift-.30f*stride);
            V depth=V.ProjectOnPlane(knee-leg.a.position,travel);
            float thigh=V.Distance(leg.b.position,leg.a.position);
            knee=leg.a.position+depth-travel*Sqrt(Max(.001f,thigh*thigh-depth.sqrMagnitude));
            leg.a.rotation=Q.FromToRotation(leg.b.position-leg.a.position,knee-leg.a.position)*leg.a.rotation;
            V ankle=origin+side*(sign*.151f)+normal*(.124f+.038f*lift)-travel*(.67f-stride);
            leg.b.rotation=Q.FromToRotation(leg.end.position-leg.b.position,ankle-leg.b.position)*leg.b.rotation;
            leg.end.rotation=Q.FromToRotation(leg.toe.position-leg.end.position,-normal*.091f-travel*.112f)*leg.end.rotation;
            float reach=Pow(Max(0,Sin(step)),2);
            float handAdvance=handCycle<.5f?SmoothStep(-.064f,.064f,handCycle*2):.064f-(handCycle-.5f)*.256f;
            V grip=origin+normal*(.048f+.075f*reach)+travel*(.487f+handAdvance)+side*sign*.235f;
            arm.Place(grip,side*(sign*.57f)-travel*.92f);
            arm.Fingers((travel+side*.15f*sign-normal*.15f).normalized,-normal,.12f+.3f*reach,t+i,false);
        }
        V aim=standing?plane+V.up*.847f:origin+normal*.30f+travel*(wall?.047f:0);
        V camera=standing?plane+new V(.59f+.36f*Sin(t),1.06f,-2.21f):
            aim+normal*(wall?1.74f:.34f)+side*(wall?-.99f:1.41f)+travel*(wall?.045f:1.07f);
        if(inspect){
            aim=standing?plane+V.up*.69f:origin+normal*.253f-travel*.27f;
            camera=aim+(camera-aim).normalized*1.06f;
        }
        cam.transform.position=aim+Q.AngleAxis(orbit,V.up)*(camera-aim);
        cam.transform.LookAt(aim);
        cam.fieldOfView=Clamp((standing?46:wall?48:43)-zoom,12,70);
        r.Expression(t,cam.transform.position,.89f,.34f*glance,0,0,-9+6*glance);
        key.enabled=true;key.transform.localPosition=new V(-.18f,.19f,.01f);
        key.transform.LookAt(aim);key.spotAngle=79;key.innerSpotAngle=45;
        key.intensity=(bright?2.1f:1)*(inspect?1.35f:standing?8.3f:wall?6.4f:3.75f);
        rim.transform.position=wall?aim+side*.56f+normal*.63f+travel*.68f:aim-side*.91f+normal*.62f+travel*.19f;
        rim.intensity=wall?2.15f:4.2f;
    }
    void OnGUI(){
        if(!hud||manual)return;
        GUI.Box(new Rect(10,Screen.height-44,Min(Screen.width-20,1040),32),"1 Дверь   2 Лицо   3 Опора   4 Пол   5 Стена   6 Платье    |    Пробел Пауза   S ×0.25   R Повтор   D Детали   L Свет   ПКМ Обзор   H Скрыть");
    }
}
