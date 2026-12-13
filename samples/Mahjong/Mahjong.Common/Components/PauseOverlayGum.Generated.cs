//Code for PauseOverlayGum (Container)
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
[global::Gum.DataTypes.GumElement("PauseOverlayGum")]
partial class PauseOverlayGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PauseOverlayGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PauseOverlayGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PauseOverlayGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PauseOverlayGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Shade { get; protected set; }
    public RectangleRuntime Card { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public PrimaryButtonGum ResumeButton { get; protected set; }
    public OutlineButtonGum RestartButton { get; protected set; }
    public OutlineButtonGum QuitButton { get; protected set; }
    public SpriteRuntime QrCode { get; protected set; }
    public TextRuntime ScanText { get; protected set; }

    public PauseOverlayGum(InteractiveGue visual) : base(visual)
    {
    }
    public PauseOverlayGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Shade = this.Visual?.GetGraphicalUiElementByName("Shade") as global::Gum.GueDeriving.RectangleRuntime;
        Card = this.Visual?.GetGraphicalUiElementByName("Card") as global::Gum.GueDeriving.RectangleRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        ResumeButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PrimaryButtonGum>(this.Visual,"ResumeButton");
        RestartButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<OutlineButtonGum>(this.Visual,"RestartButton");
        QuitButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<OutlineButtonGum>(this.Visual,"QuitButton");
        QrCode = this.Visual?.GetGraphicalUiElementByName("QrCode") as global::Gum.GueDeriving.SpriteRuntime;
        ScanText = this.Visual?.GetGraphicalUiElementByName("ScanText") as global::Gum.GueDeriving.TextRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
