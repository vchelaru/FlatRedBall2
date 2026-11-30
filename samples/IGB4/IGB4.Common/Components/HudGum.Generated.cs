//Code for HudGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
[global::Gum.DataTypes.GumElement("HudGum")]
partial class HudGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("HudGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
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
        ScoreGroup = this.Visual?.GetGraphicalUiElementByName("ScoreGroup") as global::Gum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::Gum.GueDeriving.TextRuntime;
        ScoreText = this.Visual?.GetGraphicalUiElementByName("ScoreText") as global::Gum.GueDeriving.TextRuntime;
        MultiplierGroup = this.Visual?.GetGraphicalUiElementByName("MultiplierGroup") as global::Gum.GueDeriving.ContainerRuntime;
        MultiplierLabel = this.Visual?.GetGraphicalUiElementByName("MultiplierLabel") as global::Gum.GueDeriving.TextRuntime;
        MultiplierText = this.Visual?.GetGraphicalUiElementByName("MultiplierText") as global::Gum.GueDeriving.TextRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
