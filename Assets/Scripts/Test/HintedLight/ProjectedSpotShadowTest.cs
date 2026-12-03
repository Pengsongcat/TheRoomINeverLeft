using System;
using System.Collections.Generic;
using System.Reflection;
using TRINL.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class ProjectedSpotShadowTest : MonoBehaviour
{
    [SerializeField] TreeShadowCookie treeShadow;
    [SerializeField] Light spotlight;
    [SerializeField] UIDocument document;
    [SerializeField] StyleSheet panelStyle;
    [SerializeField] RectTransform previewArea;
    [SerializeField] SpotBeamCookie beam;
    [Tooltip("Floor that F switches to a textured preview. Projection uses the plain one; the real floor adds its own texture.")]
    [SerializeField] Renderer floor;
    [SerializeField] FloorLook[] floorLooks = new FloorLook[0];
    [Tooltip("Height of the lamp above the floor centre (m), where the real projector hangs. The lamp stays there and turns to aim at each pool.")]
    [SerializeField] float lampHeight = 2.8f;
    [Tooltip("Empty object on the floor that marks where the pool lands. Drag it in the Scene view during Play Mode.")]
    [SerializeField] Transform poolTarget;
    [Tooltip("Hand-drawn pool that L swaps in for the URP spot light.")]
    [SerializeField] DrawnSpotPool drawnPool;

    [Serializable]
    struct FloorLook
    {
        public string name;
        public Material material;
    }

    // Candidate PAR lamp shapes to compare. Where the pool lands comes from the pool target, so
    // pools off centre get the angled near/far look; the cookie part gives the hot core, warmer edge and spill.
    struct BeamVersion
    {
        public string name;
        public float radius, edge, stretch, ovalAngle, wobble, hot, core, warmth, halo;
        public float intensity, outer;
    }

    static readonly BeamVersion[] Versions =
    {
        new() { name = "Oval PAR", radius = .8f, edge = .15f, stretch = 1.2f, ovalAngle = 70f, wobble = .04f, hot = .85f, core = .32f, warmth = .7f, halo = .1f, intensity = 7f, outer = 30f },
        new() { name = "Standard PAR", radius = .72f, edge = .15f, stretch = 1.12f, ovalAngle = 90f, wobble = .03f, hot = .8f, core = .35f, warmth = .8f, halo = .12f, intensity = 7.5f, outer = 30f },
        new() { name = "Crisp edge", radius = .72f, edge = .12f, stretch = 1.1f, ovalAngle = 90f, wobble = .03f, hot = .85f, core = .3f, warmth = .85f, halo = .12f, intensity = 8.5f, outer = 26f },
        new() { name = "Narrow hot", radius = .7f, edge = .1f, stretch = 1.08f, ovalAngle = 0f, wobble = .03f, hot = .9f, core = .28f, warmth = .9f, halo = .15f, intensity = 8f, outer = 20f },
        new() { name = "Wide soft", radius = .74f, edge = .3f, stretch = 1.15f, ovalAngle = 90f, wobble = .04f, hot = .7f, core = .45f, warmth = .7f, halo = .15f, intensity = 7.5f, outer = 34f },
        new() { name = "Small tight", radius = .72f, edge = .18f, stretch = 1.1f, ovalAngle = 90f, wobble = .03f, hot = .8f, core = .35f, warmth = .8f, halo = .12f, intensity = 9f, outer = 22f },
    };

    VisualElement panel;
    Button shadowButton;
    Button versionButton;
    Button floorButton;
    Button modeButton;
    Label help;
    bool drawn;
    readonly List<(Slider slider, Func<float> read)> trackedSliders = new();
    int version;
    int floorLook;
    Material plainFloor;
    Slider wind;
    bool panelVisible = true;
    float lastWind;

    void Start()
    {
        var root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.styleSheets.Add(panelStyle);
        panel = new VisualElement();
        panel.AddToClassList("spotlight-panel");
        panel.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());
        root.Add(panel);

        var title = new Label("Spot Light & Tree Shadow");
        title.AddToClassList("panel-title");
        panel.Add(title);
        var actions = new VisualElement();
        actions.AddToClassList("actions");
        shadowButton = new Button(ToggleShadow) { focusable = false };
        actions.Add(shadowButton);
        actions.Add(new Button(ToggleWind) { text = "Wind [W]", focusable = false });
        actions.Add(new Button(TogglePanel) { text = "Hide [U]", focusable = false });
        versionButton = new Button(NextVersion) { focusable = false };
        actions.Add(versionButton);
        floorButton = new Button(NextFloor) { focusable = false };
        actions.Add(floorButton);
        modeButton = new Button(ToggleMode) { focusable = false };
        actions.Add(modeButton);
        panel.Add(actions);
        SetMode(true);
        // Starts without the tree shadow; Space turns it on.
        treeShadow.enabled = false;
        RefreshShadowLabel();
        plainFloor = floor.sharedMaterial;
        RefreshFloorLabel();

        // Runtime panels show no hover tooltips, so the hovered slider's description appears here.
        help = new Label("Hover a slider to see what it does.");
        help.style.whiteSpace = WhiteSpace.Normal;
        help.style.minHeight = 48f;
        help.style.marginTop = 4f;
        help.style.marginBottom = 4f;
        help.style.fontSize = 12f;
        help.style.color = new Color(1f, .85f, .6f);
        panel.Add(help);

        var scroll = new ScrollView();
        panel.Add(scroll);
        var lamp = Section(scroll, "Lamp head (cookie)");
        AddBeam(lamp, "Pool radius", .4f, 1f, () => beam.poolRadius, v => beam.poolRadius = v, Tip(beam, nameof(beam.poolRadius)));
        AddBeam(lamp, "Edge softness", 0f, .6f, () => beam.edgeSoftness, v => beam.edgeSoftness = v, Tip(beam, nameof(beam.edgeSoftness)));
        AddBeam(lamp, "Oval stretch", 1f, 1.6f, () => beam.ovalStretch, v => beam.ovalStretch = v, Tip(beam, nameof(beam.ovalStretch)));
        AddBeam(lamp, "Oval angle (°)", 0f, 180f, () => beam.ovalAngle, v => beam.ovalAngle = v, Tip(beam, nameof(beam.ovalAngle)));
        AddBeam(lamp, "Outline wobble", 0f, .3f, () => beam.outlineWobble, v => beam.outlineWobble = v, Tip(beam, nameof(beam.outlineWobble)));
        AddBeam(lamp, "Wobble scale", .5f, 6f, () => beam.wobbleScale, v => beam.wobbleScale = v, Tip(beam, nameof(beam.wobbleScale)));
        AddBeam(lamp, "Hot core", 0f, 1f, () => beam.hotCore, v => beam.hotCore = v, Tip(beam, nameof(beam.hotCore)));
        AddBeam(lamp, "Core size", .15f, 1f, () => beam.coreSize, v => beam.coreSize = v, Tip(beam, nameof(beam.coreSize)));
        AddBeam(lamp, "Edge warmth", 0f, 1f, () => beam.edgeWarmth, v => beam.edgeWarmth = v, Tip(beam, nameof(beam.edgeWarmth)));
        AddBeam(lamp, "Halo", 0f, .5f, () => beam.halo, v => beam.halo = v, Tip(beam, nameof(beam.halo)));
        AddBeam(lamp, "Seed", 0f, 50f, () => beam.seed, v => beam.seed = Mathf.RoundToInt(v), Tip(beam, nameof(beam.seed)));

        var light = Section(scroll, "Spot Light");
        AddBeam(light, "Intensity", 0f, 12f, () => spotlight.intensity, value => spotlight.intensity = value,
            "Brightness of the URP spot light. Higher = brighter pool.");
        AddBeam(light, "Outer angle (°)", 5f, 90f, () => spotlight.spotAngle, value =>
        {
            spotlight.spotAngle = value;
            // The cookie draws the soft edge, so URP's own cone falloff stays out of the way.
            spotlight.innerSpotAngle = value - 2f;
        }, "Full width of the light cone (degrees). Wider = bigger pool on the floor.");
        AddBeam(light, "Lamp height (m)", 1.5f, 4f, () => lampHeight, value =>
        {
            lampHeight = value;
            AimSpotlight();
        }, Tip(this, nameof(lampHeight)));

        var drawnSection = Section(scroll, "Drawn pool [L]");
        var d = drawnPool;
        AddBeam(drawnSection, "Size (m)", .1f, 1.5f, () => d.radius, v => d.radius = v, Tip(d, nameof(d.radius)));
        AddBeam(drawnSection, "Outline wobble", 0f, .3f, () => d.outlineWobble, v => d.outlineWobble = v, Tip(d, nameof(d.outlineWobble)));
        AddBeam(drawnSection, "Spread (no edge)", 0f, 1f, () => d.spread, v => d.spread = v, Tip(d, nameof(d.spread)));
        AddBeam(drawnSection, "Irregularity", 0f, 1f, () => d.irregularity, v => d.irregularity = v, Tip(d, nameof(d.irregularity)));
        AddBeam(drawnSection, "Hot core", 0f, 1f, () => d.hotCore, v => d.hotCore = v, Tip(d, nameof(d.hotCore)));
        AddBeam(drawnSection, "Fine patches", 0f, 1f, () => d.finePatches, v => d.finePatches = v, Tip(d, nameof(d.finePatches)));
        AddBeam(drawnSection, "Fine scale (/m)", 1f, 12f, () => d.fineScale, v => d.fineScale = v, Tip(d, nameof(d.fineScale)));
        AddBeam(drawnSection, "Fine evolve speed", 0f, 1f, () => d.fineEvolve, v => d.fineEvolve = v, Tip(d, nameof(d.fineEvolve)));
        AddBeam(drawnSection, "Coarse patches", 0f, 1f, () => d.coarsePatches, v => d.coarsePatches = v, Tip(d, nameof(d.coarsePatches)));
        AddBeam(drawnSection, "Coarse scale (/m)", .3f, 4f, () => d.coarseScale, v => d.coarseScale = v, Tip(d, nameof(d.coarseScale)));
        AddBeam(drawnSection, "Coarse evolve speed", 0f, 1f, () => d.coarseEvolve, v => d.coarseEvolve = v, Tip(d, nameof(d.coarseEvolve)));
        AddBeam(drawnSection, "Shape morph speed", 0f, .2f, () => d.shapeMorph, v => d.shapeMorph = v, Tip(d, nameof(d.shapeMorph)));
        AddBeam(drawnSection, "Wobble speed", 0f, .2f, () => d.wobbleSpeed, v => d.wobbleSpeed = v, Tip(d, nameof(d.wobbleSpeed)));
        AddBeam(drawnSection, "Wobble swell", 0f, 1f, () => d.wobbleSwell, v => d.wobbleSwell = v, Tip(d, nameof(d.wobbleSwell)));
        AddBeam(drawnSection, "Breathing", 0f, .5f, () => d.breathing, v => d.breathing = v, Tip(d, nameof(d.breathing)));
        AddBeam(drawnSection, "Breathing speed", 0f, .2f, () => d.breathingSpeed, v => d.breathingSpeed = v, Tip(d, nameof(d.breathingSpeed)));
        AddBeam(drawnSection, "Seed", 0f, 50f, () => d.seed, v => d.seed = Mathf.RoundToInt(v), Tip(d, nameof(d.seed)));
        AddBeam(drawnSection, "Light from (°)", 0f, 360f, () => d.lightFrom, v => d.lightFrom = v, Tip(d, nameof(d.lightFrom)));
        AddBeam(drawnSection, "Stretch", 1f, 2.5f, () => d.stretch, v => d.stretch = v, Tip(d, nameof(d.stretch)));
        AddBeam(drawnSection, "Egg (far wider +)", -.8f, .8f, () => d.egg, v => d.egg = v, Tip(d, nameof(d.egg)));
        AddBeam(drawnSection, "Far dim", 0f, .9f, () => d.farDim, v => d.farDim = v, Tip(d, nameof(d.farDim)));
        AddBeam(drawnSection, "Intensity", 0f, 2f, () => d.intensity, v => d.intensity = v, Tip(d, nameof(d.intensity)));
        ApplyVersion(1);

        var shadow = Section(scroll, "Tree shadow");
        var leaves = new SliderInt("Leaf count", 0, 1000) { value = treeShadow.leafCount, showInputField = true };
        leaves.RegisterValueChangedCallback(change => EditShadow(() => treeShadow.leafCount = change.newValue));
        ShowHelp(leaves, "Leaf count", "How many leaves the tree shadow has. More = denser shadow, less light gets through.");
        shadow.Add(leaves);
        AddSlider(shadow, "Shadow brightness", 0f, 1f, treeShadow.shadowBrightness,
            value => EditShadow(() => treeShadow.shadowBrightness = value),
            "How much light still reaches the floor inside the shadow. 0 = black shadow, 1 = no shadow.");
        AddSlider(shadow, "Near blur", 0f, .05f, treeShadow.nearBlur,
            value => EditShadow(() => treeShadow.nearBlur = value),
            "Softness of leaves close to the floor. Higher = blurrier.");
        AddSlider(shadow, "Far blur", 0f, .1f, treeShadow.branchBlur,
            value => EditShadow(() => treeShadow.branchBlur = value),
            "Softness of the branches higher up. Higher = blurrier.");
        lastWind = treeShadow.windStrength > 0f ? treeShadow.windStrength : .45f;
        wind = AddSlider(shadow, "Wind strength", 0f, 1f, treeShadow.windStrength, SetWind,
            "How much the leaves sway. 0 = still (W toggles it).");
    }

    void Update()
    {
        // Follows the target while it is dragged in the Scene view.
        AimSpotlight();

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.spaceKey.wasPressedThisFrame) ToggleShadow();
        if (keyboard.wKey.wasPressedThisFrame) ToggleWind();
        if (keyboard.uKey.wasPressedThisFrame) TogglePanel();
        if (keyboard.bKey.wasPressedThisFrame) NextVersion();
        if (keyboard.fKey.wasPressedThisFrame) NextFloor();
        if (keyboard.lKey.wasPressedThisFrame) ToggleMode();
    }

    void ToggleMode() => SetMode(!drawn);

    // Spot light (real URP light, geometry from the lamp position) or drawn pool (shape set directly).
    void SetMode(bool useDrawn)
    {
        drawn = useDrawn;
        spotlight.enabled = !drawn;
        drawnPool.enabled = drawn;
        modeButton.text = drawn ? "Drawn pool [L]" : "Spot Light [L]";
    }

    void NextVersion() => ApplyVersion((version + 1) % Versions.Length);

    void ApplyVersion(int index)
    {
        version = index;
        var v = Versions[index];
        beam.poolRadius = v.radius;
        beam.edgeSoftness = v.edge;
        beam.ovalStretch = v.stretch;
        beam.ovalAngle = v.ovalAngle;
        beam.outlineWobble = v.wobble;
        beam.wobbleScale = 1.5f;
        beam.hotCore = v.hot;
        beam.coreSize = v.core;
        beam.edgeWarmth = v.warmth;
        beam.halo = v.halo;
        spotlight.intensity = v.intensity;
        spotlight.spotAngle = v.outer;
        // The cookie draws the soft edge, so URP's own cone falloff stays out of the way.
        spotlight.innerSpotAngle = v.outer - 2f;
        // The drawn pool takes the same look; its size matches the spot pool straight below the lamp.
        drawnPool.radius = lampHeight * Mathf.Tan(v.outer * .5f * Mathf.Deg2Rad) * v.radius;
        drawnPool.edgeSoftness = v.edge;
        drawnPool.hotCore = v.hot;
        drawnPool.coreSize = v.core;
        drawnPool.edgeWarmth = v.warmth;
        foreach (var (slider, read) in trackedSliders) slider.SetValueWithoutNotify(read());
        versionButton.text = $"{index}. {v.name} [B]";
    }

    void NextFloor()
    {
        floorLook = (floorLook + 1) % (floorLooks.Length + 1);
        floor.sharedMaterial = floorLook == 0 ? plainFloor : floorLooks[floorLook - 1].material;
        RefreshFloorLabel();
    }

    void RefreshFloorLabel() =>
        floorButton.text = $"Floor: {(floorLook == 0 ? "plain" : floorLooks[floorLook - 1].name)} [F]";

    // A slider that follows its value when a version is applied.
    Slider AddBeam(VisualElement parent, string label, float min, float max, Func<float> read, Action<float> apply, string tip)
    {
        var slider = AddSlider(parent, label, min, max, read(), apply, tip);
        trackedSliders.Add((slider, read));
        return slider;
    }

    void ToggleShadow()
    {
        treeShadow.enabled = !treeShadow.enabled;
        RefreshShadowLabel();
    }

    void RefreshShadowLabel() => shadowButton.text = treeShadow.enabled ? "Shadow on" : "Shadow off";

    void SetWind(float value)
    {
        if (value > 0f) lastWind = value;
        treeShadow.SetWind(value, 1.1f);
    }

    void ToggleWind() => wind.value = treeShadow.windStrength > 0f ? 0f : lastWind;

    void TogglePanel()
    {
        panelVisible = !panelVisible;
        panel.style.display = panelVisible ? DisplayStyle.Flex : DisplayStyle.None;
        FitPreview();
    }

    void FitPreview() => previewArea.offsetMin = new Vector2(panelVisible ? panel.layout.xMax + 12f : 0f, 0f);

    void EditShadow(Action apply)
    {
        apply();
        if (treeShadow.enabled) treeShadow.RenderNow();
    }

    void AimSpotlight()
    {
        // The lamp stays above the floor centre, like the real projector, and turns toward the pool.
        var position = new Vector3(0f, lampHeight, 0f);
        var target = poolTarget.position;
        var aim = new Vector3(target.x, 0f, target.z) - position;
        // Forward as the up hint keeps the cookie from spinning as the aim passes straight down.
        spotlight.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim, Vector3.forward));
    }

    // Scene view only: a ring where the pool lands and the line from the lamp.
    void OnDrawGizmos()
    {
        if (poolTarget == null) return;
        var target = poolTarget.position;
        target.y = 0f;
        Gizmos.color = new Color(1f, .75f, .3f);
        Gizmos.DrawWireSphere(target, .08f);
        Gizmos.DrawLine(new Vector3(0f, lampHeight, 0f), target);
    }

    static Foldout Section(VisualElement parent, string title)
    {
        var section = new Foldout { text = title, value = true };
        parent.Add(section);
        return section;
    }

    Slider AddSlider(VisualElement parent, string label, float min, float max, float initial, Action<float> apply, string tip)
    {
        var slider = new Slider(label, min, max) { value = initial, showInputField = true };
        slider.RegisterValueChangedCallback(change => apply(change.newValue));
        ShowHelp(slider, label, tip);
        parent.Add(slider);
        return slider;
    }

    void ShowHelp(VisualElement element, string label, string tip)
    {
        element.tooltip = tip;
        element.RegisterCallback<PointerEnterEvent>(_ => help.text = $"{label}: {tip}");
    }

    // The component's own Inspector tooltip, so the panel and the Inspector say the same thing.
    static string Tip(object owner, string field) =>
        owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? "";
}
