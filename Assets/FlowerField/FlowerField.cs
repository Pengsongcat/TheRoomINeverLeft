using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;

namespace TRINL.Lighting
{
    /// Real-time shadows of a flower field on the ground, lit only by the visitor's flashlight.
    /// Nothing but the shadow is ever drawn: the plants are built when Play starts and stay invisible.
    /// The field is a 4 x 4 m patch repeated without end, so it has no visible edge.
    public sealed class FlowerField : MonoBehaviour
    {
        [Tooltip("Position and direction of the flashlight in the visitor's hand.")]
        public Transform flashlight;
        [Tooltip("The visitor's head; only its position on the floor is used.")]
        public Transform visitor;
        public Shader shadowShader;

        [Header("Field (read when Play starts)")]
        [Range(10, 80)] public float flowersPerSquareMetre = 50;
        [Range(0, 20)] public float grassPerSquareMetre = 12;
        [Range(0, 3)] public float rapeseedPerSquareMetre = .8f;
        public int seed = 11;

        [Header("Field")]
        [Tooltip("Flowers stand up to about this far from the visitor (metres).")]
        [Range(1, 5)] public float flowerDistance = 3.4f;
        [Range(0, .3f)] public float wind = .09f;
        [Range(0, .06f)] public float unevenGround = .03f;

        [Header("Opening (bare ground until the insects are heard)")]
        [Tooltip("Sound time in seconds from which the field slowly fades in and gets denser, together with the insects. 0: the field is there from the start.")]
        public float fieldComes = 4;
        [Tooltip("Seconds until the whole field is there and the insects are at full volume.")]
        [Range(1, 20)] public float fieldGrows = 12;

        [Header("End (bare ground again)")]
        [Tooltip("Sound time in seconds from which the field slowly thins out and fades, in the light as well: just after \"I never wanted to come back\". 0: the field stays.")]
        public float fieldGoes = 78.8f;
        [Tooltip("Seconds until the last flower has faded.")]
        [Range(1, 40)] public float fieldFades = 15;

        [Header("Trees where the birds sing (left side, gone before the rocks)")]
        [Tooltip("Sound time in seconds from which the trees come: just before the first birdsong. Outside the light they are simply there, in the light they grow.")]
        public float treesCome = 19.5f;
        [Tooltip("Sound time in seconds from which every tree outside the light is gone again and those in the light shrink back. No rock appears before the last tree has gone.")]
        public float treesGo = 34;
        [Tooltip("Seconds a tree in the light takes to grow.")]
        [Range(1, 12)] public float treeGrows = 6;
        [Tooltip("Seconds a tree in the light takes to shrink back.")]
        [Range(.5f, 8)] public float treeShrinks = 3.5f;
        [Tooltip("Softest edge of a tree's shadow close to the visitor (metres); farther trees are softer still.")]
        [Range(0, .3f)] public float treeSoftness = .006f;
        [Tooltip("How fast a tree's shadow blurs with distance from the flashlight: crisp leaves close by, soft spots of light farther away.")]
        [Range(0, 3)] public float treeBlurWithDistance = 1.6f;

        [Header("Rocks by the water (+x side, only after the water is heard)")]
        [Tooltip("The scene's sound. The rocks wait for the water clip on it.")]
        public PlayableDirector sound;
        public string waterTrack = "Wwise New - River";
        [Tooltip("Seconds after the water starts before ground outside the light turns into rocks.")]
        public float rocksWait = 1;
        [Tooltip("Seconds after the water begins to fade out before ground outside the light turns back into flowers.")]
        public float flowersReturnWait = 0;
        [Tooltip("Where the bank starts, in metres to the right of the room's centre (read when Play starts).")]
        public float bank = .9f;
        [Range(0, 2)] public float rockAmount = 1;
        [Tooltip("Beyond this distance the flashlight is too weak to show the ground changing (metres).")]
        [Range(2, 6)] public float darkBeyond = 4;

        [Tooltip("Softest edge of a rock's shadow close to the visitor (metres); farther rocks are softer still.")]
        [Range(0, .3f)] public float rockSoftness = .022f;

        [Tooltip("How fast a rock's shadow blurs with distance from the flashlight.")]
        [Range(0, 2)] public float rockBlurWithDistance = 1;
        [Tooltip("How dark the stones on the ground are. The stones lying on top are always almost black, so below 1 you can see which lies in front.")]
        [Range(.4f, 1)] public float rockDarkness = .975f;

