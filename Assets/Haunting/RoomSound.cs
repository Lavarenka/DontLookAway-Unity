using UnityEngine;
using V = UnityEngine.Vector3;

public sealed class RoomSound : MonoBehaviour
{
    public AudioClip walls, window, snow, strain, under, nape, claws, drop, mouth, after;
    public AudioClip[] palm, step;
    [Range(0,1)] public float volume=.8f;
    public bool muted;
    public float ambience=1;
    public bool walking=true;
    public Transform listener;
    public Renderer television;
    readonly AudioSource[] pool=new AudioSource[16];
    readonly float[] gain=new float[16];
    int next, stride;
    public bool followed;
    int trail;
    float still, cooldown;
    V imprint, heading;
    V last;
    float distance, fade;
    AudioSource room, rain, tube;
    float Master => muted?0:volume;

    AudioSource Make(string label)
    {
        var o=new GameObject(label);
        o.transform.SetParent(transform,false);
        var a=o.AddComponent<AudioSource>();
        a.playOnAwake=false;
        a.dopplerLevel=0;
        a.minDistance=1.45f;
        a.maxDistance=10;
        a.rolloffMode=AudioRolloffMode.Linear;
        a.spread=26;
        return a;
    }
    AudioSource Loop(AudioClip clip, V p, float spatial)
    {
        var a=Make(clip.name);
        a.transform.position=p;
        a.spatialBlend=spatial;
        a.clip=clip;
        a.volume=0;
        a.loop=true;
        a.Play();
        return a;
    }
    void Awake()
    {
        for(int i=0;i<pool.Length;i++)pool[i]=Make("Reflection "+i);
        room=Loop(walls,V.zero,0);
        rain=Loop(window,new V(3.54f,1.58f,1.46f),.8f);
        tube=Loop(snow,television.bounds.center,.95f);
        last=listener.position;
    }
    public void Hit(AudioClip clip,V p,float level,float pitch=1,float spatial=1)
    {
        int i=next++%pool.Length;
        var a=pool[i];
        a.Stop();
        a.transform.position=p;
        a.clip=clip;
        a.pitch=pitch;
        a.spatialBlend=spatial;
        gain[i]=level;
        a.volume=Master*level;
        a.Play();
    }
    public void ResetEffects()
    {
        foreach(var a in pool)a.Stop();
        distance=0;
        trail=0;
    }
    void LateUpdate()
    {
        if(Input.GetKeyDown(KeyCode.M))muted=!muted;
        if(Input.GetKey(KeyCode.Equals)||Input.GetKey(KeyCode.KeypadPlus))volume=Mathf.Clamp01(volume+Time.deltaTime*.6f);
        if(Input.GetKey(KeyCode.Minus)||Input.GetKey(KeyCode.KeypadMinus))volume=Mathf.Clamp01(volume-Time.deltaTime*.6f);
        fade=Mathf.MoveTowards(fade,ambience,Time.deltaTime*(ambience>fade?.56f:3.2f));
        float mix=Master*fade;
        room.volume=.174f*mix;
        rain.volume=.19f*mix;
        tube.volume=.127f*mix;
        for(int i=0;i<pool.Length;i++)pool[i].volume=Master*gain[i];
        V delta=listener.position-last;
        last=listener.position;
        delta.y=0;
        if(!walking||delta.sqrMagnitude>.6f){distance=0;trail=0;return;}
        // Keep walking behind the listener for two beats after they stop.
        cooldown-=Time.deltaTime;
        if(!followed)trail=0;
        if(delta.sqrMagnitude>.000001f)still=0;
        else if(trail>=4 && cooldown<=0){
            float before=still;
            still+=Time.deltaTime;
            if(before<.43f && still>=.43f){
                heading=V.ProjectOnPlane(listener.forward,V.up).normalized;
                imprint=last-heading*1.86f;
                imprint.y=.08f;
                Hit(step[2],imprint-listener.right*.21f,.33f,.74f);
            }
            if(still>=.98f){
                Hit(step[0],imprint+heading*.52f+listener.right*.2f,.39f,.81f);
                cooldown=16;
                trail=0;
            }
        }
        distance+=delta.magnitude;
        if(distance>.79f)
        {
            distance%=.79f;
            if(followed&&cooldown<=0)trail++;
            V p=last+listener.right*(stride%2==0?.18f:-.18f);
            p.y=.06f;
            bool rug=Mathf.Abs(p.x+.16f)<1.61f && Mathf.Abs(p.z-.24f)<2.22f;
            Hit(step[stride++%3],p,rug?.14f:.23f,Random.Range(.91f,1.045f),.6f);
        }
    }
}
