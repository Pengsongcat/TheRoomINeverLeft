using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace TRINL.Lighting
{
    /// Handles to drag the area in the Scene view, and a word about what the group costs.
    [CustomEditor(typeof(ShadowSpawner))]
    sealed class ShadowSpawnerEditor : Editor
    {
        readonly BoxBoundsHandle box = new() { axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Z };
        readonly SphereBoundsHandle circle = new() { axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Z };

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var s = (ShadowSpawner)target;
            var tris = new long[s.models.Length];
            for (int i = 0; i < tris.Length; i++)
                if (s.models[i].model)
                    foreach (var r in s.models[i].model.GetComponentsInChildren<Renderer>())
                    {
                        var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                        for (int k = 0; mesh && k < mesh.subMeshCount; k++) tris[i] += mesh.GetIndexCount(k) / 3;
                    }
            long all = 0;
            foreach (var spot in s.Spots) all += tris[spot.model];
            EditorGUILayout.Space();
            string text = $"{s.Spots.Count} shadows, {all / 1000:N0}k triangles together.";
            if (s.Spots.Count < s.amount && s.Spots.Count > 0) text += $" There is no room for all {s.amount} at this spacing.";
            bool heavy = all > ShadowSpawner.ManyTriangles;
            if (heavy) text += " That is a lot: use simpler models or fewer of them.";
            if (s.Spots.Count == 0) text = "Add a model to see where the shadows will stand.";
            EditorGUILayout.HelpBox(text, heavy ? MessageType.Warning : MessageType.Info);
        }

        void OnSceneGUI()
        {
            var s = (ShadowSpawner)target;
            var at = new Vector3(s.transform.position.x, 0, s.transform.position.z);
            using (new Handles.DrawingScope(Color.white, Matrix4x4.TRS(at, Quaternion.Euler(0, s.transform.eulerAngles.y, 0), Vector3.one)))
            {
                bool round = s.shape == ShadowSpawner.Shape.Circle;
                PrimitiveBoundsHandle handle = round ? circle : box;
                handle.center = Vector3.zero;
                box.size = new Vector3(s.area.x, 0, s.area.y);
                circle.radius = s.area.x * .5f;
                EditorGUI.BeginChangeCheck();
                handle.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return;
                Undo.RecordObjects(new Object[] { s, s.transform }, "Change shadow area");
                s.area = round ? new Vector2(circle.radius * 2, s.area.y) : new Vector2(Mathf.Max(.1f, box.size.x), Mathf.Max(.1f, box.size.z));
                s.transform.position += Handles.matrix.MultiplyVector(handle.center); // the opposite side stays where it is
                s.Refit();
            }
        }
    }
}
