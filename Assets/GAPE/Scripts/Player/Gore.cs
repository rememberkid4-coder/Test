using UnityEngine;

namespace Gape
{
    /// Blood: a world-space particle spray whose droplets fall, hit the ground and bark, and stay a while.
    public class Gore : MonoBehaviour
    {
        public static Gore I;
        public Material BloodMat;
        ParticleSystem ps;

        void Awake()
        {
            I = this;
            var go = new GameObject("BloodSpray"); go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f); main.gravityModifier = 1f; main.maxParticles = 3000;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.018f); main.startColor = new Color(0.33f, 0.01f, 0.01f, 1);
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 1f; col.bounce = 0f; col.lifetimeLoss = 0f; col.quality = ParticleSystemCollisionQuality.Low; col.collidesWith = EnvPhysics.Mask | 1;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = BloodMat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void Spray(Vector3 p, Vector3 n, int count, float speed = 1.6f)
        {
            if (!I || !I.ps || !U.Finite(p)) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p + n * 0.05f + Random.insideUnitSphere * 0.04f;
                ep.velocity = (new Vector3(U.R(-1, 1), U.R(-0.2f, 1.4f), U.R(-1, 1)) * U.R(0.4f, 1.2f) + n * U.R(0.3f, 1.6f)) * speed;
                I.ps.Emit(ep, 1);
            }
        }
    }
}
