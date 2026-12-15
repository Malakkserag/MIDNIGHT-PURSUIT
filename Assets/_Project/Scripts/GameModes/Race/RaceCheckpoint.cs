using UnityEngine;

/// <summary>
/// One gate of the race route. Put it on an object with a BoxCollider (the invisible
/// "doorway" cars drive through). The RaceRoute parent decides the order: the order of
/// the checkpoints in the Hierarchy is the order cars must pass them.
/// Tick "Is Finish Line" on the last one.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RaceCheckpoint : MonoBehaviour
{
    [Tooltip("Tick this on the finish line. It must be the LAST checkpoint in the route.")]
    [SerializeField] private bool isFinishLine;
    [Tooltip("Colour of the glowing gate posts.")]
    [SerializeField] private Color gateColor = new Color(0.2f, 0.9f, 1f);

    public bool IsFinishLine => isFinishLine;

    /// <summary>Position in the route (0 = first). Set by RaceRoute.</summary>
    public int Index { get; set; }

    private RaceRoute route;
    private Material gateMaterial;

    // Called by Unity when the component is first added: give it a sensible road-wide size.
    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(16f, 6f, 2f);
        box.center = new Vector3(0f, 3f, 0f);
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        route = GetComponentInParent<RaceRoute>();
        if (route == null) Debug.LogWarning($"Checkpoint '{name}' is not inside a RaceRoute object.", this);
        BuildGate();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (route == null || other.attachedRigidbody == null) return;
        SimpleCarController car = other.attachedRigidbody.GetComponent<SimpleCarController>();
        if (car != null) route.OnCarEntered(car, this);
    }

    /// <summary>Bright = the player's next checkpoint, dim = any other.</summary>
    public void SetHighlighted(bool on)
    {
        if (gateMaterial == null) return;
        Color c = on ? gateColor : gateColor * 0.25f;
        c.a = 1f;
        gateMaterial.SetColor("_BaseColor", c);
    }

    /// <summary>Builds two glowing posts and a banner across the top, sized to the trigger box.</summary>
    private void BuildGate()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;
        gateMaterial = new Material(shader);
        Color color = isFinishLine ? Color.white : gateColor;
        gateColor = color;
        gateMaterial.SetColor("_BaseColor", color);

        float halfWidth = box.size.x * 0.5f;
        float height = box.size.y;
        Vector3 bottom = box.center - new Vector3(0f, height * 0.5f, 0f);
        MakePart("Post L", bottom + new Vector3(-halfWidth, height * 0.5f, 0f), new Vector3(0.4f, height, 0.4f));
        MakePart("Post R", bottom + new Vector3(halfWidth, height * 0.5f, 0f), new Vector3(0.4f, height, 0.4f));
        MakePart("Banner", bottom + new Vector3(0f, height, 0f), new Vector3(box.size.x, 0.5f, 0.3f));
    }

    private void MakePart(string partName, Vector3 localPos, Vector3 localScale)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        Destroy(part.GetComponent<Collider>()); // visual only: cars must not crash into the gate
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().sharedMaterial = gateMaterial;
    }

#if UNITY_EDITOR
    // Shows the gate and its number in the Scene view, so it's easy to place.
    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = isFinishLine ? new Color(1f, 1f, 1f, 0.35f) : new Color(0.2f, 0.9f, 1f, 0.35f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(box.center, Vector3.forward * 4f); // driving direction (blue axis)
        Gizmos.matrix = Matrix4x4.identity;

        int number = transform.GetSiblingIndex() + 1;
        UnityEditor.Handles.Label(transform.position + Vector3.up * (box.size.y + 1f),
            isFinishLine ? "FINISH" : $"CP {number}");
    }
#endif
}
