using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

[RequireComponent(typeof(CharacterController))]
public sealed class NightWalk : MonoBehaviour
{
    public Camera eyes;
    public Light torch, cathode, moon;
    public Renderer screen;
    public Volume atmosphere;
    CharacterController body;
    float pitch, flicker, fps, elapsed;
    int frames;
    bool performance, stats=true;
    Material signal;
    void Start()
    {
        body=GetComponent<CharacterController>();
        pitch=eyes.transform.localEulerAngles.x;
        if(pitch>180) pitch-=360;
        signal=screen.material;
        flicker=cathode.intensity;
        Cursor.lockState=CursorLockMode.Locked;
        Application.targetFrameRate=90;
        SetQuality(false);
    }
    void SetQuality(bool fast)
    {
        performance=fast;
        if(atmosphere.profile.TryGet<Fog>(out var fog)) fog.enableVolumetricFog.Override(!fast);
        if(atmosphere.profile.TryGet<ScreenSpaceAmbientOcclusion>(out var ao)) ao.active=!fast;
        torch.shadows=fast?LightShadows.None:LightShadows.Soft;
        moon.GetComponent<HDAdditionalLightData>().SetShadowResolution(fast?1024:2048);
        eyes.GetComponent<HDAdditionalCameraData>().antialiasing=fast?
            HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing:
            HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
    }
    void Update()
    {
        elapsed+=Time.unscaledDeltaTime;
        frames++;
        if(elapsed>=.5f){fps=frames/elapsed;frames=0;elapsed=0;}
        if(Input.GetKeyDown(KeyCode.F1)) stats=!stats;
        if(Input.GetKeyDown(KeyCode.F2)) SetQuality(!performance);
        if(Input.GetKeyDown(KeyCode.F)) torch.enabled=!torch.enabled;
        if(Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState=CursorLockMode.None;
        if(Input.GetMouseButtonDown(0)) Cursor.lockState=CursorLockMode.Locked;
        if(Cursor.lockState==CursorLockMode.Locked)
        {
            transform.Rotate(0,Input.GetAxisRaw("Mouse X")*2,0);
            pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2,-83,83);
            eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Vector3 motion=new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));
            body.Move((transform.TransformDirection(Vector3.ClampMagnitude(motion,1))*1.95f-Vector3.up*3)*Time.deltaTime);
        }
        float t=Time.time;
        if(signal) signal.SetTextureOffset("_EmissiveColorMap",new Vector2(Mathf.Floor(t*24)*.357f,t*.08f));
        cathode.intensity=flicker*(.87f+.2f*Mathf.PerlinNoise(t*9,1)+.04f*Mathf.Sin(t*100));
    }
    void OnGUI()
    {
        if(!stats)return;
        GUI.Box(new Rect(15,15,220,29),$"{fps:0} FPS     |     F2   {(performance?"Performance":"Cinematic")}     |     F1");
    }
    void OnDestroy(){if(signal)Destroy(signal);}
}

