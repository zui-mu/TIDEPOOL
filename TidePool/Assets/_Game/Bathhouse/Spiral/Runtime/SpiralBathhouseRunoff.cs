using UnityEngine;
//螺旋楼梯的台阶溢水效果
internal sealed class SpiralBathhouseRunoff
{
    private const float Gravity = SpiralBathhouseSteamEffects.Gravity;
    private const float SwellSeconds = .25f;

    private readonly struct Channel
    {
        private readonly Vector3 origin, velocity;
        private readonly float lifetime;
        private readonly ParticleSystem droplets;
        internal Vector3 End { get; }
        internal float Lifetime => lifetime;

        internal Channel(Transform root, Material material, int seed, Vector3 position, Vector3 initialVelocity, float floorY)
        {
            origin = position;
            velocity = initialVelocity;
            lifetime = FlightTime(origin.y - floorY, -velocity.y);
            End = origin + velocity * lifetime - Vector3.up * (.5f * Gravity * lifetime * lifetime);
            droplets = SpiralBathhouseSteamEffects.CreateRunoffDroplets(root, material, origin, velocity, lifetime, seed);
        }

        internal void Resume() => droplets.Play(withChildren: false);

        internal bool Wets(Bounds body, float elapsed)
        {
            if (body.min.y > origin.y || body.max.y < End.y) return false;
            float downward = -velocity.y;
            float entry = FlightTime(Mathf.Max(0f, origin.y - body.max.y), downward);
            float exit = Mathf.Min(Mathf.Min(lifetime, elapsed),
                FlightTime(Mathf.Max(0f, origin.y - body.min.y), downward));
            if (exit < entry) return false;

            Vector2 start = Horizontal(PositionAt(entry));
            Vector2 span = Horizontal(PositionAt(exit)) - start;
            Vector2 offset = Horizontal(body.center) - start;
            float fraction = span.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector2.Dot(offset, span) / span.sqrMagnitude) : 0f;
            float reach = Mathf.Min(body.extents.x, body.extents.z) + .072f + exit * .075f;
            return (offset - span * fraction).sqrMagnitude <= reach * reach;
        }

        private Vector3 PositionAt(float t) => origin + velocity * t - Vector3.up * (.5f * Gravity * t * t);
        private static Vector2 Horizontal(Vector3 v) => new Vector2(v.x, v.z);
        private static float FlightTime(float height, float speed) =>
            (Mathf.Sqrt(speed * speed + 2f * Gravity * height) - speed) / Gravity;
    }

    private readonly Channel[] channels;
    private readonly float beginsAt;
    internal Vector3 FirstImpact => channels[0].End;
    internal float FloorImpactAt { get; }

    internal SpiralBathhouseRunoff(Transform root, Material material, MeshCollider treads, Vector3 landing, int index)
    {
        beginsAt = Time.time;
        int count = 2 + index % 2;
        channels = new Channel[count];
        Vector3 outward = Vector3.ProjectOnPlane(landing - root.position, Vector3.up).normalized;
        Vector3 tangent = Vector3.Cross(Vector3.up, outward);
        for (int channel = 0; channel < count; channel++)
        {
            int seed = 143 + index * 29 + channel * 7;
            float spread = (channel - (count - 1) * .5f) * .19f + Mathf.Sin(seed) * .055f;
            Vector3 lip = FindLip(treads, landing + tangent * spread, outward);
            Vector3 origin = lip - outward * .13f - Vector3.up * .018f;
            float inwardSpeed = 1.05f + .27f * Mathf.Sin(seed * .63f);
            Vector3 velocity = -outward * inwardSpeed - Vector3.up * (.65f + .19f * channel);
            channels[channel] = new Channel(root, material, seed, origin, velocity, root.position.y + .042f);
        }
        FloorImpactAt = beginsAt + channels[0].Lifetime;
    }

    internal static bool IsReady(float splashAt) => Time.time >= splashAt + SwellSeconds;

    internal bool Wets(Bounds body)
    {
        float elapsed = Time.time - beginsAt;
        foreach (var channel in channels)
            if (channel.Wets(body, elapsed)) return true;
        return false;
    }

    internal void Resume()
    {
        foreach (var channel in channels) channel.Resume();
    }

    private static Vector3 FindLip(MeshCollider treads, Vector3 landing, Vector3 outward)
    {
        Vector3 last = landing;
        for (float distance = .1f; distance < 3.15f; distance += .055f)
        {
            Vector3 probe = landing - outward * distance + Vector3.up * .21f;
            if (!treads.Raycast(new Ray(probe, Vector3.down), out RaycastHit hit, .44f)) break;
            last = hit.point;
        }
        return last;
    }
}
