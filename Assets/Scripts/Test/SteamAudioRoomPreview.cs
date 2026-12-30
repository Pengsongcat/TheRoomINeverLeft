using UnityEngine;

// Editor preview of a Steam Audio room: child slabs show as a faint fill plus wire edges in the Scene view,
// and their renderers are hidden in Play Mode. Sound uses the exported geometry data, not these renderers.
public sealed class SteamAudioRoomPreview : MonoBehaviour
{
    [Tooltip("Color of the wire edges drawn around each slab in the Scene view.")]
    [SerializeField] Color _edgeColor = new Color(0.35f, 0.8f, 1f, 1f);

    void Awake()
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = _edgeColor;
        foreach (var f in GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Gizmos.matrix = f.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(f.sharedMesh.bounds.center, f.sharedMesh.bounds.size);
        }
    }
}
