//Code for WinOverlayGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using Mahjong.Components;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components;
[global::Gum.DataTypes.GumElement("WinOverlayGum")]
partial class WinOverlayGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("WinOverlayGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new WinOverlayGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(WinOverlayGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("WinOverlayGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Shade { get; protected set; }
    public RectangleRuntime Card { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public TextRuntime TimeValue { get; protected set; }
    public TextRuntime TimeLabel { get; protected set; }
    public TextRuntime HintsValue { get; protected set; }
    public TextRuntime HintsLabel { get; protected set; }
    public TextRuntime ShufflesValue { get; protected set; }
    public TextRuntime ShufflesLabel { get; protected set; }
    public PrimaryButtonGum ReplayButton { get; protected set; }
    public OutlineButtonGum MenuButton { get; protected set; }

    public WinOverlayGum(InteractiveGue visual) : base(visual)
    {
    }
    public WinOverlayGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Shade = this.Visual?.GetGraphicalUiElementByName("Shade") as global::Gum.GueDeriving.RectangleRuntime;
        Card = this.Visual?.GetGraphicalUiElementByName("Card") as global::Gum.GueDeriving.RectangleRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        TimeValue = this.Visual?.GetGraphicalUiElementByName("TimeValue") as global::Gum.GueDeriving.TextRuntime;
        TimeLabel = this.Visual?.GetGraphicalUiElementByName("TimeLabel") as global::Gum.GueDeriving.TextRuntime;
        HintsValue = this.Visual?.GetGraphicalUiElementByName("HintsValue") as global::Gum.GueDeriving.TextRuntime;
        HintsLabel = this.Visual?.GetGraphicalUiElementByName("HintsLabel") as global::Gum.GueDeriving.TextRuntime;
        ShufflesValue = this.Visual?.GetGraphicalUiElementByName("ShufflesValue") as global::Gum.GueDeriving.TextRuntime;
        ShufflesLabel = this.Visual?.GetGraphicalUiElementByName("ShufflesLabel") as global::Gum.GueDeriving.TextRuntime;
        ReplayButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PrimaryButtonGum>(this.Visual,"ReplayButton");
        MenuButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<OutlineButtonGum>(this.Visual,"MenuButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
