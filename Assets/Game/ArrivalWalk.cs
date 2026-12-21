using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public sealed class ArrivalWalk : MonoBehaviour
{
    public Camera eyes;
    public Light torch;
    CharacterController body;
    float pitch;
    public Transform car, door, gate, bolt;
    public BoxCollider barrier;
    public Light[] headlights;
    public AudioClip drive, open, shut, hinge, latch, gateShut, wind;
    public AudioClip[] steps;
    AudioSource motor, air, gateNoise;
    float stride;
    int nextStep;
    AudioSource sound;
    float elapsed;
    bool playing=true;
    Vector3 seat = new Vector3(.94f,1.32f,-15.24f);
    Vector3 inside = new Vector3(1.4f,1.62f,-7.48f);
    static float Ease(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    void Start()
    {
        body = GetComponent<CharacterController>();
        sound=gameObject.AddComponent<AudioSource>();
        body.enabled=false;
        barrier.enabled=false;
        foreach(var l in headlights) l.enabled=true;
        motor=gameObject.AddComponent<AudioSource>(); motor.clip=drive; motor.loop=true; motor.Play();
        air=gameObject.AddComponent<AudioSource>(); air.clip=wind; air.loop=true; air.Play();
        gateNoise=gameObject.AddComponent<AudioSource>();gateNoise.clip=hinge;
        Shot(0);
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Shot(float t)
    {
        float travel = Mathf.Max(0,1-t/7f);
        float z = -52*travel*travel;
        car.position = new Vector3(1.4f,0,-15.24f+z);
        door.localRotation = Quaternion.Euler(0,69*(Ease(t,7.1f,7.95f)-Ease(t,9.72f,10.26f)),0);
        gate.localRotation = Quaternion.Euler(0,-93*(Ease(t,13.7f,15)-Ease(t,18.4f,19.7f)),0);
        bolt.localPosition=new Vector3(1.74f+.29f*Ease(t,19.9f,20.23f),1.06f,.1f);
        Vector3 p = seat+Vector3.forward*z;
        p=Vector3.Lerp(p,new Vector3(-.13f,1.47f,-15.2f),Ease(t,8,9));
        p=Vector3.Lerp(p,new Vector3(-.31f,1.64f,-14.84f),Ease(t,9,9.55f));
        p=Vector3.Lerp(p,new Vector3(-.28f,1.62f,-12.54f),Ease(t,10.35f,11.85f));
        p=Vector3.Lerp(p,new Vector3(1.4f,1.62f,-10.26f),Ease(t,11.85f,13.7f));
        p=Vector3.Lerp(p,inside,Ease(t,14.95f,17.23f));
        if((t>10.35f&&t<13.7f)||(t>14.95f&&t<17.23f))p.y+=.024f*Mathf.Sin(t*12);
        if(t<7)p.y+=.012f*travel*Mathf.Sin(t*18);
        float yaw=-78*Ease(t,6.8f,8.5f)+164*Ease(t,8.55f,9.83f)-55*Ease(t,10.2f,11.71f)-31*Ease(t,12.2f,13.67f);
        yaw-=27*(Ease(t,18.24f,19.48f)-Ease(t,20.47f,21.47f));
        yaw+=180*Ease(t,16.58f,18.34f)+180*Ease(t,20.65f,22.7f);
        float tilt=-4-10*(Ease(t,10.6f,12.8f)-Ease(t,13.1f,13.9f))+20*Ease(t,6.78f,8)-17*Ease(t,8,9.7f)+14*Ease(t,12.9f,13.86f)-18*Ease(t,14.2f,15.71f)+23*Ease(t,17.35f,18.7f)-39*Ease(t,20.6f,22.7f);
        transform.SetPositionAndRotation(p-Vector3.up*1.62f,Quaternion.Euler(0,yaw,0));
        eyes.transform.localRotation=Quaternion.Euler(tilt,0,0);
        foreach(var l in headlights) l.intensity=155*(1-Ease(t,17.6f,18.55f));
    }
    void Finish()
    {
        motor.Stop();gateNoise.Stop();air.volume=.24f;
        Shot(23); playing=false; pitch=-21;
        barrier.enabled=true;
        body.enabled=true;
        foreach(var l in headlights) l.enabled=false;
    }
    static readonly float[] Footfalls={8.91f,9.39f,10.68f,11.21f,11.76f,12.31f,12.89f,13.47f,15.32f,15.86f,16.42f,16.99f};
    void Step()
    {
        sound.PlayOneShot(steps[nextStep++%steps.Length],.55f);
    }
    public const string Interior="Assets/Game/Interior/HouseStudy.unity";
    float entering;
    AsyncOperation loading;
    public bool AtFrontDoor(){
        var p=transform.position;
        return p.z>1.12f && p.z<2.82f && Mathf.Abs(p.x-1.26f)<.92f &&
            Mathf.Abs(p.y-.52f)<.19f && transform.forward.z>.38f;
    }
    void OnGUI(){
        if(playing)return;
        if(entering>0){
            GUI.color=new Color(0,0,0,Ease(entering,0,.5f));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=Color.white;
        }else if(AtFrontDoor()){
            var style=new GUIStyle(GUI.skin.box){fontSize=20,alignment=TextAnchor.MiddleCenter};
            GUI.Box(new Rect(Screen.width*.5f-129,Screen.height*.62f,258,48),"E — войти в дом",style);
        }
    }
    bool TryEnter(){
        if(playing||entering>0||!AtFrontDoor())return false;
        if(!Application.CanStreamedLevelBeLoaded(Interior)){
            Debug.LogError("HouseStudy is missing from the active build profile.");
            return false;
        }
        entering=.001f;sound.PlayOneShot(latch,.7f);
        return true;
    }
    void Update()
    {
        if(entering>0){
            entering+=Time.deltaTime;
            air.volume=.24f*(1-Ease(entering,0,.45f));
            if(entering>=.54f&&loading==null)loading=SceneManager.LoadSceneAsync(Interior,LoadSceneMode.Single);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
        if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if(playing)
        {
            float before=elapsed;
            elapsed+=Time.deltaTime;
            if(Input.GetKeyDown(KeyCode.Space)){sound.Stop();sound.PlayOneShot(latch);Finish();return;}
            void Cue(float at,AudioClip clip){if(before<at&&elapsed>=at)sound.PlayOneShot(clip);}
            motor.volume=.63f*(1-Ease(elapsed,5.5f,7.12f));
            motor.pitch=1.03f-.29f*Ease(elapsed,2,7);
            air.volume=.06f+.18f*Ease(elapsed,7,9);
            Cue(7.1f,open);Cue(7.93f,shut);Cue(19.65f,gateShut);Cue(20.18f,latch);
            if((before<13.7f&&elapsed>=13.7f)||(before<18.4f&&elapsed>=18.4f)){gateNoise.time=1.49f;gateNoise.Play();}
            float progress=elapsed-(elapsed<18.4f?13.7f:18.4f);
            gateNoise.volume=.51f*(1-Ease(progress,.81f,1.33f));
            foreach(float t in Footfalls)if(before<t&&elapsed>=t)Step();
            Shot(elapsed);
            if(elapsed>=23)Finish();
            return;
        }
        transform.Rotate(0, Input.GetAxisRaw("Mouse X") * 2, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2, -80, 80);
        eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        if (Input.GetKeyDown(KeyCode.F)) torch.enabled = !torch.enabled;
        if(Input.GetKeyDown(KeyCode.E)&&TryEnter())return;
        Vector3 move = transform.right * Input.GetAxisRaw("Horizontal") + transform.forward * Input.GetAxisRaw("Vertical");
        var last=transform.position;
        body.SimpleMove(Vector3.ClampMagnitude(move, 1) * (Input.GetKey(KeyCode.LeftShift) ? 4 : 2.2f));
        stride+=Vector3.ProjectOnPlane(transform.position-last,Vector3.up).magnitude;
        if(stride>=1.14f&&body.isGrounded){stride=0;Step();}
    }
}
