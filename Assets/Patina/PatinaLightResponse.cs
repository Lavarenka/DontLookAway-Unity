using UnityEngine;

// The large-scale bounce is baked. Update only the nearby glow and animated sources.
[DefaultExecutionOrder(450)]
public sealed class PatinaLightResponse : MonoBehaviour
{
    public NightWalk player;
    public Light wick, wall, spill;
    Vector3 origin;
    float wattage, wallBase, spillBase;
    void Awake()
    {
        origin=wick.transform.localPosition;
        wattage=player.cathode.intensity;
        wallBase=wall.intensity;
        spillBase=spill.intensity;
    }
    void Update()
    {
        float t=Time.time;
        // NightWalk normally supplies the CRT drive. During the guided tour it
        // is paused, so restore the base before the encounter dips the light.
        if(!player.enabled)
            player.cathode.intensity=wattage*(.87f+.2f*Mathf.PerlinNoise(t*9,1)+.04f*Mathf.Sin(t*100));
        float sway=Mathf.PerlinNoise(t*5.2f,12f)-.5f;
        float lean=Mathf.PerlinNoise(7f,t*3.4f)-.5f;
        wick.transform.localPosition=origin+new Vector3(.007f*sway,.009f+.003f*lean,.006f*lean);
    }
    void OnDisable()
    {
        if(wick)wick.transform.localPosition=origin;
        if(wall)wall.intensity=wallBase;
        if(spill)spill.intensity=spillBase;
    }
    void LateUpdate(){
        float drive=player.cathode.enabled?Mathf.Clamp(player.cathode.intensity/Mathf.Max(.001f,wattage),0,1.25f):0;
        wall.intensity=wallBase*drive;
        spill.intensity=spillBase*drive;
    }
}