        [Header("Car driving by (a blurry block, only seen where the flashlight shines)")]
        [Tooltip("Sound time in seconds when the middle of the car crosses the middle of the room: the loudest moment of the car in the sound, where it goes from the left ear to the right. 0: no car.")]
        public float carPasses = 49.45f;
        [Tooltip("Length and width of the car (metres).")]
        public Vector2 carSize = new(4.5f, 1.8f);
        [Tooltip("How far in front of the room's centre it crosses (metres). The front third of the room is .83 to 2.5.")]
        [Range(-2.5f, 2.5f)] public float carAhead = 1.67f;
        [Tooltip("Metres per second, from left to right; negative drives from right to left. 3 lets it cross the room for as long as the car is heard.")]
        [Range(-15, 15)] public float carSpeed = 3;
        [Tooltip("How much its road is turned against the front wall (degrees).")]
        [Range(-45, 45)] public float carTurn = 8;
        [Tooltip("How far the block leans: metres its far side is ahead of its near side, for each metre of width.")]
        [Range(-1.5f, 1.5f)] public float carSkew = .55f;
        [Tooltip("Width of its soft edge close to the flashlight (metres); it gets softer farther away.")]
        [Range(.02f, 1)] public float carBlur = .13f;
        [Range(0, 1)] public float carDarkness = .97f;

        [Header("Path to the narrator (each time she stops)")]
        [Tooltip("Off: there is never a path, whatever is set below.")]
        public bool pathToNarrator = false;
        [Tooltip("While she stands, a visitor farther than this from her (metres) for the seconds below gets a path: plants and stones go down from the visitor to her. Once for each stop; it stays as it is until she walks again.")]
        [Range(.3f, 5)] public float nearHer = 1;
        [Tooltip("Seconds the visitor must stay that far away, counted from when she stops, before the path opens.")]
        [Range(0, 20)] public float farFor = 3;
        [Tooltip("Seconds the path takes to open.")]
        [Range(.2f, 8)] public float roadOpens = 5;
        [Tooltip("Seconds until everything stands again once she walks on.")]
        [Range(.2f, 30)] public float traceFades = 7;
        [Tooltip("Width of the path (metres).")]
        [Range(.1f, 1.5f)] public float traceWidth = .7f;

        [Header("Shadow")]
        [Tooltip("1 is the look chosen in the videos.")]
        [Range(.2f, 3)] public float blur = 1;
        [Tooltip("How fast the blur grows with distance from the flashlight.")]
        [Range(0, 1.5f)] public float blurWithDistance = .75f;
        [Tooltip("How much light the front flowers take from everything behind them.")]
        [Range(0, 2)] public float blocking = .6f;
        [Tooltip("How fast shadows melt into the darkness around them with distance from the flashlight. 0: they keep their contrast, .17 the chosen look, 1 strong.")]
        [Range(0, 2)] public float paleWithDistance = .17f;
        [Tooltip("Centre-to-edge steepness of each shadow.")]
        [Range(.1f, 6)] public float steepness = 3;

        [Header("Flashlight")]
        [Range(1, 20)] public float hotCentre = 8.5f;
        [Range(5, 45)] public float beamHalfAngle = 25;
        [Range(.1f, 3)] public float brightness = .85f;
        [Range(3, 6.2f)] public float reach = 6.2f;

        [Header("Quality")]
        public int plantMap = 3072;
        public int groundMap = 1024;
        [Range(16, 96)] public int findSamples = 48;
        [Range(16, 128)] public int blurSamples = 64;
        [Tooltip("Smooths away the grain that would crawl while the visitor moves. 0: off, 1 the chosen look, higher is calmer but softer.")]
        [Range(0, 2)] public float calm = 1;

        const int Tile = 4; // metres
        const float Half = 3.6f;
        readonly Mesh[] grass = new Mesh[Tile * Tile], flowers = new Mesh[Tile * Tile];
        Mesh[] rocks = new Mesh[0];
        FlowerFieldBank turned, grown;
        FlowerFieldTrees trees;
        float afterSound; // seconds since the sound ended
        double soundTime, treeTime, waterStarts = double.MaxValue, waterLeaves = double.MaxValue;
        readonly Vector4[] trace = new Vector4[2]; // both ends of the road
        Transform narrator;
        Vector2 stop; // where she stands
        const float Stopped = 1; // seconds without a step
        float roadTime, stood, far; // seconds she has been standing, and the visitor has been away from her meanwhile
        /// Whether a path leads to the narrator now.
        public bool RoadOpen { get; private set; }
        public RenderTexture RoadMap => path;
        Material mat;
        RenderTexture depth, upper, raw, smooth, lit, path, pathNext;
        CommandBuffer cmd;
        public RenderTexture Light => lit;
        public int Triangles { get; private set; }
        /// Share of the ground by the water that is rocks: 0 before the water is heard and after it has gone.
        public float Rocks { get; private set; }

