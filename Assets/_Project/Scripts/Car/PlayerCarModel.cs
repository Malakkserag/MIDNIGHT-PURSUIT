using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts our own Blender-made sports car (Resources/Cars/PlayerCar) on the player's car.
/// - The old Asset Store model is only hidden (its renderers are switched off), so the car's
///   physics, collider, lights and scripts stay exactly the same.
/// - The model is turned to face forward automatically: the code compares where the headlight and
///   tail-light materials are, so it never matters which way Blender exported it.
/// - It is scaled to the length of the car's collider and placed on the collider's bottom.
/// - Each material gets its real look by NAME (glossy paint, glass, glowing lights...).
/// - The four wheels (separate objects "Wheel_..") spin with the car's speed.
/// RaceHUD adds this component automatically.
/// </summary>
public class PlayerCarModel : MonoBehaviour
{
    [SerializeField] private Color paintColor = new Color(0.05f, 0.22f, 0.95f);

    private SimpleCarController car;
    private readonly List<Transform> wheels = new List<Transform>();
    private float wheelRadius = 0.36f;
    private bool done;

    private void Update()
    {
        if (!done) TrySetup();
        if (car == null || wheels.Count == 0) return;

        // Spin: distance travelled / wheel radius = angle turned (in radians).
        float angle = car.ForwardSpeed * Time.deltaTime / wheelRadius * Mathf.Rad2Deg;
        foreach (Transform w in wheels) w.Rotate(car.transform.right, angle, Space.World);
    }

    private void TrySetup()
    {
        foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
            if (c.PlayerControlled && c.GetComponent<PoliceChaseAI>() == null) { car = c; break; }
        if (car == null) return;
        done = true;

        GameObject prefab = Resources.Load<GameObject>("Cars/PlayerCar");
        if (prefab == null) return;

        // Hide the old model (keep everything else).
        Transform oldModel = car.transform.Find("Model");
        if (oldModel != null)
            foreach (Renderer r in oldModel.GetComponentsInChildren<Renderer>()) r.enabled = false;

        GameObject model = Instantiate(prefab, car.transform, false);
        model.name = "BlenderModel";
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        ApplyMaterials(model);

        // Face forward: the headlights must be in front of the tail lights (car's +Z).
        if (FindMaterialCentre(model, "HeadLight", out Vector3 head) && FindMaterialCentre(model, "TailLight", out Vector3 tail)
            && head.z < tail.z)
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;

        // Fit to the collider: same length, sitting on its bottom, centred.
        BoxCollider box = car.GetComponent<BoxCollider>();
        Bounds b = LocalBounds(model);
        if (box != null && b.size.z > 0.01f)
        {
            float scale = box.size.z / b.size.z;
            model.transform.localScale *= scale;
            b = LocalBounds(model);
            Vector3 offset = new Vector3(box.center.x - b.center.x, (box.center.y - box.size.y / 2f) - b.min.y, box.center.z - b.center.z);
            model.transform.localPosition += offset;
            wheelRadius *= scale;
        }

        foreach (Transform t in model.GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("Wheel_")) wheels.Add(t);
    }

    /// <summary>Centre (in the car's local space) of the faces that use a material with this name.</summary>
    private bool FindMaterialCentre(GameObject model, string material, out Vector3 centre)
    {
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>())
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) continue;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length && i < f.sharedMesh.subMeshCount; i++)
            {
                if (mats[i] == null || !mats[i].name.StartsWith(material)) continue;
                Vector3 world = r.transform.TransformPoint(f.sharedMesh.GetSubMesh(i).bounds.center);
                centre = car.transform.InverseTransformPoint(world);
                return true;
            }
        }
        centre = Vector3.zero;
        return false;
    }

    /// <summary>Bounds of all the model's meshes, in the car's local space.</summary>
    private Bounds LocalBounds(GameObject model)
    {
        bool any = false;
        Bounds result = new Bounds();
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Bounds mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = car.transform.InverseTransformPoint(f.transform.TransformPoint(corner));
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    private void ApplyMaterials(GameObject model)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                var m = new Material(lit != null ? lit : mats[i].shader) { name = n };
                (Color color, float smooth, float metal, float glow) look =
                    n.StartsWith("Paint") ? (paintColor, 0.85f, 0.5f, 0f) :
                    n.StartsWith("Glass") ? (new Color(0.02f, 0.03f, 0.05f), 0.95f, 0.2f, 0f) :
                    n.StartsWith("Trim") ? (new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.3f, 0f) :
                    n.StartsWith("Tyre") ? (new Color(0.02f, 0.02f, 0.02f), 0.15f, 0f, 0f) :
                    n.StartsWith("Rim") ? (new Color(0.75f, 0.77f, 0.8f), 0.85f, 1f, 0f) :
                    n.StartsWith("HeadLight") ? (new Color(1f, 0.96f, 0.85f), 0.9f, 0f, 3f) :
                    n.StartsWith("TailLight") ? (new Color(1f, 0.05f, 0.05f), 0.9f, 0f, 3f) :
                    (new Color(0.3f, 0.3f, 0.32f), 0.5f, 0f, 0f);
                m.SetColor("_BaseColor", look.color);
                m.SetFloat("_Smoothness", look.smooth);
                m.SetFloat("_Metallic", look.metal);
                if (look.glow > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", look.color * look.glow);
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }
}
