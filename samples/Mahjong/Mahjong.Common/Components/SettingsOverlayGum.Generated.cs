//Code for SettingsOverlayGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using Mahjong.Components;
using Mahjong.Components.Controls;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components;
[global::Gum.DataTypes.GumElement("SettingsOverlayGum")]
partial class SettingsOverlayGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("SettingsOverlayGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new SettingsOverlayGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(SettingsOverlayGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("SettingsOverlayGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Shade { get; protected set; }
    public RectangleRuntime Card { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public CheckBox PairsCheckBox { get; protected set; }
    public CheckBox DimCheckBox { get; protected set; }
    public PrimaryButtonGum DoneButton { get; protected set; }

    public SettingsOverlayGum(InteractiveGue visual) : base(visual)
    {
    }
    public SettingsOverlayGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Shade = this.Visual?.GetGraphicalUiElementByName("Shade") as global::Gum.GueDeriving.RectangleRuntime;
        Card = this.Visual?.GetGraphicalUiElementByName("Card") as global::Gum.GueDeriving.RectangleRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        PairsCheckBox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"PairsCheckBox");
        DimCheckBox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"DimCheckBox");
        DoneButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PrimaryButtonGum>(this.Visual,"DoneButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
