using UnityEngine;
using UnityEngine.Rendering;

//天花板上生成并控制雨
namespace TidePool.Bathhouse
{
    //搭建泪雨粒子系统
    internal sealed class BathhouseCeilingTears
    {
        private readonly ParticleSystem drops;
        private readonly Material material;

        internal BathhouseCeilingTears(Transform floor, Vector3 cloud, Transform tear)
        {
            material = new Material(tear.GetComponent<MeshRenderer>().sharedMaterial) { name = "Crystal ceiling tears" };
            material.SetColor("_GlowColor", new Color(1.7f, 2.55f, 3.4f));
            material.SetFloat("_Crystal", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_DepthWrite", 0f);
            material.renderQueue = (int)RenderQueue.Transparent + 12;

            drops = SpiralBathhouseSteamEffects.NewSystem(floor, material, "Ceiling tear rain", cloud, 1463);
            drops.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var main = drops.main;
            const float speed = .63f;
            float height = cloud.y - floor.position.y;
            float gravity = SpiralBathhouseSteamEffects.Gravity;
            main.startLifetime = (Mathf.Sqrt(speed * speed + 2f * gravity * height) - speed) / gravity;
            main.gravitySource = ParticleSystemGravitySource.Physics3D;
            main.gravityModifier = gravity / Mathf.Abs(Physics.gravity.y);
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startSize = new ParticleSystem.MinMaxCurve(.060f, .145f);
            main.startSpeed = speed;
            main.maxParticles = 96;
            var shape = drops.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.15f;
            var renderer = drops.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = tear.GetComponent<MeshFilter>().sharedMesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            drops.gameObject.SetActive(true);
        }

        //动态调节雨势
        internal void SetRain(int hitEyes, bool finale)
        {
            float rate = hitEyes > 0 ? 1.2f + hitEyes * 2.75f : finale ? 2f : 0f;
            var emission = drops.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !drops.isPlaying) drops.Play(withChildren: false);
        }

        internal void Dispose()
        {
            if (drops) Object.Destroy(drops.gameObject);
            if (material) Object.Destroy(material);
        }
    }
}
