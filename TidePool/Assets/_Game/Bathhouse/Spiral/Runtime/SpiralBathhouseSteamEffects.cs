using UnityEngine;
using UnityEngine.Rendering;
//粒子特效代码工厂
internal static class SpiralBathhouseSteamEffects
{
    internal const float Gravity = 8.5f;
    internal const float ShowerStartSpeed = 1.05f;

    internal static GameObject CreatePockets(Transform parent, Material steam, SpiralBathhouseSteam.Pocket[] pockets)
    {
        var root = new GameObject("Bathhouse atmospheric effects");
        root.transform.SetParent(parent, false);
        for (int i = 0; i < pockets.Length; i++)
            CreatePocket(root.transform, steam, pockets[i], i);
        return root;
    }

    internal static void CreateCeilingCloud(Transform parent, Material steam, Vector3 origin, float upperHeight)
    {
        CreatePocket(parent, steam, new SpiralBathhouseSteam.Pocket
        {
            position = origin + new Vector3(-.65f, upperHeight + 2.16f, .32f),
            spread = new Vector3(3.8f, .64f, 3.1f),
            size = new Vector2(1.8f, 3.8f),
            rate = 4.1f,
            opacity = .24f
        }, 65);
        CreatePocket(parent, steam, new SpiralBathhouseSteam.Pocket
        {
            position = origin + new Vector3(1.16f, upperHeight + 2.34f, -.68f),
            spread = new Vector3(2.9f, .42f, 2.72f),
            size = new Vector2(2.4f, 4.1f),
            rate = 3.4f,
            opacity = .20f
        }, 66);
    }

    private static void CreatePocket(Transform parent, Material material, SpiralBathhouseSteam.Pocket pocket, int index)
    {
        var system = NewSystem(parent, material, "Steam pocket " + (index + 1), pocket.position, 43 + index * 32);
        var main = system.main;
        main.maxParticles = 36;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.06f, .24f);
        main.startSize = new ParticleSystem.MinMaxCurve(pocket.size.x, pocket.size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.77f, .65f, .77f, pocket.opacity * .58f),
            new Color(.91f, .77f, .83f, pocket.opacity));

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = pocket.spread;
        var emission = system.emission;
        emission.rateOverTime = pocket.rate;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-.13f, .18f);
        velocity.y = new ParticleSystem.MinMaxCurve(.10f, .30f);
        velocity.z = new ParticleSystem.MinMaxCurve(-.15f, .15f);

        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .23f),
                new GradientAlphaKey(.68f, .62f), new GradientAlphaKey(0f, 1f) });
        var color = system.colorOverLifetime;
        color.enabled = true;
        color.color = fade;
        Start(system, 8f);
    }

    internal static ParticleSystem CreateShowerStream(Transform parent, Material material, int index)
    {
        var system = NewSystem(parent, material, $"Shower spray {index + 1:00}", parent.position, 221 + index * 17);
        system.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        var main = system.main;
        main.maxParticles = 140;
        main.startSpeed = ShowerStartSpeed;
        main.gravitySource = ParticleSystemGravitySource.Physics3D;
        main.gravityModifier = Gravity / Mathf.Abs(Physics.gravity.y);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(.012f, .027f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(.10f, .24f);
        main.startSizeZ = 1f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.79f, .72f, .81f, .20f),
            new Color(.96f, .88f, .94f, .43f));
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = .055f;
        system.gameObject.SetActive(true);
        return system;
    }

    internal static ParticleSystem CreateShowerSplash(Transform parent, Material material, int index, string label)
    {
        var system = NewSystem(parent, material, $"{label} {index + 1:00}", parent.position, 457 + index * 23);
        system.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
        var main = system.main;
        main.maxParticles = 26;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .23f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.27f, .65f);
        main.gravityModifier = .38f;
        main.startSize = new ParticleSystem.MinMaxCurve(.018f, .036f);
        main.startColor = new Color(.97f, .86f, .92f, .34f);
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 66f;
        shape.radius = .13f;
        system.gameObject.SetActive(true);
        return system;
    }

    internal static ParticleSystem CreateRunoffDroplets(Transform parent, Material material, Vector3 origin,
        Vector3 velocity, float lifetime, int seed)
    {
        var system = NewSystem(parent, material, "Runoff droplets " + seed, origin, seed);
        system.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.right);
        var main = system.main;
        main.startLifetime = lifetime;
        main.startSpeed = velocity.magnitude;
        main.gravitySource = ParticleSystemGravitySource.Physics3D;
        main.gravityModifier = Gravity / Mathf.Abs(Physics.gravity.y);
        main.startSize = new ParticleSystem.MinMaxCurve(.013f, .042f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.72f, .68f, .73f, .19f), new Color(.97f, .94f, .98f, .52f));
        main.maxParticles = 80;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .035f;
        shape.angle = 4.5f;
        var emission = system.emission;
        float rate = 18f + 6.5f * Mathf.Sin(seed);
        emission.rateOverTime = rate;
        var burst = new ParticleSystem.Burst(.14f, (short)2, (short)5, 8, .39f);
        burst.probability = .55f;
        emission.SetBursts(new[] { burst });
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .040f;
        renderer.lengthScale = 2.4f;
        system.gameObject.SetActive(true);
        system.Play(withChildren: false);
        return system;
    }

    internal static ParticleSystem NewSystem(Transform parent, Material material, string name, Vector3 position, int seed)
    {
        var node = new GameObject(name);
        node.SetActive(false);
        node.transform.SetParent(parent, false);
        node.transform.position = position;
        var system = node.AddComponent<ParticleSystem>();
        system.useAutoRandomSeed = false;
        system.randomSeed = (uint)seed;
        var main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var renderer = node.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        return system;
    }

    private static void Start(ParticleSystem system, float warmup)
    {
        system.gameObject.SetActive(true);
        system.Simulate(warmup, withChildren: false, restart: true);
        system.Play(withChildren: false);
    }
}
