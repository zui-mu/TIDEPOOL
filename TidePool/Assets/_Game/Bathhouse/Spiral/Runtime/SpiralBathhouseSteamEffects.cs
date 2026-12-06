using UnityEngine;
using UnityEngine.Rendering;

internal static class SpiralBathhouseSteamEffects
{
    private const float Gravity = 8.5f;

    internal static GameObject Create(Transform parent, Material steam, Material water,
        SpiralBathhouseSteam.Pocket[] pockets, SpiralBathhouseSteam.Shower[] showers)
    {
        var root = new GameObject("Bathhouse atmospheric effects");
        root.transform.SetParent(parent, false);
        for (int i = 0; i < pockets.Length; i++)
            CreatePocket(root.transform, steam, pockets[i], i);
        for (int i = 0; i < showers.Length; i++)
        {
            CreateShower(root.transform, water, showers[i], i);
            CreateSplash(root.transform, water, showers[i], i);
        }
        return root;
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

    private static void CreateShower(Transform parent, Material material, SpiralBathhouseSteam.Shower shower, int index)
    {
        var system = NewSystem(parent, material, "Running shower " + (index + 1), shower.nozzle, 221 + index * 29);
        system.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        var main = system.main;
        main.maxParticles = 140;
        float distance = shower.nozzle.y - shower.landing.y;
        const float startSpeed = 1.05f;
        float fallTime = (Mathf.Sqrt(startSpeed * startSpeed + 2f * Gravity * distance) - startSpeed) / Gravity;
        main.startLifetime = fallTime;
        main.startSpeed = startSpeed;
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
        var emission = system.emission;
        emission.rateOverTime = shower.rate;
        Start(system, fallTime);
    }

    private static void CreateSplash(Transform parent, Material material, SpiralBathhouseSteam.Shower shower, int index)
    {
        var system = NewSystem(parent, material, "Shower splash " + (index + 1),
            shower.landing + Vector3.up * .045f, 457 + index * 43);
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
        var emission = system.emission;
        emission.rateOverTime = shower.rate * .31f;
        Start(system, .23f);
    }

    private static ParticleSystem NewSystem(Transform parent, Material material, string name, Vector3 position, int seed)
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
