//Code for Controls/ColorPickerStandard (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ColorPickerStandard", FormsType = typeof(global::Gum.Forms.Controls.ColorPicker))]
partial class ColorPickerStandard : global::Gum.Forms.Controls.ColorPicker
{
    #if UNITY_5_3_OR_NEWER && !GUM_NO_UNITY_ENGINE
    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    #else
    [global::System.Runtime.CompilerServices.ModuleInitializer]
    #endif
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::Gum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ColorPickerStandard");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ColorPickerStandard(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ColorPickerStandard)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.ColorPicker)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ColorPickerStandard", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime SaturationValueContainer { get; protected set; }
    public SpriteRuntime SaturationValueDisplay { get; protected set; }
    public RectangleRuntime SaturationValueOutline { get; protected set; }
    public ContainerRuntime SaturationValueIndicator { get; protected set; }
    public RectangleRuntime SaturationValueIndicatorOuter { get; protected set; }
    public RectangleRuntime SaturationValueIndicatorInner { get; protected set; }
    public ContainerRuntime HueContainer { get; protected set; }
    public SpriteRuntime HueDisplay { get; protected set; }
    public RectangleRuntime HueOutline { get; protected set; }
    public ContainerRuntime HueIndicator { get; protected set; }
    public RectangleRuntime HueIndicatorOuter { get; protected set; }
    public RectangleRuntime HueIndicatorInner { get; protected set; }

    public ColorPickerStandard(InteractiveGue visual) : base(visual)
    {
    }
    public ColorPickerStandard()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        SaturationValueContainer = this.Visual?.GetGraphicalUiElementByName("SaturationValueContainer") as global::Gum.GueDeriving.ContainerRuntime;
        SaturationValueDisplay = this.Visual?.GetGraphicalUiElementByName("SaturationValueDisplay") as global::Gum.GueDeriving.SpriteRuntime;
        SaturationValueOutline = this.Visual?.GetGraphicalUiElementByName("SaturationValueOutline") as global::Gum.GueDeriving.RectangleRuntime;
        SaturationValueIndicator = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicator") as global::Gum.GueDeriving.ContainerRuntime;
        SaturationValueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorOuter") as global::Gum.GueDeriving.RectangleRuntime;
        SaturationValueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorInner") as global::Gum.GueDeriving.RectangleRuntime;
        HueContainer = this.Visual?.GetGraphicalUiElementByName("HueContainer") as global::Gum.GueDeriving.ContainerRuntime;
        HueDisplay = this.Visual?.GetGraphicalUiElementByName("HueDisplay") as global::Gum.GueDeriving.SpriteRuntime;
        HueOutline = this.Visual?.GetGraphicalUiElementByName("HueOutline") as global::Gum.GueDeriving.RectangleRuntime;
        HueIndicator = this.Visual?.GetGraphicalUiElementByName("HueIndicator") as global::Gum.GueDeriving.ContainerRuntime;
        HueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("HueIndicatorOuter") as global::Gum.GueDeriving.RectangleRuntime;
        HueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("HueIndicatorInner") as global::Gum.GueDeriving.RectangleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
