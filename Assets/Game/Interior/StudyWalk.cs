using UnityEngine;

// A staged walkthrough. Only explicit review shortcuts bypass progression.
[RequireComponent(typeof(CharacterController))]
public sealed class StudyWalk : MonoBehaviour
{
    [System.Serializable] public struct Beat {
        public int room;
        public Vector3 point;
        public string label;
        public GameObject reveal,remove;
    }
    public Camera eyes;
    public Light torch;
    public Vector3[] stops;
    public float[] yaw;
    public Beat[] steps;
    public Transform[] doors;
    public Transform marker;
    public GameObject basement,firstFloor;
    static readonly string[] names={"Прихожая","Зал","Коридор","Детская","Чердак и швейная","Кухня","Ванная","Комната Веры","Подвал"};
    CharacterController body;
    float pitch, fade, pulse, doorNotice;
    bool hud=true;
    int index, destination=-1;
    const float Duration=2.1f;
    public int Chapter => index<steps.Length ? steps[index].room : 8;
    public bool Transitioning => fade>0||Descending;
    public bool Finished => index==steps.Length;

    // The hatch opens to the left. The player can only enter from the top step.
    public Transform hatch,landing;
    public GameObject stairGuard;
    public AudioClip[] footfalls;
    public AudioClip creak,slam,latch;
    AudioSource audioFX;
    const float Loft=6.74f, Lower=3.63f, EndTime=16.4f;
    float descent=-1, opening;
    Vector3 origin;
    Quaternion initialLook;
    bool AtHatch => Chapter==4 && steps[index+1].room==5;
    bool InHall => Chapter==5 && steps[index-1].room==4;
    public bool Descending => descent>=0;
    void Sound(AudioClip clip,float level){
        if(audioFX&&clip)audioFX.PlayOneShot(clip,level);
    }
    static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    void Lid(float fraction){
        hatch.localRotation=Quaternion.Euler(0,0,100*fraction);
    }
    void BeginDescent(){
        origin=transform.position;initialLook=eyes.transform.rotation;
        body.enabled=false;
        descent=0;Point();
    }
    void Descend(float dt){
        float prior=descent;
        float t=descent=Mathf.Min(EndTime,descent+dt);
        bool Cue(float at)=>prior<at&&t>=at;
        // The tenth tread is a pause to look back at the falling lid.
        float step=Mathf.Min(10,Mathf.Max(0,t-2.3f)/.42f)+6*Mathf.Clamp01((t-8.8f)/2.52f);
        float stride=Mathf.Sin(step*Mathf.PI);
        var edge=new Vector3(3,Loft,29.52f);
        var first=new Vector3(3,Loft,29.95f);
        var bottom=new Vector3(3,Lower,32.67f);
        Vector3 p=Vector3.Lerp(origin,edge,Ease(t,0,1.45f));
        if(t>=1.45f)p=Vector3.Lerp(edge,first,Ease(t,1.85f,2.3f));
        if(t>=2.3f){
            p=Vector3.Lerp(first,bottom,step/16);
            p+=new Vector3(.024f*stride,.026f*stride*stride,0);
        }
        for(int i=1;i<=16;i++){
            if(Cue(2.3f+.42f*i+(i>10?2.3f:0)))Sound(footfalls[i%footfalls.Length],.42f);
        }
        float turn=Ease(t,6.5f,7.24f)-Ease(t,7.99f,8.8f);
        float drop=Ease(t,7.28f,7.57f);
        Lid(1-drop*drop);
        if(Cue(7.57f))Sound(slam,.85f);
        float shock=Mathf.Max(0,t-7.57f);
        float shake=2.2f*Mathf.Sin(55*shock)*Mathf.Exp(-9*shock);
        if(t>=11.32f)p=Vector3.Lerp(bottom,new Vector3(3,Lower,33.46f),Ease(t,11.32f,12.3f));
        if(Cue(12.55f))Sound(latch,.6f);
        if(Cue(12.99f))Sound(creak,.33f);
        landing.localRotation=Quaternion.Euler(0,-94*(Ease(t,13,14.12f)-Ease(t,15.5f,16.38f)),0);
        if(t>=14)p=Vector3.Lerp(new Vector3(3,Lower,33.46f),stops[5],Ease(t,14,15.54f));
        float look=Mathf.Lerp(50,19,step/16)*(1-Ease(t,11,12.3f));
        var rotation=Quaternion.Euler(Mathf.Lerp(look,-43,turn)+shake,167*turn+yaw[5]*Ease(t,15,16.38f),stride*.55f);
        transform.SetPositionAndRotation(p,Quaternion.identity);
        eyes.transform.rotation=Quaternion.Slerp(initialLook,rotation,Ease(t,0,1.45f));
        if(t<EndTime)return;
        descent=-1;opening=0;index++;
        Place(5);Point();
    }
    void Start(){audioFX=gameObject.AddComponent<AudioSource>();Review(0);Capture(true);}
    void Capture(bool on){
        Cursor.lockState=on?CursorLockMode.Locked:CursorLockMode.None;
        Cursor.visible=!on;
    }
    void Place(int i){
        if(!body)body=GetComponent<CharacterController>();
        firstFloor.SetActive(i<4);
        basement.SetActive(i==8);
        body.enabled=false;
        transform.SetPositionAndRotation(stops[i]+Vector3.up*.024f,Quaternion.Euler(0,yaw[i],0));
        eyes.transform.localRotation=Quaternion.identity;pitch=0;
        body.enabled=true;
    }
    public void Review(int room){
        fade=doorNotice=0;destination=-1;
        if(audioFX)audioFX.Stop();
        descent=-1;opening=0;Lid(0);
        landing.localRotation=Quaternion.identity;
        index=System.Array.FindIndex(steps,s=>s.room==room);
        for(int j=0;j<doors.Length;j++)if(doors[j])doors[j].localRotation=Quaternion.Euler(0,j<room&&!(j==4&&room==5)?-94:0,0);
        Place(room);Point();
    }
    void Point(){
        for(int i=0;i<steps.Length;i++){
            var beat=steps[i];
            if(beat.reveal)beat.reveal.SetActive(i<index);
            if(beat.remove)beat.remove.SetActive(i>=index);
        }
        stairGuard.SetActive(AtHatch&&!Descending);
        marker.gameObject.SetActive(!Finished&&!Transitioning);
        if(!Finished)marker.position=steps[index].point;
    }
    public bool InReach(){
        if(Transitioning||Finished)return false;
        if(AtHatch)return opening>=1.6f && transform.position.z>28.45f && transform.position.z<29.96f && Mathf.Abs(transform.position.x-3)<.82f;
        Vector3 v=steps[index].point-eyes.transform.position;
        return v.sqrMagnitude<4.8f && !Physics.Linecast(eyes.transform.position,steps[index].point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    }
    public bool Use(){
        if(!InReach())return false;
        if(AtHatch){BeginDescent();return true;}
        int old=Chapter;
        bool kitchen=InHall;
        index++;
        if(!Finished && old!=Chapter && (old==3||old==7)){
            destination=Chapter;fade=Duration;
        }
        if(AtHatch)Sound(creak,.32f);
        doorNotice=kitchen||old!=Chapter && doors[old]?2.4f:0;
        Point();return true;
    }
    public void Tick(float dt){
        if(Descending){Descend(dt);return;}
        if(AtHatch){
            opening=Mathf.Min(1.6f,opening+dt);Lid(Ease(opening,0,1.6f));
        }
        for(int i=0;i<doors.Length;i++){
            if(i==4&&InHall)continue;
            var leaf=doors[i];if(!leaf||i>=Chapter)continue;
            leaf.localRotation=Quaternion.RotateTowards(leaf.localRotation,Quaternion.Euler(0,-94,0),115*dt);
        }
        doorNotice=Mathf.Max(0,doorNotice-dt);
        if(!Transitioning)return;
        fade=Mathf.Max(0,fade-dt);
        if(fade<=Duration*.5f && destination>=0){Place(destination);destination=-1;}
        if(fade==0)Point();
    }
    void Update(){
        if(Input.GetKeyDown(KeyCode.Escape))Capture(false);
        if(Input.GetMouseButtonDown(0))Capture(true);
        bool wasDescending=Descending;
        Tick(Descending&&Input.GetKeyDown(KeyCode.Space)?EndTime:Time.deltaTime);
        if(wasDescending)return;
        if(Transitioning)return;
        if(Input.GetKeyDown(KeyCode.H))hud=!hud;
        if(Input.GetKeyDown(KeyCode.F))torch.enabled=!torch.enabled;
        if(Input.GetKey(KeyCode.LeftControl))
            for(int i=0;i<9;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))Review(i);
        if(Input.GetKeyDown(KeyCode.R)||transform.position.y< -4)Review(Chapter);
        if(Cursor.lockState!=CursorLockMode.Locked)return;
        if(!Finished){
            pulse+=Time.deltaTime;
            marker.position=steps[index].point+Vector3.up*.028f*Mathf.Sin(pulse*3);
            marker.rotation=Quaternion.Euler(45,pulse*62,45);
        }
        if(Input.GetKeyDown(KeyCode.E)&&Use())return;
        transform.Rotate(0,Input.GetAxisRaw("Mouse X")*2,0);
        pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2,-84,84);
        eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
        Vector3 dir=Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")),1);
        body.Move((transform.TransformDirection(dir)*2.55f-Vector3.up*3.5f)*Mathf.Min(.05f,Time.deltaTime));
    }
    void OnGUI(){
        if(Descending){
            float h=Screen.height*.1f*(Ease(descent,0,.8f)-Ease(descent,15.6f,EndTime));
            GUI.color=Color.black;
            GUI.DrawTexture(new Rect(0,0,Screen.width,h),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,Screen.height-h,Screen.width,h),Texture2D.whiteTexture);
            GUI.color=Color.white;return;
        }
        if(Transitioning){
            float a=Mathf.Clamp01(Mathf.Min(Duration-fade,fade)*2.8f);
            GUI.color=new Color(0,0,0,a);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=new Color(1,1,1,a);
            var title=new GUIStyle(GUI.skin.label){fontSize=21,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(0,Screen.height*.5f-40,Screen.width,80),Chapter==4?"«Отвернись, Мишенька»\nВоспоминание об Ане":"За картиной\nПодвал",title);
            GUI.color=Color.white;return;
        }
        if(!hud)return;
        string hint=Finished?"Маршрут пройден":steps[index].label;
        if(doorNotice>0)hint="Дверь открыта   ·   "+names[Chapter];
        if(AtHatch&&InReach()){
            var prompt=new GUIStyle(GUI.skin.box){fontSize=21,alignment=TextAnchor.MiddleCenter};
            GUI.Box(new Rect(Screen.width*.5f-122,Screen.height*.62f,244,50),"E — спуститься",prompt);
        }
        GUI.Box(new Rect(14,14,Mathf.Min(480,Screen.width-28),60),"0"+(Chapter+1)+"   /   "+(InHall?"Прихожая второго этажа":names[Chapter])+"     ·     Макет\n"+(doorNotice==0&&InReach()?"[ E ]   ":"")+hint);
        GUI.Box(new Rect(14,Screen.height-42,Mathf.Min(480,Screen.width-28),29),"E   Действие     F   Свет     R   Заново     Ctrl + 1–9   Обзор     H   Подсказки");
    }
    void OnDisable(){if(Application.isPlaying)Capture(false);}
}