        /// Share of the ground where the field has grown.
        public float Grown => grown == null ? 0 : grown.Share;

        /// Time of the scene's sound; once it has ended, its last moment.
        public double SoundTime => soundTime;
        /// How far the field has faded at the end: 0 all there, 1 gone. Goes on after the sound has ended.
        public float Fading => fieldGoes > 0 && soundTime >= fieldGoes ? Mathf.Clamp01(((float)(soundTime - fieldGoes) + afterSound) / fieldFades) : 0;
        public bool FieldGone => Fading >= 1;
        /// How far the field has faded in at the start: 0 bare ground, 1 all there. The insects follow it.
        public float Coming => !sound || fieldComes <= 0 ? 1 : Mathf.Clamp01((float)(soundTime - fieldComes) / fieldGrows);
        float Missing => Coming < 1 ? 1 - Coming : Fading;
        float Thinned => Mathf.Pow(Missing, 1.6f); // the first and the last flowers are seen for longer

        /// What the ground is at this spot, for the debug map.
        public enum Ground { Bare, Flowers, Rocks }
        public Ground GroundAt(float x, float z) => turned != null && x > bank && turned.At(x, z) ? Ground.Rocks : grown != null && grown.At(x, z) && (Missing <= 0 || Mathf.Repeat(Mathf.Sin(Mathf.Floor(x * 5) * 127.1f + Mathf.Floor(z * 5) * 311.7f) * 43758.5f, 1) > Thinned) ? Ground.Flowers : Ground.Bare;
        /// Where tree i stands, or nothing while it is not there.
        public Vector2? TreeAt(int i) => trees != null && trees[i] ? FlowerFieldTrees.At(i) : null;
        public const int MostTrees = FlowerFieldTrees.Length;

        /// Middle of the car on the floor.
        public Vector2 Car => new Vector2(0, carAhead) + CarWay * (carSpeed * (float)(soundTime - carPasses));
        Vector2 CarWay => new(Mathf.Cos(carTurn * Mathf.Deg2Rad), Mathf.Sin(carTurn * Mathf.Deg2Rad));
        /// Whether the car is close enough to be seen.
        public bool CarHere => carPasses > 0 && Mathf.Abs(carSpeed * (float)(soundTime - carPasses)) < 2.5f + reach + carSize.x;

        /// How many trees are standing now.
        public int Trees => trees == null ? 0 : trees.Count;

        void OnEnable()
        {
            mat = new Material(shadowShader);
            cmd = new CommandBuffer { name = "Flower field plants" };
            depth = Target(plantMap, RenderTextureFormat.RFloat, FilterMode.Point);
            upper = Target(plantMap * 2 / 3, RenderTextureFormat.RFloat, FilterMode.Point);
            raw = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            smooth = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            lit = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            path = Target(256, RenderTextureFormat.RHalf, FilterMode.Bilinear);
            pathNext = Target(256, RenderTextureFormat.RHalf, FilterMode.Bilinear);
            Wipe(path);
            roadTime = stood = far = 0;
            new FlowerFieldPlants(seed, Tile).Build(flowersPerSquareMetre, grassPerSquareMetre, rapeseedPerSquareMetre, grass, flowers);
            rocks = new FlowerFieldRocks(seed + 101).Build(bank, rockAmount);
            turned = FlowerFieldBank.Water(bank);
            grown = FlowerFieldBank.Room();
            trees = new FlowerFieldTrees(seed + 202);
            soundTime = 0;
            RoadOpen = false;
            narrator = null;
            if (sound) foreach (var t in sound.GetComponentsInChildren<Transform>(true)) if (t.name == "Narrator Audio") narrator = t;
            waterStarts = double.MaxValue;
            waterLeaves = double.MaxValue;
            if (sound && sound.playableAsset is TimelineAsset timeline)
                foreach (var track in timeline.GetOutputTracks())
                    if (track.name == waterTrack && !track.muted) foreach (var clip in track.GetClips())
                        {
                            waterStarts = System.Math.Min(waterStarts, clip.start);
                            waterLeaves = clip.end - clip.easeOutDuration;
                        }
        }

