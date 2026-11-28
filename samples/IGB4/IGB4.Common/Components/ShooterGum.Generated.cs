//Code for ShooterGum (Container)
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
partial class ShooterGum : global::Gum.Forms.Controls.FrameworkElement
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("ShooterGum") ?? throw new System.InvalidOperationException("Could not find an element named ShooterGum - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ShooterGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ShooterGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("ShooterGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Pointer { get; protected set; }
    public CircleRuntime Base { get; protected set; }
    public CircleRuntime RingDot0 { get; protected set; }
    public CircleRuntime RingDot1 { get; protected set; }
    public CircleRuntime RingDot2 { get; protected set; }
    public CircleRuntime RingDot3 { get; protected set; }
    public CircleRuntime RingDot4 { get; protected set; }
    public CircleRuntime RingDot5 { get; protected set; }
    public CircleRuntime RingDot6 { get; protected set; }
    public CircleRuntime RingDot7 { get; protected set; }
    public CircleRuntime RingDot8 { get; protected set; }
    public CircleRuntime RingDot9 { get; protected set; }
    public CircleRuntime RingDot10 { get; protected set; }
    public CircleRuntime RingDot11 { get; protected set; }
    public CircleRuntime RingDot12 { get; protected set; }
    public CircleRuntime RingDot13 { get; protected set; }
    public CircleRuntime RingDot14 { get; protected set; }
    public CircleRuntime RingDot15 { get; protected set; }
    public CircleRuntime RingDot16 { get; protected set; }
    public CircleRuntime RingDot17 { get; protected set; }
    public CircleRuntime RingDot18 { get; protected set; }
    public CircleRuntime RingDot19 { get; protected set; }

    public ShooterGum(InteractiveGue visual) : base(visual)
    {
    }
    public ShooterGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Pointer = this.Visual?.GetGraphicalUiElementByName("Pointer") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        Base = this.Visual?.GetGraphicalUiElementByName("Base") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot0 = this.Visual?.GetGraphicalUiElementByName("RingDot0") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot1 = this.Visual?.GetGraphicalUiElementByName("RingDot1") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot2 = this.Visual?.GetGraphicalUiElementByName("RingDot2") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot3 = this.Visual?.GetGraphicalUiElementByName("RingDot3") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot4 = this.Visual?.GetGraphicalUiElementByName("RingDot4") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot5 = this.Visual?.GetGraphicalUiElementByName("RingDot5") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot6 = this.Visual?.GetGraphicalUiElementByName("RingDot6") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot7 = this.Visual?.GetGraphicalUiElementByName("RingDot7") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot8 = this.Visual?.GetGraphicalUiElementByName("RingDot8") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot9 = this.Visual?.GetGraphicalUiElementByName("RingDot9") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot10 = this.Visual?.GetGraphicalUiElementByName("RingDot10") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot11 = this.Visual?.GetGraphicalUiElementByName("RingDot11") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot12 = this.Visual?.GetGraphicalUiElementByName("RingDot12") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot13 = this.Visual?.GetGraphicalUiElementByName("RingDot13") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot14 = this.Visual?.GetGraphicalUiElementByName("RingDot14") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot15 = this.Visual?.GetGraphicalUiElementByName("RingDot15") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot16 = this.Visual?.GetGraphicalUiElementByName("RingDot16") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot17 = this.Visual?.GetGraphicalUiElementByName("RingDot17") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot18 = this.Visual?.GetGraphicalUiElementByName("RingDot18") as global::MonoGameGum.GueDeriving.CircleRuntime;
        RingDot19 = this.Visual?.GetGraphicalUiElementByName("RingDot19") as global::MonoGameGum.GueDeriving.CircleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
