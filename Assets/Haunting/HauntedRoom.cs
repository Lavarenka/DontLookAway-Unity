using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

[DefaultExecutionOrder(400)]
public sealed class HauntedRoom : MonoBehaviour
{
    public NightWalk player;
    public RoomSound sound;
    public WraithMotion ghost;
    public AnimationClip approach;
    public Light bounce;
    public Transform index, pinky, middle;
    public Transform[] thighs, ankles, toes, knuckles;
    public Renderer skin;
    public WraithHair hair;
    public enum Beat { Listen, Hand, Above, Crossing, Window, Watcher, Behind, Scream, Echo, Quiet }
    public Beat beat {get;private set;}
    public float elapsed {get;private set;}
    public bool demo {get;private set;}
    static readonly V Sofa=new(-2.41f,.075f,-.52f);
    static readonly V Plaster=new(-1.48f,2.91f,1.69f);
    static readonly V Glass=new(1.28f,1.47f,2.27f);
    Transform eye, root;
    Renderer[] renderers;
    float flash, reminder, previous;
    int contacts;
    V listenHeading;
    V savedPosition;
    Q savedView;
    bool savedTorch;
    static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
    bool Crossed(float mark)=>previous<mark && elapsed>=mark;
    void Start()
    {
        eye=player.eyes.transform;
        flash=player.torch.intensity;
        root=ghost.transform;
        ghost.enabled=false;
        ghost.rig.enabled=false;
        ghost.viewer=player.eyes;
        ghost.Bind();
        renderers=ghost.GetComponentsInChildren<Renderer>(true);
        Enter(Beat.Listen);
    }
    void Show(bool hand)
    {
        foreach(var r in renderers)r.enabled=!hand||r==skin;
        hair.enabled=!hand;
        root.gameObject.SetActive(true);
    }
    void Enter(Beat stage)
    {
        beat=stage;
        previous=-1; elapsed=0; contacts=0; reminder=6;
        bounce.enabled=false;
        sound.walking=true;
        sound.followed=false;
        sound.ambience=1;
        root.gameObject.SetActive(false);
        switch(stage)
        {
            case Beat.Listen: sound.ResetEffects(); break;
            case Beat.Hand:
                Show(true);
                sound.Hit(sound.claws,Sofa,.46f,.89f);
                sound.Hit(sound.under,Sofa,.34f);
                break;
            case Beat.Above:
                sound.Hit(sound.strain,Plaster,.41f,.93f);
                break;
            case Beat.Crossing:
                Show(false);
                break;
            case Beat.Window:
                sound.Hit(sound.strain,Glass,.31f,1.18f);
                break;
            case Beat.Watcher:
                Show(false);
                sound.Hit(sound.under,Glass,.38f,.88f);
                break;
            case Beat.Behind:
                sound.walking=false;
                listenHeading=eye.forward;
                sound.ambience=.04f;
                break;
            case Beat.Scream:
                Show(false);
                sound.ambience=0;
                sound.walking=false;
                sound.Hit(sound.mouth,eye.position,.65f,1,0);
                sound.Hit(sound.drop,eye.position,.42f,.92f,0);
                break;
            case Beat.Echo:
                sound.Hit(sound.after,new V(-.45f,1.2f,3.1f),.34f,.89f,.72f);
                break;
            case Beat.Quiet:
                sound.followed=true;
                reminder=12;
                if(demo)EndDemo();
                break;
        }
    }
    public void BeginDemo()
    {
        if(!demo){
            savedPosition=eye.localPosition;
            savedView=eye.localRotation;
            savedTorch=player.torch.enabled;
        }
        demo=true;
        player.enabled=false;
        player.torch.enabled=true;
        Enter(Beat.Listen);
    }
    void EndDemo()
    {
        demo=false;
        eye.localPosition=savedPosition;
        eye.localRotation=savedView;
        player.torch.enabled=savedTorch;
        player.enabled=true;
    }
    static V Path(float t)
    {
        float q=Ease(t,.38f,2.98f);
        return Plaster+new V(q*4.7f,-.076f*Abs(Sin((t-.38f)*PI/.24f)),.24f*q);
    }
    // Optional camera tour. Free play never rotates the viewer.
    void Tour()
    {
        float t=elapsed;
        V start=new(-1.28f,1.49f,-1.62f);
        V near=new(-1.63f,.64f,-1.25f);
        V back=new(-1.24f,1.58f,-.51f);
        V pos=back, focus=Glass;
        switch(beat){
            case Beat.Listen:
                pos=V.Lerp(start,near,Ease(t,.5f,4.1f));
                focus=V.Lerp(Sofa+new V(-.5f,.77f,.5f),Sofa,Ease(t,.25f,3.97f));break;
            case Beat.Hand: pos=near;focus=Sofa+V.right*.075f*Ease(t,0,.6f);break;
            case Beat.Above:
                pos=V.Lerp(near,back,Ease(t,.1f,3.3f));
                focus=V.Lerp(Sofa+V.right*.075f,Plaster,Ease(t,.48f,3.69f));break;
            case Beat.Crossing: focus=Path(t-.13f)-new V(.46f,.09f,0);break;
            case Beat.Window: focus=V.Lerp(Path(3)-new V(.46f,.09f,0),Glass-V.up*.27f,Ease(t,.13f,3.33f));break;
            case Beat.Watcher: focus=Glass-V.up*.27f;break;
            case Beat.Behind:focus=V.Lerp(Glass-V.up*.27f,new V(2,1.5f,-2.65f),Ease(t,2.22f,3.15f));break;
            case Beat.Scream: case Beat.Echo: focus=new V(2,1.5f,-2.65f);break;
        }
        eye.position=pos;
        eye.LookAt(focus);
    }
    bool Watching(V p)
    {
        V v=player.eyes.WorldToViewportPoint(p);
        return v.z>.22f && Abs(v.x-.5f)<.38f && Abs(v.y-.5f)<.39f;
    }
    void Sequence()
    {
        float t=elapsed;
        bool repeat=t>=reminder;
        if(repeat)reminder=t+Random.Range(5,8);
        switch(beat){
            case Beat.Listen:
                if(Crossed(1.26f)||repeat)sound.Hit(sound.claws,Sofa,.44f,.69f);
                if(Crossed(2.57f))sound.Hit(sound.palm[1],Sofa,.24f);
                if(t>4.1f&&(Watching(Sofa)||t>20))Enter(Beat.Hand);
                break;
            case Beat.Hand:
                if(Crossed(1.33f))sound.Hit(sound.claws,Sofa,.26f,1.29f);
                if(Crossed(2.56f))sound.Hit(sound.palm[2],Sofa,.42f,.83f);
                if(t>3.1f)Enter(Beat.Above);
                break;
            case Beat.Above:
                if(Crossed(2.23f)||repeat)sound.Hit(sound.palm[0],Plaster,.46f,.74f);
                if(t>3.77f&&(Watching(Plaster)||t>20))Enter(Beat.Crossing);
                break;
            case Beat.Crossing:
                if(t>.38f+.24f*contacts && contacts<11){
                    sound.Hit(sound.palm[contacts%3],Path(t),.48f,.91f+.08f*(contacts%3));
                    contacts++;
                }
                if(t>3.24f)Enter(Beat.Window);
                break;
            case Beat.Window:
                if(Crossed(1.5f)||repeat)sound.Hit(sound.palm[1],Glass,.36f,1.26f);
                if(t>3.45f&&(Watching(Glass)||t>15))Enter(Beat.Watcher);
                break;
            case Beat.Watcher:
                if(t>2.27f||(!demo && t>.63f&&!Watching(Glass)))Enter(Beat.Behind);
                break;
            case Beat.Behind:
                if(Crossed(.71f))sound.Hit(sound.nape,eye.position,.39f,1,0);
                if((demo && t>3.17f)||(!demo && t>1.59f&&(V.Dot(eye.forward,listenHeading)<.68f||t>5.4f)))Enter(Beat.Scream);
                break;
            case Beat.Scream:
                if(t>1.47f)Enter(Beat.Echo);
                break;
            case Beat.Echo:
                if(t>3.8f)Enter(Beat.Quiet);break;
            case Beat.Quiet:
                if(repeat){
                    reminder=t+Random.Range(14f,29f);
                    var p=new V(Random.Range(-3f,3f),2.85f,Random.Range(-3f,3f));
                    sound.Hit(sound.strain,p,.24f,Random.Range(.72f,1.14f));
                }
                break;
        }
    }
    void LateUpdate()
    {
        if(Input.GetKeyDown(KeyCode.T)){
            if(demo){EndDemo();Enter(Beat.Listen);}
            else BeginDemo();
        }
        if(Input.GetKeyDown(KeyCode.R)||Input.GetKeyDown(KeyCode.Escape)){
            if(demo)EndDemo();
            sound.ResetEffects();
            Enter(Input.GetKeyDown(KeyCode.R)?Beat.Listen:Beat.Quiet);
            if(Input.GetKeyDown(KeyCode.Escape))sound.followed=false;
        }
        if(!demo && Input.GetKeyDown(KeyCode.J) && beat!=Beat.Scream){sound.ResetEffects();Enter(Beat.Scream);}
        previous=elapsed;
        elapsed+=Time.deltaTime;
        if(demo)Tour();
        Sequence();
        float t=elapsed;
        player.torch.intensity=flash;
        if(beat==Beat.Hand)Reach(t);
        if(beat==Beat.Crossing)Crawl(t);
        if(beat==Beat.Watcher)Watch(t);
        if(beat==Beat.Scream)Attack(t);
        if(beat==Beat.Behind)player.torch.intensity=flash*(.21f+.79f*Ease(t,0,.73f));
        if(beat==Beat.Echo)player.torch.intensity=flash*Ease(t,.16f,1.18f);
        if(beat==Beat.Crossing || beat==Beat.Watcher){
            float end=beat==Beat.Crossing?3.24f:2.27f;
            float dim=Min(t,end-t);
            if(dim<.12f || (dim>.19f && dim<.24f)){
                player.torch.intensity*=.035f;
                player.cathode.intensity*=.16f;
            }
        }
    }
    void Sample(float phase,V position,Q rotation)
    {
        approach.SampleAnimation(root.gameObject,phase);
        root.SetPositionAndRotation(position,rotation);
    }
    void Rim(V pos,float light)
    {
        bounce.enabled=true;
        bounce.transform.position=pos;
        bounce.intensity=light;
    }
    static void Point(Transform a,Transform b,V dir)
    {
        a.rotation=Q.FromToRotation(b.position-a.position,dir)*a.rotation;
    }
    void Reach(float t)
    {
        float slide=(Ease(t,.02f,1.25f)*.78f+Ease(t,1.5f,1.89f)*.22f)*(1-Ease(t,2.45f,2.84f));
        Sample(.61f+t*.29f,Sofa-V.up*2,Q.identity);
        var wrist=ghost.hands[0];
        Point(ghost.arms[0],ghost.forearms[0],V.up);
        Point(ghost.forearms[0],wrist,V.right);
        V forward=middle.position-wrist.position;
        V normal=V.Cross(forward,index.position-pinky.position);
        wrist.rotation=Q.LookRotation(new V(1,-.09f,.07f*Sin(7*t)),V.up)*Q.Inverse(Q.LookRotation(forward,normal))*wrist.rotation;
        for(int i=0;i<ghost.fingers.Length/2;i++){
            var bone=ghost.fingers[i];
            bone.rotation=Q.AngleAxis(6*Sin(t*8+i*.47f)-3,V.forward)*bone.rotation;
        }
        V target=new(-2.93f+slide*.5f,.064f+.014f*Sin(t*7),-.55f+.025f*Cos(t*4));
        root.position+=target-wrist.position;
        Rim(Sofa+new V(.18f,.16f,.1f),.58f*slide);
        player.torch.intensity=Min(flash,(eye.position-Sofa).sqrMagnitude*3.7f);
    }
    static void Limb(Transform a,Transform b,Transform c,V goal,V pole)
    {
        float upper=V.Distance(a.position,b.position);
        float lower=V.Distance(b.position,c.position);
        V axis=(goal-a.position).normalized;
        float distance=Clamp(V.Distance(goal,a.position),Abs(upper-lower)+.001f,upper+lower-.001f);
        float along=(distance*distance+upper*upper-lower*lower)/(2*distance);
        float across=Sqrt(Max(0,upper*upper-along*along));
        Point(a,b,axis*along+V.ProjectOnPlane(pole,axis).normalized*across);
        Point(b,c,goal-b.position);
    }
    void Crawl(float t)
    {
        V head=Path(t);
        Sample(.46f+.11f*Sin(t*13),head-V.right*1.4f,Q.LookRotation(V.down,V.right));
        root.position+=head-ghost.head.position;
        ghost.Pose(2.43f+t*.45f);
        for(int i=0;i<2;i++){
            float sign=i==0?-1:1;
            // Opposite limbs move together. Keep each contact fixed in world space.
            float phase=Repeat(t-.38f-i*.24f+.10f,.48f);
            float contact=t-phase+.10f;
            float lift=phase<=.19f?0:Sin(PI*(phase-.19f)/.29f);
            float x=Lerp(Path(contact).x,Path(contact+.48f).x,Ease(phase,.19f,.48f));
            V palm=new(x-.11f,3.16f-.2f*lift,head.z-sign*.31f);
            Limb(ghost.arms[i],ghost.forearms[i],ghost.hands[i],palm,new V(-.65f,-.48f,-sign));
            Point(ghost.hands[i],knuckles[i],new V(1,.06f,-sign*.14f));
            int j=1-i;
            V heel=new(x-1.22f,3.10f-.14f*lift,head.z+sign*.14f);
            Limb(thighs[j],ghost.knees[j],ankles[j],heel,new V(.3f,-1,sign*.24f));
            Point(ankles[j],toes[j],new V(-.7f,.64f,0));
        }
        Rim(head+new V(.26f,-.48f,-.32f),2.35f);
    }
    void Watch(float t)
    {
        V viewer=eye.position;viewer.y=0;
        V stand=Glass;stand.y=.025f;
        if((viewer-stand).sqrMagnitude<.66f)stand=new V(-1.22f,.025f,1.83f);
        Sample(.44f+t*.27f,stand,Q.LookRotation(viewer-stand,V.up));
        ghost.Pose(3.23f+t*.77f);
        Rim(ghost.head.position+root.forward*.43f+V.up*.21f,.92f);
    }
    void Attack(float t)
    {
        float rush=Ease(t,0,.18f);
        float distance=.307f+.26f*(1-rush)+.009f*Sin(36*t)+.034f*Ease(t,.99f,1.45f);
        V target=eye.position+eye.forward*distance+eye.up*(.045f+.004f*Sin(27*t))+eye.right*.008f*Cos(22*t);
        Sample(.52f+t*.26f,target-eye.up*1.44f,Q.LookRotation(-eye.forward,eye.up));
        root.position+=target-(ghost.eyes[0].position+ghost.eyes[1].position)*.5f;
        ghost.Pose(5+t,t+.055f);
        V front=ghost.brow.position-ghost.head.position;
        V top=ghost.crown.position-ghost.head.position;
        Q aim=Q.LookRotation(-eye.forward,eye.up)*Q.Euler(-3+2*Sin(22*t),2*Sin(34*t),-7+6*Sin(t*8));
        ghost.head.rotation=aim*Q.Inverse(Q.LookRotation(front,top))*ghost.head.rotation;
        root.position+=target-(ghost.eyes[0].position+ghost.eyes[1].position)*.5f;
        player.torch.intensity=0;
        Rim(eye.position+eye.right*.16f-eye.up*.027f,.39f+.063f*Sin(42*t));
    }
}
