using UnityEngine;

/// <summary>
/// The starting grid: an empty object whose CHILDREN are empty "slot" objects placed on the road
/// behind the start line. Slot 1 (the first child) is the player's; the AI rivals get the next
/// slots. Each slot's blue arrow (Z axis) must point in the driving direction.
/// </summary>
public class RaceStartGrid : MonoBehaviour
{
    public int SlotCount => transform.childCount;

    public Transform GetSlot(int index) => index < transform.childCount ? transform.GetChild(index) : null;

    /// <summary>Teleports a car onto a slot, standing still and facing the slot's direction.</summary>
    public bool PlaceCar(SimpleCarController car, int index)
    {
        Transform slot = GetSlot(index);
        if (slot == null || car == null) return false;

        Rigidbody rb = car.GetComponent<Rigidbody>();
        Vector3 pos = slot.position + Vector3.up * 0.5f; // just above the road, it drops into place

        // Help find badly placed slots: there must be road just below (or a little above) the slot.
        bool onRoad = false;
        float closest = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(slot.position + Vector3.up * 3f, Vector3.down, 8f))
        {
            if (hit.collider.isTrigger || hit.rigidbody != null) continue; // ignore cars and gates
            if (hit.distance >= closest) continue;                         // keep the highest surface
            closest = hit.distance;
            pos = hit.point + Vector3.up * 0.5f;
            onRoad = true;
        }
        if (!onRoad)
            Debug.LogWarning($"Start slot '{slot.name}' is not on a road (it's at {slot.position}). " +
                             "Move it onto the road in the Scene view.", slot);
        Quaternion rot = Quaternion.Euler(0f, slot.eulerAngles.y, 0f);
        car.transform.SetPositionAndRotation(pos, rot);
        if (rb != null)
        {
            rb.position = pos;
            rb.rotation = rot;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        return true;
    }

#if UNITY_EDITOR
    // Draws a car-sized box on every slot with its number, so it's easy to line them up.
    private void OnDrawGizmos()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform slot = transform.GetChild(i);
            Gizmos.matrix = Matrix4x4.TRS(slot.position, Quaternion.Euler(0f, slot.eulerAngles.y, 0f), Vector3.one);
            Gizmos.color = i == 0 ? new Color(0.2f, 1f, 0.3f, 0.5f) : new Color(1f, 0.6f, 0.1f, 0.5f);
            Gizmos.DrawCube(new Vector3(0f, 0.7f, 0f), new Vector3(2f, 1.4f, 4.5f));
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(new Vector3(0f, 0.7f, 0f), Vector3.forward * 4f);
            Gizmos.matrix = Matrix4x4.identity;
            UnityEditor.Handles.Label(slot.position + Vector3.up * 2.2f, i == 0 ? "1 (PLAYER)" : (i + 1).ToString());
        }
    }
#endif
}
