using UnityEngine;

//持久淋浴水流
internal sealed class SpiralBathhouseShowerFlow
{
    private const float Radius = 2.35f;
    private const float HeightTolerance = .85f;
    private static readonly int WetPathCount = Shader.PropertyToID("_RunoffPathCount");
    private static readonly int WetPaths = Shader.PropertyToID("_RunoffPaths");

    private sealed class Station
    {
        internal float OpensAt = float.PositiveInfinity;
        internal float OpenedAt;
        internal float SplashAt;
        internal ParticleSystem Stream;
        internal ParticleSystem TreadSplash;
        internal ParticleSystem FloorSplash;
        internal SpiralBathhouseRunoff Runoff;
    }

    private readonly SpiralBathhouseSteam.Shower[] showers;
    private readonly Station[] stations;
    private readonly Transform root;
    private readonly Material sprayMaterial;
    private readonly MeshCollider treads;
    private readonly Renderer tiles;
    private readonly MaterialPropertyBlock wetFilm = new MaterialPropertyBlock();
    private readonly Vector4[] wetPaths = new Vector4[64];
    private int wetCount;
    private readonly float openDelay;

    internal SpiralBathhouseShowerFlow(Transform parent, Material material, SpiralBathhouseSteam.Shower[] showers,
        float openDelay, MeshCollider treads, Renderer tiles)
    {
        this.showers = showers;
        this.openDelay = openDelay;
        this.treads = treads;
        this.tiles = tiles;
        sprayMaterial = material;
        stations = new Station[showers.Length];
        for (int i = 0; i < stations.Length; i++) stations[i] = new Station();
        root = new GameObject("Persistent showers").transform;
        root.SetParent(parent, false);
    }

    internal void Update(Vector3? feet)
    {
        if (feet.HasValue)
        {
            int nearby = FindNearest(feet.Value);
            if (nearby >= 0 && float.IsPositiveInfinity(stations[nearby].OpensAt))
                stations[nearby].OpensAt = Time.time + openDelay;
        }
        for (int i = 0; i < stations.Length; i++)
        {
            var station = stations[i];
            if (Time.time < station.OpensAt) continue;
            if (!station.Stream) Open(i, station);
            if (Time.time >= station.SplashAt && !station.FloorSplash)
                UpdateRunoff(i, station);
        }
    }

    internal bool IsWetting(Bounds body)
    {
        for (int i = 0; i < stations.Length; i++)
        {
            var station = stations[i];
            if (!station.Stream) continue;
            if (station.Runoff != null && station.Runoff.Wets(body)) return true;
            var shower = showers[i];
            if (body.min.y >= shower.nozzle.y || body.max.y < shower.landing.y) continue;
            Vector3 offset = shower.nozzle - body.center;
            float horizontal = offset.x * offset.x + offset.z * offset.z;
            if (horizontal > 1f) continue;

            float minDrop = Mathf.Max(0f, shower.nozzle.y - body.max.y);
            float maxDrop = shower.nozzle.y - Mathf.Max(shower.landing.y, body.min.y);
            float flight = Mathf.Min(Time.time - station.OpenedAt, FallTime(maxDrop));
            if (flight < FallTime(minDrop)) continue;

            var shape = station.Stream.shape;
            float spread = shape.radius + SpiralBathhouseSteamEffects.ShowerStartSpeed * flight *
                Mathf.Sin(shape.angle * Mathf.Deg2Rad);
            float reach = spread + Mathf.Min(body.extents.x, body.extents.z);
            if (horizontal <= reach * reach) return true;
        }
        return false;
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
            float score = horizontal + offset.y * offset.y * 2f;
            if (score >= best) continue;
            nearest = i;
            best = score;
        }
        return nearest;
    }

    private void Open(int index, Station station)
    {
        var shower = showers[index];
        var stream = SpiralBathhouseSteamEffects.CreateShowerStream(root, sprayMaterial, index);
        stream.transform.position = shower.nozzle;
        float fallTime = FallTime(shower.nozzle.y - shower.landing.y);
        var main = stream.main;
        main.startLifetime = fallTime;
        var emission = stream.emission;
        emission.rateOverTime = shower.rate;
        stream.Play(withChildren: false);
        station.Stream = stream;
        station.OpenedAt = Time.time;
        station.SplashAt = Time.time + fallTime;
    }

    private void UpdateRunoff(int index, Station station)
    {
        var shower = showers[index];
        if (!station.TreadSplash)
        {
            station.TreadSplash = Splash(index, "Tread splash", shower.landing + Vector3.up * .045f, shower.rate * .22f);
            if (tiles && wetCount < wetPaths.Length)
            {
                var point = shower.landing;
                wetPaths[wetCount++] = new Vector4(point.x, point.y, point.z, index * .79f);
                tiles.GetPropertyBlock(wetFilm);
                wetFilm.SetVectorArray(WetPaths, wetPaths);
                wetFilm.SetInt(WetPathCount, wetCount);
                tiles.SetPropertyBlock(wetFilm);
            }
        }

        if (station.Runoff == null && treads && SpiralBathhouseRunoff.IsReady(station.SplashAt))
            station.Runoff = new SpiralBathhouseRunoff(root, sprayMaterial, treads, shower.landing, index);
        if (station.Runoff != null && Time.time >= station.Runoff.FloorImpactAt)
            station.FloorSplash = Splash(index, "Floor splash", station.Runoff.FirstImpact, 14f);
    }

    private ParticleSystem Splash(int index, string name, Vector3 position, float rate)
    {
        var splash = SpiralBathhouseSteamEffects.CreateShowerSplash(root, sprayMaterial, index, name);
        splash.transform.position = position;
        var emission = splash.emission;
        emission.rateOverTime = rate;
        splash.Play(withChildren: false);
        return splash;
    }

    private static float FallTime(float distance)
    {
        const float speed = SpiralBathhouseSteamEffects.ShowerStartSpeed;
        const float gravity = SpiralBathhouseSteamEffects.Gravity;
        return (Mathf.Sqrt(speed * speed + 2f * gravity * distance) - speed) / gravity;
    }

    internal void SetVisible(bool visible)
    {
        if (root.gameObject.activeSelf == visible) return;
        root.gameObject.SetActive(visible);
        if (tiles)
        {
            tiles.GetPropertyBlock(wetFilm);
            wetFilm.SetInt(WetPathCount, visible ? wetCount : 0);
            tiles.SetPropertyBlock(wetFilm);
        }
        if (!visible) return;
        foreach (var station in stations)
        {
            if (station.Stream) station.Stream.Play(withChildren: false);
            if (station.TreadSplash) station.TreadSplash.Play(withChildren: false);
            if (station.FloorSplash) station.FloorSplash.Play(withChildren: false);
            station.Runoff?.Resume();
        }
    }

}
