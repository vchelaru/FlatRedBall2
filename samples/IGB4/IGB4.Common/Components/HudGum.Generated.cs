//Code for HudGum (Container)
using Gum.Converters;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using MonoGameGum;
using MonoGameGum.GueDeriving;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
partial class HudGum : global::Gum.Forms.Controls.FrameworkElement
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("HudGum") ?? throw new System.InvalidOperationException("Could not find an element named HudGum - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new HudGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(HudGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("HudGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime ScoreGroup { get; protected set; }
    public TextRuntime ScoreLabel { get; protected set; }
    public TextRuntime ScoreText { get; protected set; }
    public ContainerRuntime MultiplierGroup { get; protected set; }
    public TextRuntime MultiplierLabel { get; protected set; }
    public TextRuntime MultiplierText { get; protected set; }

    public HudGum(InteractiveGue visual) : base(visual)
    {
    }
    public HudGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        ScoreGroup = this.Visual?.GetGraphicalUiElementByName("ScoreGroup") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        ScoreText = this.Visual?.GetGraphicalUiElementByName("ScoreText") as global::MonoGameGum.GueDeriving.TextRuntime;
        MultiplierGroup = this.Visual?.GetGraphicalUiElementByName("MultiplierGroup") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        MultiplierLabel = this.Visual?.GetGraphicalUiElementByName("MultiplierLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        MultiplierText = this.Visual?.GetGraphicalUiElementByName("MultiplierText") as global::MonoGameGum.GueDeriving.TextRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