        void OnDisable()
        {
            foreach (var t in new[] { depth, upper, raw, smooth, lit, path, pathNext }) if (t) { t.Release(); Destroy(t); }
            foreach (var set in new[] { grass, flowers, rocks }) foreach (var m in set) if (m) Destroy(m);
            turned?.Release();
            grown?.Release();
            trees?.Release();
            if (mat) Destroy(mat);
            cmd?.Release();
            Shader.SetGlobalTexture("_FieldLight", Texture2D.blackTexture);
        }

        static RenderTexture Target(int size, RenderTextureFormat format, FilterMode filter)
        {
            var t = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            t.Create();
            return t;
        }

        // After the visitor has moved this frame
        void LateUpdate()
        {
            afterSound = sound && sound.state != PlayState.Playing && fieldGoes > 0 && soundTime >= fieldGoes ? afterSound + Time.deltaTime : 0;
            Refresh();
        }

        public void Refresh()
        {
            Vector3 hand = flashlight.position, dir = flashlight.forward;
            var body = new Vector2(visitor.position.x, visitor.position.z);
            hand.y = Mathf.Max(hand.y, .3f);
            dir.y = Mathf.Min(dir.y, -.08f); // the light always meets the ground somewhere
            dir.Normalize();
            var flat = new Vector2(dir.x, dir.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;

            // Flat angle the beam covers. Pointing steeply down, it lights the ground all around.
            float level = Mathf.Sqrt(1 - dir.y * dir.y), open = Mathf.Sin((beamHalfAngle + 1) * Mathf.Deg2Rad);
            float half = open < level * .98f ? Mathf.Asin(open / level) * Mathf.Rad2Deg + 3 : 180;
            float ahead = Mathf.Lerp(3.1f, .5f, Mathf.InverseLerp(.75f, .97f, -dir.y));

            float px = 2 * Half / groundMap;
            var centre = new Vector2(hand.x, hand.z) + flat * ahead;
            centre = new Vector2(Mathf.Round(centre.x / px) * px, Mathf.Round(centre.y / px) * px); // whole steps, so shadows do not shimmer
            const float mapWidth = 2 * Half + 1;

            mat.SetVector("_Lamp", new Vector4(hand.x, hand.y, hand.z, .03f));
            mat.SetVector("_Map", new Vector4(centre.x, centre.y, mapWidth, 1f / plantMap));
            mat.SetVector("_View", new Vector4(centre.x, centre.y, Half, Half));
            mat.SetVector("_Walk", body);
            mat.SetVector("_Ground", new Vector4(unevenGround, .8f, 0, 0));
            mat.SetVector("_Wind", new Vector4(wind * .94f, wind * .39f, Time.time, 0));
            mat.SetVector("_Wedge", new Vector4(flat.x, flat.y, Mathf.Cos(half * Mathf.Deg2Rad), reach + .5f));
            mat.SetVector("_Flowers", new Vector4(flowerDistance - .4f, flowerDistance + .4f, 0, 0));
            mat.SetVector("_Blur", new Vector4(8 * blur, .7f, .6f * blur, .016f * blur));
            mat.SetVector("_BlurFar", new Vector4(1, blurWithDistance, 8, 0));
            mat.SetVector("_Taps", new Vector4(findSamples, blurSamples, 0, 0));
            mat.SetFloat("_Smooth", .2f + .05f * calm);
            mat.SetFloat("_Least", 1.5f + .7f * calm);
            mat.SetVector("_Grain", new Vector4(Mathf.Repeat(Mathf.Round(centre.x / px), 4096), Mathf.Repeat(Mathf.Round(centre.y / px), 4096), 0, 0));
            var aim = hand + dir * (hand.y / -dir.y);
            mat.SetVector("_Aim", new Vector4(aim.x, aim.y, aim.z, brightness));
            mat.SetVector("_Torch", new Vector4(hotCentre, beamHalfAngle, .15f, 0));
            mat.SetVector("_Reach", new Vector4(reach * .48f, reach, .15f, 2.2f));
            mat.SetVector("_Shade", new Vector4(blocking, 1.8f, 4, Mathf.Min(steepness, .6f)));
            mat.SetFloat("_Steep", steepness);
            mat.SetFloat("_Pale", paleWithDistance);

            // Once the sound has ended, its last moment counts: what was coming or going goes on outside the light
            if (sound && sound.state == PlayState.Playing) soundTime = sound.time;
            if (Coming <= 0 || FieldGone) grown.Clear();
            else grown.Turn(true, hand, dir, 0, 0);
            // Each plant fades at its own moment, so the field gets denser at the start and sparser at the end; while there are few, their shadows are paler too
            mat.SetFloat("_Thin", Thinned);
            mat.SetFloat("_Strength", 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1, Missing)));
            mat.SetTexture("_Grown", grown.Map);
            mat.SetVector("_GrownPlace", grown.Place);
            if (soundTime < treesCome) trees.Clear();
            else
            {
                bool come = soundTime < treesGo;
                float passed = Mathf.Clamp((float)(soundTime - treeTime), 0, .5f); // in sound time: a jump on the timeline does not make them pop up
                trees.Turn(come, passed / (come ? treeGrows : treeShrinks), hand, dir, beamHalfAngle + 4, darkBeyond);
            }
            treeTime = soundTime;
            if (soundTime < waterStarts + rocksWait || FieldGone) turned.Clear();
            else if (trees.Count == 0) turned.Turn(soundTime < waterLeaves + flowersReturnWait, hand, dir, beamHalfAngle + 4, darkBeyond);
            Rocks = turned.Share;
            mat.SetVectorArray("_Trees", trees.Shade);
            mat.SetTexture("_Bank", turned.Map);
            mat.SetVector("_BankPlace", turned.Place);
            mat.SetFloat("_BankStart", bank);
            mat.SetVector("_RockSoft", Rocks > 0 ? new Vector4(Mathf.Max(rockSoftness * blur, .001f), rockBlurWithDistance, rockDarkness, 1)
                : new Vector4(trees.Count > 0 ? Mathf.Max(treeSoftness * blur, .001f) : 0, treeBlurWithDistance, 1, 0));
            mat.SetFloat("_Leafy", Rocks <= 0 && trees.Count > 0 ? 1 : 0);
            mat.SetTexture("_Upper", upper);
            Vector2 car = Car, way = CarWay;
            mat.SetVector("_Car", new Vector4(car.x, car.y, way.x, way.y));
            mat.SetVector("_CarSize", new Vector4(carSize.x / 2, carSize.y / 2, carSkew, carBlur));
            mat.SetFloat("_CarDark", CarHere ? carDarkness : 0);

