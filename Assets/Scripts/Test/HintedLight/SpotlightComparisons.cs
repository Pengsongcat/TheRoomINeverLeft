using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class SpotlightComparisons : MonoBehaviour
{
    [SerializeField] Transform[] groups;
    [SerializeField] UIDocument document;
    [SerializeField] StyleSheet panelStyle;
    [SerializeField] RectTransform previewArea;

    static readonly int Tint = Shader.PropertyToID("_Tint");
    MaterialPropertyBlock block;
    readonly Dictionary<Renderer, Pose> initialPoses = new();
    readonly Dictionary<Renderer, Vector3> initialScales = new();
    VisualElement panel;
    VisualElement controls;
    ScrollView scroll;
    DropdownField presetChoice;
    DropdownField lightChoice;
    List<Renderer> lights;
    Renderer selected;
    int group;
    bool blackout;
    bool panelVisible = true;
    bool shapeOpen = true;
    bool placementOpen;
    bool shadowOpen;

    void Start()
    {
        block = new MaterialPropertyBlock();
        var root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.styleSheets.Add(panelStyle);
        panel = new VisualElement();
        panel.AddToClassList("spotlight-panel");
        root.Add(panel);
        panel.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());

        var title = new Label("Spotlight Controls");
        title.AddToClassList("panel-title");
        panel.Add(title);
        var groupChoice = new DropdownField("Group", Names(groups), 0);
        panel.Add(groupChoice);
        presetChoice = new DropdownField { label = "Preset" };
        panel.Add(presetChoice);
        lightChoice = new DropdownField { label = "Light" };
        panel.Add(lightChoice);
        groupChoice.RegisterValueChangedCallback(_ => SelectGroup(groupChoice.index));
        presetChoice.RegisterValueChangedCallback(_ => SelectPreset(presetChoice.index));
        lightChoice.RegisterValueChangedCallback(_ => SelectLight(lightChoice.index));

        var actions = new VisualElement();
        actions.AddToClassList("actions");
        var blackButton = new Button { text = "Blackout" };
        blackButton.clicked += () =>
        {
            SetBlackout(!blackout);
            blackButton.text = blackout ? "Show light" : "Blackout";
        };
        actions.Add(blackButton);
        actions.Add(new Button(ResetLight) { text = "Reset light" });
        actions.Add(new Button(TogglePanel) { text = "Hide [U]" });
        panel.Add(actions);
        scroll = new ScrollView();
        panel.Add(scroll);
        controls = scroll.contentContainer;
        SelectGroup(0);
    }

    void Update()
    {
        if (Keyboard.current?.uKey.wasPressedThisFrame == true && panel != null)
            TogglePanel();
    }

    void TogglePanel()
    {
        panelVisible = !panelVisible;
        panel.style.display = panelVisible ? DisplayStyle.Flex : DisplayStyle.None;
        FitPreview();
    }

    void FitPreview() => previewArea.offsetMin = new Vector2(panelVisible ? panel.layout.xMax + 12f : 0f, 0f);

    void SetBlackout(bool value)
    {
        blackout = value;
        for (int i = 0; i < groups.Length; i++)
            groups[i].gameObject.SetActive(i == group && !blackout);
    }

    void SelectGroup(int index)
    {
        group = index;
        var variants = new List<string>();
        foreach (Transform variant in groups[group]) variants.Add(variant.name);
        SetChoices(presetChoice, variants);
        SelectPreset(0);
    }

    void SelectPreset(int index)
    {
        SetBlackout(blackout);
        var variants = groups[group];
        for (int i = 0; i < variants.childCount; i++)
            variants.GetChild(i).gameObject.SetActive(i == index);

        lights = new List<Renderer>(variants.GetChild(index).GetComponentsInChildren<Renderer>(true));
        var names = new List<string>();
        foreach (Renderer light in lights)
        {
            names.Add(light.name);
            Transform lightTransform = light.transform;
            initialPoses.TryAdd(light, new Pose(lightTransform.localPosition, lightTransform.localRotation));
            initialScales.TryAdd(light, lightTransform.localScale);
        }
        SetChoices(lightChoice, names);
        SelectLight(0);
        scroll.scrollOffset = Vector2.zero;
    }

    void SelectLight(int index)
    {
        selected = lights[index];
        BuildControls();
    }

    void BuildControls()
    {
        controls.Clear();

        var shape = Section("Beam and color", shapeOpen, value => shapeOpen = value);
        BeamSlider(shape, "Intensity", "_Level", 0f, 1.5f);
        BeamSlider(shape, "Edge width", "_EdgeWidth", .01f, 1f);
        BeamSlider(shape, "Edge curve", "_EdgeCurve", .3f, 3f);
        BeamSlider(shape, "Center falloff", "_CenterFalloff", 0f, 1f);
        BeamSlider(shape, "Side falloff", "_SideFalloff", -.8f, .8f);
        BeamSlider(shape, "Light texture", "_Breakup", 0f, .6f);
        BeamSlider(shape, "Texture scale", "_BreakupScale", 1f, 8f);
        ColorSlider(shape, "Red", 0);
        ColorSlider(shape, "Green", 1);
        ColorSlider(shape, "Blue", 2);

        var placement = Section("Size and position", placementOpen, value => placementOpen = value);
        Transform beam = selected.transform;
        var visible = new Toggle("Light on") { value = selected.enabled };
        visible.RegisterValueChangedCallback(change => selected.enabled = change.newValue);
        placement.Add(visible);
        SliderRow(placement, "Width (m)", .12f, 2.5f, beam.localScale.x,
            value => beam.localScale = new Vector3(value, beam.localScale.y, beam.localScale.z));
        SliderRow(placement, "Depth (m)", .12f, 2.5f, beam.localScale.y,
            value => beam.localScale = new Vector3(beam.localScale.x, value, beam.localScale.z));
        var right = beam.localRotation * Vector3.right;
        SliderRow(placement, "Rotation (°)", -180f, 180f, Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg,
            value => beam.localRotation = Quaternion.Euler(0f, value, 0f) * Quaternion.Euler(90f, 0f, 0f));
        var position = beam.localPosition;
        SliderRow(placement, "Floor X (m)", -1.25f, 1.25f, position.x,
            value => beam.localPosition = new Vector3(value, beam.localPosition.y, beam.localPosition.z));
        SliderRow(placement, "Floor Z (m)", -1.25f, 1.25f, position.z,
            value => beam.localPosition = new Vector3(beam.localPosition.x, beam.localPosition.y, value));

        var shadow = Section("Virtual window shadow", shadowOpen, value => shadowOpen = value);
        BeamSlider(shadow, "Strength", "_Shadow", 0f, 1f);
        BeamSlider(shadow, "Softness", "_ShadowSoftness", .005f, .3f);
        BeamSlider(shadow, "Angle (°)", "_ShadowAngle", -180f, 180f);
        BeamSlider(shadow, "Bar width", "_ShadowWidth", .2f, 3f);
        BeamSlider(shadow, "Offset X", "_ShadowX", -1f, 1f);
        BeamSlider(shadow, "Offset Y", "_ShadowY", -1f, 1f);
    }

    Foldout Section(string label, bool open, Action<bool> onToggle)
    {
        var section = new Foldout { text = label, value = open };
        section.RegisterValueChangedCallback(change => onToggle(change.newValue));
        controls.Add(section);
        return section;
    }

    void BeamSlider(VisualElement parent, string label, string property, float min, float max)
    {
        int id = Shader.PropertyToID(property);
        selected.GetPropertyBlock(block);
        float value = block.HasFloat(id) ? block.GetFloat(id) : selected.sharedMaterial.GetFloat(id);
        SliderRow(parent, label, min, max, value, next =>
        {
            selected.GetPropertyBlock(block);
            block.SetFloat(id, next);
            selected.SetPropertyBlock(block);
        });
    }

    void ColorSlider(VisualElement parent, string label, int channel)
    {
        Color color = ReadColor();
        SliderRow(parent, label, 0f, 1f, color[channel], value =>
        {
            Color next = ReadColor();
            next[channel] = value;
            block.SetColor(Tint, next);
            selected.SetPropertyBlock(block);
        });
    }

    Color ReadColor()
    {
        selected.GetPropertyBlock(block);
        return block.HasColor(Tint) ? block.GetColor(Tint) : selected.sharedMaterial.GetColor(Tint);
    }

    void ResetLight()
    {
        selected.SetPropertyBlock(null);
        selected.enabled = true;
        var pose = initialPoses[selected];
        selected.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
        selected.transform.localScale = initialScales[selected];
        BuildControls();
    }

    static void SliderRow(VisualElement parent, string label, float min, float max, float value, Action<float> apply)
    {
        var slider = new Slider(label, min, max) { value = value, showInputField = true };
        slider.RegisterValueChangedCallback(change => apply(change.newValue));
        parent.Add(slider);
    }

    static void SetChoices(DropdownField field, List<string> names)
    {
        field.choices = names;
        field.SetValueWithoutNotify(names[0]);
    }

    static List<string> Names(Transform[] items)
    {
        var names = new List<string>();
        foreach (Transform item in items) names.Add(item.name);
        return names;
    }
}
