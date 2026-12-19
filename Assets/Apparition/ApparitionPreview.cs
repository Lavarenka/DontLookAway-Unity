using UnityEngine;

// Local preview controls for the separate test scene.
[RequireComponent(typeof(Animator))]
public sealed class ApparitionPreview : MonoBehaviour
{
    Animator rig;
    void Awake() => rig=GetComponent<Animator>();

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            rig.speed=1;
            rig.Play(0, 0, 0f);
        }
        if (Input.GetKeyDown(KeyCode.Space))
            rig.speed=rig.speed>0 ? 0 : 1;
    }
}
