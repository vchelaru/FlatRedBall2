//Code for Styles (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components;
[global::Gum.DataTypes.GumElement("Styles")]
partial class Styles : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Styles");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new Styles(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(Styles)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Styles", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime Colors { get; protected set; }
    public RectangleRuntime Black { get; protected set; }
    public RectangleRuntime DarkGray { get; protected set; }
    public RectangleRuntime InputBackground { get; protected set; }
    public RectangleRuntime InputBackgroundDark { get; protected set; }
    public RectangleRuntime InputBackgroundLight { get; protected set; }
    public RectangleRuntime Gray { get; protected set; }
    public RectangleRuntime LightGray { get; protected set; }
    public RectangleRuntime White { get; protected set; }
    public RectangleRuntime PrimaryDark { get; protected set; }
    public RectangleRuntime Primary { get; protected set; }
    public RectangleRuntime PrimaryLight { get; protected set; }
    public RectangleRuntime PrimaryDisabled { get; protected set; }
    public RectangleRuntime PrimaryHighlighted { get; protected set; }
    public RectangleRuntime PrimaryPushed { get; protected set; }
    public RectangleRuntime Success { get; protected set; }
    public RectangleRuntime Warning { get; protected set; }
    public RectangleRuntime Danger { get; protected set; }
    public RectangleRuntime Accent { get; protected set; }
    public TextRuntime Tiny { get; protected set; }
    public TextRuntime Small { get; protected set; }
    public TextRuntime Normal { get; protected set; }
    public TextRuntime Emphasis { get; protected set; }
    public TextRuntime Strong { get; protected set; }
    public TextRuntime H3 { get; protected set; }
    public TextRuntime H2 { get; protected set; }
    public TextRuntime H1 { get; protected set; }
    public ContainerRuntime TextStyles { get; protected set; }
    public TextRuntime Title { get; protected set; }

    public Styles(InteractiveGue visual) : base(visual)
    {
    }
    public Styles()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Colors = this.Visual?.GetGraphicalUiElementByName("Colors") as global::Gum.GueDeriving.ContainerRuntime;
        Black = this.Visual?.GetGraphicalUiElementByName("Black") as global::Gum.GueDeriving.RectangleRuntime;
        DarkGray = this.Visual?.GetGraphicalUiElementByName("DarkGray") as global::Gum.GueDeriving.RectangleRuntime;
        InputBackground = this.Visual?.GetGraphicalUiElementByName("InputBackground") as global::Gum.GueDeriving.RectangleRuntime;
        InputBackgroundDark = this.Visual?.GetGraphicalUiElementByName("InputBackgroundDark") as global::Gum.GueDeriving.RectangleRuntime;
        InputBackgroundLight = this.Visual?.GetGraphicalUiElementByName("InputBackgroundLight") as global::Gum.GueDeriving.RectangleRuntime;
        Gray = this.Visual?.GetGraphicalUiElementByName("Gray") as global::Gum.GueDeriving.RectangleRuntime;
        LightGray = this.Visual?.GetGraphicalUiElementByName("LightGray") as global::Gum.GueDeriving.RectangleRuntime;
        White = this.Visual?.GetGraphicalUiElementByName("White") as global::Gum.GueDeriving.RectangleRuntime;
        PrimaryDark = this.Visual?.GetGraphicalUiElementByName("PrimaryDark") as global::Gum.GueDeriving.RectangleRuntime;
        Primary = this.Visual?.GetGraphicalUiElementByName("Primary") as global::Gum.GueDeriving.RectangleRuntime;
        PrimaryLight = this.Visual?.GetGraphicalUiElementByName("PrimaryLight") as global::Gum.GueDeriving.RectangleRuntime;
        PrimaryDisabled = this.Visual?.GetGraphicalUiElementByName("PrimaryDisabled") as global::Gum.GueDeriving.RectangleRuntime;
        PrimaryHighlighted = this.Visual?.GetGraphicalUiElementByName("PrimaryHighlighted") as global::Gum.GueDeriving.RectangleRuntime;
        PrimaryPushed = this.Visual?.GetGraphicalUiElementByName("PrimaryPushed") as global::Gum.GueDeriving.RectangleRuntime;
        Success = this.Visual?.GetGraphicalUiElementByName("Success") as global::Gum.GueDeriving.RectangleRuntime;
        Warning = this.Visual?.GetGraphicalUiElementByName("Warning") as global::Gum.GueDeriving.RectangleRuntime;
        Danger = this.Visual?.GetGraphicalUiElementByName("Danger") as global::Gum.GueDeriving.RectangleRuntime;
        Accent = this.Visual?.GetGraphicalUiElementByName("Accent") as global::Gum.GueDeriving.RectangleRuntime;
        Tiny = this.Visual?.GetGraphicalUiElementByName("Tiny") as global::Gum.GueDeriving.TextRuntime;
        Small = this.Visual?.GetGraphicalUiElementByName("Small") as global::Gum.GueDeriving.TextRuntime;
        Normal = this.Visual?.GetGraphicalUiElementByName("Normal") as global::Gum.GueDeriving.TextRuntime;
        Emphasis = this.Visual?.GetGraphicalUiElementByName("Emphasis") as global::Gum.GueDeriving.TextRuntime;
        Strong = this.Visual?.GetGraphicalUiElementByName("Strong") as global::Gum.GueDeriving.TextRuntime;
        H3 = this.Visual?.GetGraphicalUiElementByName("H3") as global::Gum.GueDeriving.TextRuntime;
        H2 = this.Visual?.GetGraphicalUiElementByName("H2") as global::Gum.GueDeriving.TextRuntime;
        H1 = this.Visual?.GetGraphicalUiElementByName("H1") as global::Gum.GueDeriving.TextRuntime;
        TextStyles = this.Visual?.GetGraphicalUiElementByName("TextStyles") as global::Gum.GueDeriving.ContainerRuntime;
        Title = this.Visual?.GetGraphicalUiElementByName("Title") as global::Gum.GueDeriving.TextRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
