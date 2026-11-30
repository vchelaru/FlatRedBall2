//Code for PauseGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
[global::Gum.DataTypes.GumElement("PauseGum")]
partial class PauseGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PauseGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PauseGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PauseGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PauseGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Dim { get; protected set; }
    public ContainerRuntime Panel { get; protected set; }
    public RectangleRuntime PanelBackground { get; protected set; }
    public ContainerRuntime Content { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public PillButtonGum ResumeButton { get; protected set; }
    public PillButtonGum RestartButton { get; protected set; }

    public PauseGum(InteractiveGue visual) : base(visual)
    {
    }
    public PauseGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::Gum.GueDeriving.RectangleRuntime;
        Panel = this.Visual?.GetGraphicalUiElementByName("Panel") as global::Gum.GueDeriving.ContainerRuntime;
        PanelBackground = this.Visual?.GetGraphicalUiElementByName("PanelBackground") as global::Gum.GueDeriving.RectangleRuntime;
        Content = this.Visual?.GetGraphicalUiElementByName("Content") as global::Gum.GueDeriving.ContainerRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        ResumeButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"ResumeButton");
        RestartButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"RestartButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
