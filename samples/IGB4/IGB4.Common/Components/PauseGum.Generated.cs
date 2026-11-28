//Code for PauseGum (Container)
using Gum.Converters;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components;
using MonoGameGum;
using MonoGameGum.GueDeriving;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
partial class PauseGum : global::Gum.Forms.Controls.FrameworkElement
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("PauseGum") ?? throw new System.InvalidOperationException("Could not find an element named PauseGum - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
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
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        Panel = this.Visual?.GetGraphicalUiElementByName("Panel") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        PanelBackground = this.Visual?.GetGraphicalUiElementByName("PanelBackground") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        Content = this.Visual?.GetGraphicalUiElementByName("Content") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::MonoGameGum.GueDeriving.TextRuntime;
        ResumeButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.TryGetFrameworkElementByName<PillButtonGum>(this.Visual,"ResumeButton");
        RestartButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.TryGetFrameworkElementByName<PillButtonGum>(this.Visual,"RestartButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
