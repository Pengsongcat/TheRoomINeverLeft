using UnityEngine;

namespace TRINL.Lighting
{
    /// Remembers which ground has changed: from bare into flower field, or by the water from flowers into rocks and later back.
    /// Ground only turns where the flashlight is not shining, so nobody sees it happen:
    /// it has already changed when the light arrives.
    sealed class FlowerFieldBank
    {
        const float Cell = .1f;
        readonly int W, H, first; // columns before the first never change
        readonly byte[] turned;
        readonly float x0, z0, around, ragged; // corner; how far what stands here reaches to the side; how uneven the border is (metres)
        readonly Texture2D map;
        int count;

        public Texture Map => map;
        /// Left and near corner of the map, then one over its size.
        public Vector4 Place => new(x0, z0, 1f / (W * Cell), 1f / (H * Cell));
        public float Share => count / (float)((W - first) * H);

        /// The ground by the water. The first column stays flowers, and so does everything left of the map.
        public static FlowerFieldBank Water(float start) => new(new Rect(start - .7f, -FlowerFieldRocks.Length * .5f, 5.4f, FlowerFieldRocks.Length), 1, .34f, 0);
        /// All ground the light can reach from inside the room.
        public static FlowerFieldBank Room() => new(new Rect(-9, -9, 18, 18), 0, .45f, .9f);

        FlowerFieldBank(Rect place, int first, float around, float ragged)
        {
            x0 = place.x; z0 = place.y; this.first = first; this.around = around; this.ragged = ragged;
            W = Mathf.RoundToInt(place.width / Cell); H = Mathf.RoundToInt(place.height / Cell);
            turned = new byte[W * H];
            map = new Texture2D(W, H, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            Upload();
        }

        void Upload() { map.SetPixelData(turned, 0); map.Apply(false); }

        /// Whether the ground at this spot has changed.
        public bool At(float x, float z)
        {
            int cx = Mathf.FloorToInt((x - x0) / Cell), cz = Mathf.FloorToInt((z - z0) / Cell);
            return cx >= 0 && cx < W && cz >= 0 && cz < H && turned[cz * W + cx] > 0;
        }

        public void Clear()
        {
            if (count == 0) return;
            System.Array.Clear(turned, 0, turned.Length);
            count = 0;
            Upload();
        }

        /// Changes (or changes back) all ground that is outside the beam, or so far away that the light no longer shows it.
        public void Turn(bool change, Vector3 lamp, Vector3 dir, float halfAngle, float darkBeyond)
        {
            if (count == (change ? (W - first) * H : 0)) return;
            byte wanted = change ? (byte)255 : (byte)0;
            int before = count;
            for (int z = 0; z < H; z++)
                for (int x = first; x < W; x++)
                {
                    int i = z * W + x;
                    if (turned[i] == wanted) continue;
                    var to = new Vector3(x0 + (x + .5f) * Cell - lamp.x, 0, z0 + (z + .5f) * Cell - lamp.z);
                    if (to.x * to.x + to.z * to.z < darkBeyond * darkBeyond && Lit(to, lamp.y, dir, halfAngle, around + ragged * Mathf.Clamp01(Mathf.PerlinNoise(x * .23f, z * .23f) * 1.6f - .5f), .95f)) continue;
                    turned[i] = wanted;
                    count += change ? 1 : -1;
                }
            if (count != before) Upload();
        }

        // Whether the beam touches anything standing here: this wide around, from the ground up to this height
        public static bool Lit(Vector3 to, float lampHeight, Vector3 dir, float halfAngle, float around, float height)
        {
            for (float h = 0; h < height; h += .3f)
            {
                to.y = h - lampHeight;
                float far = to.magnitude;
                if (far <= around) return true;
                float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(to, dir) / far, -1, 1)) - Mathf.Asin(around / far);
                if (angle < halfAngle * Mathf.Deg2Rad) return true;
            }
            return false;
        }

        public void Release() { if (map) Object.Destroy(map); }
    }
}
