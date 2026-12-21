using UnityEngine;

// Navigation for the isolated layout review only. No dependencies on ArrivalWalk.
[RequireComponent(typeof(CharacterController))]
public sealed class StudyWalk : MonoBehaviour
{
    public Camera eyes;
    public Light torch;
    public Vector3[] stops;
    public float[] yaw;
    CharacterController body;
    float pitch;
    bool hud=true;
    int last;
    readonly string[] names={"Прихожая","Зал с телевизором","Коридор с портретами","Детская","Чердак и швейная","Кухня","Ванная","Подвал"};
    void Start(){body=GetComponent<CharacterController>();Jump(0);Capture(true);}
    void Capture(bool on){
        Cursor.lockState=on?CursorLockMode.Locked:CursorLockMode.None;
        Cursor.visible=!on;
    }
    public void Jump(int i){
        if(!body)body=GetComponent<CharacterController>();
        body.enabled=false;
        transform.SetPositionAndRotation(stops[i]+Vector3.up*.025f,Quaternion.Euler(0,yaw[i],0));
        eyes.transform.localRotation=Quaternion.identity;pitch=0;
        body.enabled=true;last=i;
    }
    int Zone(){
        var p=transform.position;
        if(p.y<-.38f)return 7;
        if(p.y>5.7f)return 4;
        if(p.x<-.6f && p.z>6.82f)return p.y>2.7f?4:5;
        if(p.y>2.18f)return p.x<-.6f?3:2;
        return p.x<-.6f?1:p.x>3.32f&&p.z<7.45f?6:0;
    }
    void Update(){
        if(Input.GetKeyDown(KeyCode.Escape))Capture(false);
        if(Input.GetMouseButtonDown(0))Capture(true);
        if(Input.GetKeyDown(KeyCode.H))hud=!hud;
        if(Input.GetKeyDown(KeyCode.F))torch.enabled=!torch.enabled;
        for(int i=0;i<8;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))Jump(i);
        if(Input.GetKeyDown(KeyCode.R)||transform.position.y< -4)Jump(last);
        if(Cursor.lockState!=CursorLockMode.Locked)return;
        transform.Rotate(0,Input.GetAxisRaw("Mouse X")*2,0);
        pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2,-84,84);
        eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
        Vector3 dir=Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")),1);
        body.Move((transform.TransformDirection(dir)*2.35f-Vector3.up*3.5f)*Mathf.Min(.05f,Time.deltaTime));
    }
    void OnGUI(){
        if(!hud)return;
        int i=Zone();
        GUI.Box(new Rect(14,14,Mathf.Min(470,Screen.width-28),56),"ПЛАНИРОВКА    /    0"+(i+1)+"    "+names[i]+"\n"+
            (i==3?"5   После пряток и воспоминания → чердак":"1–8   Локации      F   Свет      R   Вернуться      H   Скрыть"));
    }
    void OnDisable(){if(Application.isPlaying)Capture(false);}
}