            Path(body);

            cmd.Clear();
            cmd.SetRenderTarget(depth);
            cmd.ClearRenderTarget(false, true, new Color(32, 0, 0, 1));
            Triangles = 0;
            if (Grown > 0)
            {
                Plants(grass, reach - 1, hand, flat, half);
                Plants(flowers, flowerDistance + .4f, hand, flat, half);
            }
            for (int i = 0; i < FlowerFieldTrees.Length; i++)
            {
                if (!trees[i]) continue;
                var to = FlowerFieldTrees.At(i) - new Vector2(hand.x, hand.z);
                float d = to.magnitude;
                const float round = FlowerFieldTrees.Around + .1f;
                if (d > reach + round || (d > round && Vector2.Angle(to, flat) > half + Mathf.Asin(round / d) * Mathf.Rad2Deg)) continue;
                cmd.SetGlobalFloat("_TreeGrown", trees.Grown(i));
                cmd.DrawMesh(trees[i], Matrix4x4.identity, mat, 0, 0);
                Triangles += (int)(trees[i].GetIndexCount(0) / 3);
            }
            if (Rocks > 0)
                for (int m = 0; m < rocks.Length; m++)
                {
                    if (m == FlowerFieldRocks.Length) // from here on, the stones on top
                    {
                        cmd.SetRenderTarget(upper);
                        cmd.ClearRenderTarget(false, true, new Color(32, 0, 0, 1));
                    }
                    if (!rocks[m] || !Reaches(m % FlowerFieldRocks.Length - FlowerFieldRocks.Length / 2 + .5f, hand, flat, half)) continue;
                    cmd.DrawMesh(rocks[m], Matrix4x4.identity, mat, 0, 0);
                    Triangles += (int)(rocks[m].GetIndexCount(0) / 3);
                }
            Graphics.ExecuteCommandBuffer(cmd);

