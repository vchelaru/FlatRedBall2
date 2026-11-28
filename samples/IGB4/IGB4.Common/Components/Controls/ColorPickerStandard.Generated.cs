//Code for Controls/ColorPickerStandard (Container)
using Gum.Converters;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using MonoGameGum;
using MonoGameGum.GueDeriving;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
partial class ColorPickerStandard : global::Gum.Forms.Controls.ColorPicker
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("Controls/ColorPickerStandard") ?? throw new System.InvalidOperationException("Could not find an element named Controls/ColorPickerStandard - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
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
        SaturationValueContainer = this.Visual?.GetGraphicalUiElementByName("SaturationValueContainer") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        SaturationValueDisplay = this.Visual?.GetGraphicalUiElementByName("SaturationValueDisplay") as global::MonoGameGum.GueDeriving.SpriteRuntime;
        SaturationValueOutline = this.Visual?.GetGraphicalUiElementByName("SaturationValueOutline") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        SaturationValueIndicator = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicator") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        SaturationValueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorOuter") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        SaturationValueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorInner") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        HueContainer = this.Visual?.GetGraphicalUiElementByName("HueContainer") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        HueDisplay = this.Visual?.GetGraphicalUiElementByName("HueDisplay") as global::MonoGameGum.GueDeriving.SpriteRuntime;
        HueOutline = this.Visual?.GetGraphicalUiElementByName("HueOutline") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        HueIndicator = this.Visual?.GetGraphicalUiElementByName("HueIndicator") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        HueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("HueIndicatorOuter") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        HueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("HueIndicatorInner") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
