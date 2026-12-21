using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;

public sealed class ArrivalWeather : MonoBehaviour
{
    public Camera eyes;
    public Transform car;
    public Volume night;
    public Light moon;
    public Renderer shower;
    public AudioClip rainfall, thunder;
    public Transform[] foliage;
    public float[] flexibility;
    public bool lightning=true;

    Quaternion[] rest;
    AudioSource rain, rumble;
    MaterialPropertyBlock properties;
    HDRISky sky;
    float baseline, angle;
    float fork;
    float clock, strike=12.6f, boom=float.PositiveInfinity;
    readonly System.Random weather=new System.Random(86);

    void Start()
    {
        Setup();
        rain=gameObject.AddComponent<AudioSource>();
        rain.clip=rainfall; rain.loop=true; rain.volume=.12f; rain.Play();
        rumble=gameObject.AddComponent<AudioSource>();
        rumble.clip=thunder; rumble.volume=.67f;
    }
    void Setup()
    {
        properties=new MaterialPropertyBlock();
        rest=new Quaternion[foliage.Length];
        for(int i=0;i<rest.Length;i++)rest[i]=foliage[i].localRotation;
        baseline=moon.intensity;
        if(night.profile.TryGet(out sky))angle=sky.rotation.value;
    }
    static float Pulse(float age)
    {
        if(age<0||age>.82f)return 0;
        return Clamp01(age*35)*Exp(-age*5.7f);
    }
    void LateUpdate()
    {
        clock+=Time.deltaTime;
        if(clock>=boom){
            rumble.Play();
            boom=float.PositiveInfinity;
        }
        float age=clock-strike;
        if(age>=0&&age<1&&float.IsPositiveInfinity(boom))boom=strike+2.1f+(float)weather.NextDouble()*1.8f;
        if(age>=1){
            fork=(float)weather.NextDouble()*PI*2;
            strike=clock+28+(float)weather.NextDouble()*27;
        }
        ApplyWeather(clock,lightning?Pulse(age):0);
        var p=eyes.transform.position;
        bool sheltered=(Abs(p.x-1.4f)<1.98f&&p.z>-.18f&&p.z<3.1f)||
            (Abs(p.x-1.4f)<1.03f&&Abs(p.z-car.position.z)<1.26f);
        rain.volume=MoveTowards(rain.volume,sheltered?.13f:.37f,Time.deltaTime*.36f);
    }
    public void ApplyWeather(float t,float flash)
    {
        if(rest==null)Setup();
        var eye=eyes.transform.position;
        float gust=1.04f+.51f*Sin(.83f*t)+.28f*Sin(2.17f*t);
        if(sky!=null) {
            sky.rotation.Override(Repeat(angle+t*.145f,360));
            sky.multiplier.Override(.72f+flash*3.8f);
        }
        moon.intensity=baseline+flash*16;
        properties.SetFloat("_Fork",fork);
        properties.SetVector("_Squall",new Vector4(t,gust,flash,car.position.z));
        shower.SetPropertyBlock(properties);
        for(int i=0;i<rest.Length;i++){
            var tr=foliage[i];
            var p=tr.position;
            bool tall=flexibility[i]<2;
            float range=tall?33:16;
            float r=(p-eye).sqrMagnitude;
            if(r>range*range)continue;
            float phase=t*(tall?1.45f:2.76f)-p.x*.54f-p.z*.28f;
            float bend=flexibility[i]*gust*(1-r/(range*range));
            tr.localRotation=Quaternion.Euler(.3f*bend*Cos(phase),0,-bend*(.65f+.56f*Sin(phase)+.21f*Sin(phase*2.3f)))*rest[i];
        }
    }
    void OnDisable()
    {
        if(rest==null)return;
        if(moon)moon.intensity=baseline;
        if(sky!=null){sky.rotation.Override(angle);sky.multiplier.Override(.72f);}
        for(int i=0;i<rest.Length;i++)if(foliage[i])foliage[i].localRotation=rest[i];
        if(rain)rain.Pause();
        if(rumble)rumble.Stop();
        if(shower)shower.enabled=false;
    }
    void OnEnable()
    {
        if(shower)shower.enabled=true;
        if(rain)rain.UnPause();
    }
}