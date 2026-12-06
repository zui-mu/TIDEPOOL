using UnityEngine;

internal sealed class SpiralBathhouseShowerFlow
{
    private const float Radius = 2.35f;
    private const float HeightTolerance = .85f;
    private const float SwitchMargin = .24f;

    private readonly SpiralBathhouseSteam.Shower[] showers;
    private readonly ParticleSystem stream;
    private readonly ParticleSystem splash;
    private int active = -1;
    private float splashAt;
    private bool startedSplash;

    internal SpiralBathhouseShowerFlow(Transform parent, Material material, SpiralBathhouseSteam.Shower[] showers)
    {
        this.showers = showers;
        stream = SpiralBathhouseSteamEffects.CreateShowerStream(parent, material);
        splash = SpiralBathhouseSteamEffects.CreateShowerSplash(parent, material);
    }

    internal void Update(Vector3 feet)
    {
        int next = FindNearest(feet);
        if (next != active)
        {
            Close();
            if (next >= 0) Open(next);
        }

        if (active >= 0 && !startedSplash && Time.time >= splashAt)
        {
            splash.Play(withChildren: false);
            startedSplash = true;
        }
    }

    private int FindNearest(Vector3 feet)
    {
        int nearest = -1;
        float best = float.PositiveInfinity;
        for (int i = 0; i < showers.Length; i++)
        {
            Vector3 offset = showers[i].landing - feet;
            float horizontal = offset.x * offset.x + offset.z * offset.z;
            if (Mathf.Abs(offset.y) > HeightTolerance || horizontal > Radius * Radius)
                continue;
            float score = horizontal + offset.y * offset.y * 2f - (i == active ? SwitchMargin : 0f);
            if (score >= best) continue;
            nearest = i;
            best = score;
        }
        return nearest;
    }

    private void Open(int index)
    {
        active = index;
        SpiralBathhouseSteam.Shower shower = showers[index];
        stream.transform.position = shower.nozzle;
        splash.transform.position = shower.landing + Vector3.up * .045f;

        float distance = shower.nozzle.y - shower.landing.y;
        const float speed = SpiralBathhouseSteamEffects.ShowerStartSpeed;
        const float gravity = SpiralBathhouseSteamEffects.Gravity;
        float fallTime = (Mathf.Sqrt(speed * speed + 2f * gravity * distance) - speed) / gravity;
        var main = stream.main;
        main.startLifetime = fallTime;
        var streamEmission = stream.emission;
        streamEmission.rateOverTime = shower.rate;
        var splashEmission = splash.emission;
        splashEmission.rateOverTime = shower.rate * .31f;
        stream.Play(withChildren: false);
        splashAt = Time.time + fallTime;
    }

    internal void Close()
    {
        if (active < 0) return;
        // The particles already emitted keep falling in world space.
        stream.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
        splash.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
        active = -1;
        startedSplash = false;
    }
}
