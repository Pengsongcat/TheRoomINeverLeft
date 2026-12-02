using System;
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

    VisualElement panel;
    Button shadowButton;
    Slider wind;
    bool panelVisible = true;
    float lastWind;
    float lightHeight;
    float lightTilt;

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
        panel.Add(actions);
        RefreshShadowLabel();

        var scroll = new ScrollView();
        panel.Add(scroll);
        var light = Section(scroll, "Spot Light");
        AddSlider(light, "Intensity", 0f, 12f, spotlight.intensity, value => spotlight.intensity = value);
        var outer = AddSlider(light, "Outer angle (°)", 5f, 90f, spotlight.spotAngle, value => spotlight.spotAngle = value);
        var inner = AddSlider(light, "Inner angle (°)", 0f, spotlight.spotAngle, spotlight.innerSpotAngle,
            value => spotlight.innerSpotAngle = value);
        outer.RegisterValueChangedCallback(change =>
        {
            float innerAngle = Mathf.Min(inner.value, change.newValue);
            inner.highValue = change.newValue;
            inner.SetValueWithoutNotify(innerAngle);
            spotlight.innerSpotAngle = innerAngle;
        });
        lightHeight = spotlight.transform.position.y;
        lightTilt = Vector3.Angle(spotlight.transform.forward, Vector3.down);
        AddSlider(light, "Height (m)", .65f, 2.5f, lightHeight, value =>
        {
            lightHeight = value;
            AimSpotlight();
        });
        AddSlider(light, "Tilt (°)", 0f, 40f, lightTilt, value =>
        {
            lightTilt = value;
            AimSpotlight();
        });
        AddColor(light, "Red", 0);
        AddColor(light, "Green", 1);
        AddColor(light, "Blue", 2);

        var shadow = Section(scroll, "Tree shadow");
        var leaves = new SliderInt("Leaf count", 0, 1000) { value = treeShadow.leafCount, showInputField = true };
        leaves.RegisterValueChangedCallback(change => EditShadow(() => treeShadow.leafCount = change.newValue));
        shadow.Add(leaves);
        AddSlider(shadow, "Shadow brightness", 0f, 1f, treeShadow.shadowBrightness,
            value => EditShadow(() => treeShadow.shadowBrightness = value));
        AddSlider(shadow, "Near blur", 0f, .05f, treeShadow.nearBlur,
            value => EditShadow(() => treeShadow.nearBlur = value));
        AddSlider(shadow, "Far blur", 0f, .1f, treeShadow.branchBlur,
            value => EditShadow(() => treeShadow.branchBlur = value));
        lastWind = treeShadow.windStrength > 0f ? treeShadow.windStrength : .45f;
        wind = AddSlider(shadow, "Wind strength", 0f, 1f, treeShadow.windStrength, SetWind);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.spaceKey.wasPressedThisFrame) ToggleShadow();
        if (keyboard.wKey.wasPressedThisFrame) ToggleWind();
        if (keyboard.uKey.wasPressedThisFrame) TogglePanel();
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
        // Keep the beam aimed at the floor centre while the lamp moves off axis.
        var position = new Vector3(0f, lightHeight, -lightHeight * Mathf.Tan(lightTilt * Mathf.Deg2Rad));
        spotlight.transform.SetPositionAndRotation(position, Quaternion.Euler(90f - lightTilt, 0f, 0f));
    }

    void AddColor(VisualElement parent, string label, int channel)
    {
        AddSlider(parent, label, 0f, 1f, spotlight.color[channel], value =>
        {
            var color = spotlight.color;
            color[channel] = value;
            spotlight.color = color;
        });
    }

    static Foldout Section(VisualElement parent, string title)
    {
        var section = new Foldout { text = title, value = true };
        parent.Add(section);
        return section;
    }

    static Slider AddSlider(VisualElement parent, string label, float min, float max, float initial, Action<float> apply)
    {
        var slider = new Slider(label, min, max) { value = initial, showInputField = true };
        slider.RegisterValueChangedCallback(change => apply(change.newValue));
        parent.Add(slider);
        return slider;
    }
}
