using UnityEngine;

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
    public AudioClip drive, open, shut, hinge, latch;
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
        sound.clip=drive; sound.Play();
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
        Shot(23); playing=false; pitch=-21;
        barrier.enabled=true;
        body.enabled=true;
        foreach(var l in headlights) l.enabled=false;
    }
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
        if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if(playing)
        {
            float before=elapsed;
            elapsed+=Time.deltaTime;
            if(Input.GetKeyDown(KeyCode.Space)){sound.Stop();sound.PlayOneShot(latch);Finish();return;}
            void Cue(float at,AudioClip clip){if(before<at&&elapsed>=at)sound.PlayOneShot(clip);}
            Cue(7.1f,open);Cue(10.22f,shut);Cue(13.7f,hinge);Cue(18.4f,hinge);Cue(19.65f,shut);Cue(20.18f,latch);
            Shot(elapsed);
            if(elapsed>=23)Finish();
            return;
        }
        transform.Rotate(0, Input.GetAxisRaw("Mouse X") * 2, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2, -80, 80);
        eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        if (Input.GetKeyDown(KeyCode.F)) torch.enabled = !torch.enabled;
        Vector3 move = transform.right * Input.GetAxisRaw("Horizontal") + transform.forward * Input.GetAxisRaw("Vertical");
        body.SimpleMove(Vector3.ClampMagnitude(move, 1) * (Input.GetKey(KeyCode.LeftShift) ? 4 : 2.2f));
    }
}