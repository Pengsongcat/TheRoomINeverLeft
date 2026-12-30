using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.ShadowStudies
{
    public sealed class ShadowStudy : MonoBehaviour
    {
        public enum Treatment { Original, Fragmented, Diffused, Textured }
        public Treatment style = Treatment.Textured;
        public Transform casters;
        public Renderer floor;
        public Material casterTemplate;
        [Range(0,1)] public float fragmentation = .40f;
        [Min(.01f)] public float fragmentScale = .18f;
        public int seed = 7;
        [Range(0,.12f)] public float softness = .021f;
        [Range(0,1)] public float density = .94f;
        [Range(0,.5f)] public float grain = .16f;
        [Range(0,.05f)] public float erosion = .004f;

        readonly Dictionary<Renderer, (Material[] materials, ShadowCastingMode mode, MaterialPropertyBlock block)> originals = new();
        Material mask, receiver;
        Material originalFloor;

        void OnEnable()
        {
            originalFloor = floor.sharedMaterial;
            floor.sharedMaterial = receiver = new Material(originalFloor);
            mask = new Material(casterTemplate);
            RefreshCasters();
            LateUpdate();
        }

        [ContextMenu("Refresh casters in Play Mode")]
        public void RefreshCasters()
        {
            if (!mask) return;
            RestoreCasters();
            foreach (var r in casters.GetComponentsInChildren<Renderer>(true))
            {
                if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                var previous = new MaterialPropertyBlock();
                r.GetPropertyBlock(previous);
                originals.Add(r, (r.sharedMaterials, r.shadowCastingMode, previous));
                // Separate repeated meshes without anchoring the mask to the moving light.
                var block = new MaterialPropertyBlock();
                block.SetVector("_Offset", casters.InverseTransformPoint(r.transform.position));
                r.SetPropertyBlock(block);
                var slots = new Material[mesh.subMeshCount];
                System.Array.Fill(slots, mask);
                r.sharedMaterials = slots;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        void LateUpdate()
        {
            bool textured = style == Treatment.Textured;
            mask.SetVector("_Cut", new Vector4(style == Treatment.Original ? 0 : fragmentation,
                1f / Mathf.Max(.01f, fragmentScale), seed, 0));
            receiver.SetVector("_Style", new Vector4(
                textured || style == Treatment.Diffused ? softness : 0,
                style == Treatment.Original ? 1 : density,
                textured ? grain : 0, textured ? erosion : 0));
        }

        void RestoreCasters()
        {
            foreach (var pair in originals)
            {
                if (!pair.Key) continue;
                pair.Key.sharedMaterials = pair.Value.materials;
                pair.Key.shadowCastingMode = pair.Value.mode;
                pair.Key.SetPropertyBlock(pair.Value.block.isEmpty ? null : pair.Value.block);
            }
            originals.Clear();
        }

        void OnDisable()
        {
            RestoreCasters();
            if (floor) floor.sharedMaterial = originalFloor;
            Destroy(mask);
            Destroy(receiver);
        }
    }
}
