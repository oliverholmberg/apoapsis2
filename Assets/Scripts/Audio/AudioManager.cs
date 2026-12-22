using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    AudioClip coinClip;
    AudioClip missClip;
    AudioClip crashClip;
    AudioClip thrustClip;
    AudioClip orbitedClip;
    AudioClip completeClip;
    AudioClip lostClip;
    AudioClip perfectClip;
    AudioSource source;
    AudioSource thrustSource;

    const float ThrustVolume = 0.6f;
    const float ThrustFadeTime = 0.08f; // short fade avoids clicks on start/stop
    bool thrusting;

    void Awake()
    {
        Instance = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;

        coinClip = Resources.Load<AudioClip>("Audio/coin");
        missClip = Resources.Load<AudioClip>("Audio/miss");
        crashClip = Resources.Load<AudioClip>("Audio/crash");
        thrustClip = Resources.Load<AudioClip>("Audio/thrust_loop");
        orbitedClip = Resources.Load<AudioClip>("Audio/orbited");
        completeClip = Resources.Load<AudioClip>("Audio/complete");
        lostClip = Resources.Load<AudioClip>("Audio/lost");
        perfectClip = Resources.Load<AudioClip>("Audio/perfect");

        thrustSource = gameObject.AddComponent<AudioSource>();
        thrustSource.playOnAwake = false;
        thrustSource.loop = true;
        thrustSource.clip = thrustClip;
        thrustSource.volume = 0f;

        // Prime iOS audio session to avoid first-play delay.
        // Must be silenced via the one-shot's own volume scale: source.volume is
        // applied at mix time, so toggling it around the call has no effect.
        if (coinClip != null) source.PlayOneShot(coinClip, 0.0001f);
    }

    public void SetThrust(bool on)
    {
        thrusting = on;
    }

    void Update()
    {
        if (thrustClip == null) return;

        float target = thrusting ? ThrustVolume : 0f;
        thrustSource.volume = Mathf.MoveTowards(
            thrustSource.volume, target, ThrustVolume / ThrustFadeTime * Time.unscaledDeltaTime);

        if (thrusting && !thrustSource.isPlaying) thrustSource.Play();
        else if (!thrusting && thrustSource.isPlaying && thrustSource.volume <= 0f) thrustSource.Stop();
    }

    public void PlayCoin()
    {
        if (coinClip != null) source.PlayOneShot(coinClip, 0.55f);
    }

    public void PlayNearMiss()
    {
        if (missClip != null) source.PlayOneShot(missClip, 1.5f);
    }

    public void PlayOrbited()
    {
        if (orbitedClip != null) source.PlayOneShot(orbitedClip);
    }

    public void PlayLevelComplete()
    {
        if (completeClip != null) source.PlayOneShot(completeClip);
    }

    public void PlayLostInSpace()
    {
        if (lostClip != null) source.PlayOneShot(lostClip);
    }

    public void PlayPerfect()
    {
        if (perfectClip != null) source.PlayOneShot(perfectClip);
    }

    public void PlayCrash()
    {
        if (crashClip != null) source.PlayOneShot(crashClip);
    }
}
