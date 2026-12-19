using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

[DefaultExecutionOrder(100)]
public sealed class NocturneAir : MonoBehaviour
{
    public Light wick;
    public Renderer dust;
    NightWalk walker;
    Quaternion aim;
    float strength;
    bool? fast;

    void Start()
    {
        walker = GetComponent<NightWalk>();
        aim = walker.eyes.transform.rotation;
        strength = wick.intensity;
    }

    void LateUpdate()
    {
        bool low = walker.torch.shadows == LightShadows.None;
        if (fast != low)
        {
            fast = low;
            var profile = walker.atmosphere.profile;
            if (profile.TryGet<ScreenSpaceReflection>(out var ssr)) ssr.enabled.Override(!low);
            if (profile.TryGet<ContactShadows>(out var contact)) contact.enable.Override(!low);
            dust.enabled = !low;
            wick.shadows = low ? LightShadows.None : LightShadows.Soft;
        }

        float t = Time.time;
        wick.intensity = strength * (.83f + .27f * Mathf.PerlinNoise(t*4.3f, .2f)
            + .09f * Mathf.PerlinNoise(.77f, t*13) + .022f * Mathf.Sin(21*t));
        Quaternion view = walker.eyes.transform.rotation;
        aim = Quaternion.Slerp(aim, view, 1 - Mathf.Exp(-19 * Time.deltaTime));
        aim = Quaternion.RotateTowards(view, aim, 4f);
        walker.torch.transform.rotation = aim * Quaternion.Euler(.28f*Mathf.Sin(t*2.1f), .19f*Mathf.Sin(t*1.3f), 0);
    }
}
