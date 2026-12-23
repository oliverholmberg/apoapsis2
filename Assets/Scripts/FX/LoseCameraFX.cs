using UnityEngine;

// Camera moves for the two ways to lose: a slight zoom in on the crash site,
// or a zoom out that follows the rocket as it drifts off into space.
// The level build resets the camera, so nothing needs undoing on retry.
public class LoseCameraFX : MonoBehaviour
{
    const float CrashZoom = 0.75f;      // orthographic size multiplier (smaller = closer)
    const float CrashDuration = 0.7f;
    const float LostZoom = 1.5f;
    const float LostDuration = 1.6f;
    // How much of the camera's travel the star field shares while following the rocket.
    // Close to 1 = distant stars that barely slide, and the field always fills the view.
    const float StarfieldFollow = 0.85f;

    Camera cam;
    Transform followTarget;   // set for lost in space, null for a crash
    Transform starfield;
    Vector3 starfieldStartPos;
    Vector3 startPos;
    Vector3 fixedTarget;
    float startSize;
    float targetSize;
    float duration;
    float timer;

    public static void ZoomInOn(GameObject host, Vector3 worldPoint)
    {
        var fx = host.AddComponent<LoseCameraFX>();
        fx.fixedTarget = worldPoint;
        fx.Begin(CrashZoom, CrashDuration);
    }

    public static void ZoomOutAndFollow(GameObject host, Transform target)
    {
        var fx = host.AddComponent<LoseCameraFX>();
        fx.followTarget = target;
        var stars = GameObject.Find("Starfield");
        if (stars != null)
        {
            fx.starfield = stars.transform;
            fx.starfieldStartPos = stars.transform.position;
        }
        fx.Begin(LostZoom, LostDuration);
    }

    void Begin(float zoom, float time)
    {
        cam = Camera.main;
        if (cam == null) { enabled = false; return; }
        startPos = cam.transform.position;
        startSize = cam.orthographicSize;
        targetSize = startSize * zoom;
        duration = time;
    }

    // LateUpdate so the camera reads the rocket's final position for the frame
    void LateUpdate()
    {
        if (cam == null) return;
        if (followTarget == null && timer >= duration) return; // crash zoom finished

        timer += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float t = Mathf.Clamp01(timer / duration);
        float eased = t * t * (3f - 2f * t);

        Vector3 target = followTarget != null ? followTarget.position : fixedTarget;
        Vector3 pos = Vector3.Lerp(startPos, target, eased);
        pos.z = startPos.z;
        cam.transform.position = pos;
        cam.orthographicSize = Mathf.Lerp(startSize, targetSize, eased);

        if (starfield != null)
            starfield.position = starfieldStartPos + (pos - startPos) * StarfieldFollow;
    }
}
