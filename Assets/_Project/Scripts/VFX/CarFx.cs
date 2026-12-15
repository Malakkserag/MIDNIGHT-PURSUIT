using UnityEngine;

/// <summary>The effects attached to one car (see CarEffects).</summary>
public class CarFx : MonoBehaviour
{
    private SimpleCarController car;
    private Rigidbody rb;
    private TrailRenderer[] skids = new TrailRenderer[0];
    private ParticleSystem[] smoke = new ParticleSystem[0];
    private ParticleSystem flame;
    private Light flameLight, redGlow, blueGlow;

    public void Setup(SimpleCarController c)
    {
        car = c;
        rb = c.GetComponent<Rigidbody>();
        bool police = c.GetComponent<PoliceChaseAI>() != null;
        var root = new GameObject("CarFX").transform;
        root.SetParent(c.transform, false);

        BoxCollider box = c.GetComponent<BoxCollider>();
        Vector3 size = box != null ? box.size : new Vector3(1.9f, 1.3f, 4.4f);
        Vector3 ctr = box != null ? box.center : new Vector3(0f, 0.65f, 0f);
        float ground = ctr.y - size.y / 2f + 0.03f;
        float rearZ = ctr.z - size.z / 2f + 0.75f;
        float sideX = size.x / 2f - 0.25f;

        skids = new TrailRenderer[2];
        smoke = new ParticleSystem[2];
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -sideX : sideX;
            var s = new GameObject("Skid").transform;
            s.SetParent(root, false);
            s.localPosition = new Vector3(x, ground, rearZ);
            s.localRotation = Quaternion.Euler(90f, 0f, 0f); // trail lies flat on the road
            var tr = s.gameObject.AddComponent<TrailRenderer>();
            tr.sharedMaterial = CarEffects.SkidMat;
            tr.time = 5f;
            tr.widthMultiplier = 0.28f;
            tr.minVertexDistance = 0.25f;
            tr.alignment = LineAlignment.TransformZ;
            tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.colorGradient = Fade(new Color(0f, 0f, 0f, 0.7f));
            skids[i] = tr;

            smoke[i] = MakeSmoke(root, new Vector3(x, ground + 0.2f, rearZ));
        }

        if (!police)
        {
            Vector3 exhaust = new Vector3(0f, ground + 0.28f, ctr.z - size.z / 2f - 0.05f);
            flame = MakeFlame(root, exhaust);
            flameLight = new GameObject("NitroLight").AddComponent<Light>();
            flameLight.transform.SetParent(root, false);
            flameLight.transform.localPosition = exhaust - Vector3.forward * 0.6f;
            flameLight.type = LightType.Point;
            flameLight.color = new Color(1f, 0.5f, 0.15f);
            flameLight.range = 7f;
            flameLight.intensity = 0f;
        }
        else
        {
            // Police glow on the road: low red and blue lights on each side, flashing alternately.
            redGlow = GlowLight(root, new Vector3(-size.x * 0.6f, 0.4f, ctr.z), new Color(1f, 0.1f, 0.1f));
            blueGlow = GlowLight(root, new Vector3(size.x * 0.6f, 0.4f, ctr.z), new Color(0.15f, 0.35f, 1f));
        }
    }

    private static Light GlowLight(Transform root, Vector3 pos, Color c)
    {
        var l = new GameObject("PoliceGlow").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.range = 9f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        return l;
    }

    private static Gradient Fade(Color c)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    private static ParticleSystem MakeSmoke(Transform root, Vector3 pos)
    {
        var go = new GameObject("TyreSmoke");
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startColor = new Color(0.85f, 0.85f, 0.9f, 0.35f);
        main.maxParticles = 300;
        main.gravityModifier = -0.05f; // drifts up slowly
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f)); // puffs grow
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(new Color(0.85f, 0.85f, 0.9f, 1f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = CarEffects.SmokeMat;
        ps.Play();
        return ps;
    }

    private static ParticleSystem MakeFlame(Transform root, Vector3 pos)
    {
        var go = new GameObject("NitroFlame");
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.LookRotation(Vector3.back); // shoots out of the back
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.06f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.5f, 0.75f, 1f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.35f),
                          new GradientColorKey(new Color(1f, 0.2f, 0.05f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g; // hot blue core → orange → red, fading out
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = CarEffects.FlameMat;
        ps.Play();
        return ps;
    }

    private void Update()
    {
        if (car == null || rb == null) return;
        bool playing = GameState.IsPlaying;
        Vector3 v = rb.linearVelocity;
        float speed = v.magnitude;
        float sideways = Mathf.Abs(Vector3.Dot(v, car.transform.right));
        float forward = car.ForwardSpeed;

        // Sliding: drifting with the handbrake, skidding sideways, or braking hard at speed.
        float slide = 0f;
        if (car.IsGrounded && playing)
        {
            slide = Mathf.InverseLerp(3f, 12f, sideways);
            if (car.Handbrake && speed > 8f) slide = Mathf.Max(slide, 0.8f);
            if (car.Throttle < -0.5f && forward > 15f) slide = Mathf.Max(slide, 0.6f);
        }
        bool skidding = slide > 0.15f;
        foreach (TrailRenderer t in skids) if (t != null) t.emitting = skidding;
        foreach (ParticleSystem p in smoke)
        {
            if (p == null) continue;
            var em = p.emission;
            em.rateOverTime = skidding ? 60f * slide : 0f;
        }

        if (flame != null)
        {
            bool boosting = car.Boosting && playing;
            var em = flame.emission;
            em.rateOverTime = boosting ? 220f : 0f;
            flameLight.intensity = boosting ? 3f + Random.Range(-1f, 1f) : 0f; // flicker
        }

        if (redGlow != null)
        {
            bool red = Mathf.Repeat(Time.time * 6f, 2f) < 1f;
            float on = playing ? 4f : 0f;
            redGlow.intensity = red ? on : 0f;
            blueGlow.intensity = red ? 0f : on;
        }
    }
}