            var before = RenderTexture.active;
            Graphics.Blit(depth, raw, mat, 1);
            Graphics.Blit(raw, smooth, mat, 2);
            if (calm > 0) // a second, wider smoothing
            {
                mat.SetFloat("_Smooth", .35f * calm);
                Graphics.Blit(smooth, raw, mat, 2);
                Graphics.Blit(raw, lit, mat, 3);
            }
            else Graphics.Blit(smooth, lit, mat, 3);
            RenderTexture.active = before;
            Shader.SetGlobalTexture("_FieldLight", lit);
            Shader.SetGlobalVector("_FieldView", new Vector4(centre.x, centre.y, Half, Half));
        }

        // While the narrator stands and the visitor stays away: once, a straight path to her from where the visitor is, until she walks again
        void Path(Vector2 body)
        {
            float now = (float)soundTime + afterSound, passed = now - roadTime;
            roadTime = now;
            if (passed < 0 || passed > 1) // the timeline jumped
            {
                RoadOpen = false;
                stood = far = 0;
                Wipe(path);
                passed = 0;
            }
            var she = narrator ? new Vector2(narrator.position.x, narrator.position.z) : Vector2.zero;
            bool here = pathToNarrator && narrator && narrator.position != Vector3.zero && Mathf.Abs(she.x) < 2.6f && Mathf.Abs(she.y) < 2.6f && Coming > 0 && Fading <= 0;
            if (!here || Vector2.Distance(she, stop) > (stood >= Stopped ? .25f : .1f)) // she walks
            {
                stop = she;
                stood = far = 0;
                RoadOpen = false;
            }
            else
            {
                stood += passed;
                far = Vector2.Distance(body, she) > nearHer ? far + passed : 0;
            }
            if (!RoadOpen && stood >= Stopped && far >= farFor && far > 0)
            {
                RoadOpen = true;
                trace[0] = body;
                trace[1] = she;
            }
            mat.SetVectorArray("_Trace", trace);
            mat.SetVector("_TraceSize", new Vector4(RoadOpen ? 2 : 0, traceWidth / 2, passed / roadOpens, passed / traceFades));
            const float wide = 10;
            mat.SetVector("_PathPlace", new Vector4(-wide / 2, -wide / 2, 1 / wide, 1 / wide));
            if (passed > 0)
            {
                var target = RenderTexture.active;
                Graphics.Blit(path, pathNext, mat, 4);
                RenderTexture.active = target;
                (path, pathNext) = (pathNext, path);
            }
            mat.SetTexture("_Path", path);
        }

        static void Wipe(RenderTexture t)
        {
            var before = RenderTexture.active;
            RenderTexture.active = t;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
        }

        // Whether the beam can touch this metre of the bank
        bool Reaches(float z, Vector3 hand, Vector2 flat, float half)
        {
            const float round = .71f + .4f;
            for (float x = bank; x < bank + 5; x++)
            {
                var to = new Vector2(x - hand.x, z - hand.z);
                float d = to.magnitude;
                if (d < round || (d < reach - 1 + round && Vector2.Angle(to, flat) < half + Mathf.Asin(round / d) * Mathf.Rad2Deg)) return true;
            }
            return false;
        }

        // Only the square metres the beam can touch
        void Plants(Mesh[] set, float far, Vector3 hand, Vector2 flat, float half)
        {
            const float round = .71f + .5f; // a square's corner, plus leaning plants and blur
            var at = new Vector2(hand.x, hand.z);
            for (int x = Mathf.FloorToInt(at.x - far) - 1; x <= at.x + far + 1; x++)
                for (int z = Mathf.FloorToInt(at.y - far) - 1; z <= at.y + far + 1; z++)
                {
                    var to = new Vector2(x + .5f, z + .5f) - at;
                    float d = to.magnitude;
                    if (d > far + round) continue;
                    if (d > round && Vector2.Angle(to, flat) > half + Mathf.Asin(round / d) * Mathf.Rad2Deg) continue;
                    int cx = ((x % Tile) + Tile) % Tile, cz = ((z % Tile) + Tile) % Tile;
                    var mesh = set[cz * Tile + cx];
                    if (!mesh) continue;
                    cmd.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(x - cx, 0, z - cz)), mat, 0, 0);
                    Triangles += (int)(mesh.GetIndexCount(0) / 3);
                }
        }
    }
}
