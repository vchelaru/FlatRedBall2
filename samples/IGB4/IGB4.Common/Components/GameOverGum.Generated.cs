//Code for GameOverGum (Container)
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
partial class GameOverGum : global::Gum.Forms.Controls.FrameworkElement
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("GameOverGum") ?? throw new System.InvalidOperationException("Could not find an element named GameOverGum - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new GameOverGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(GameOverGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("GameOverGum", () => 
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
    public ContainerRuntime ScoreRow { get; protected set; }
    public TextRuntime ScoreLabel { get; protected set; }
    public TextRuntime ScoreValue { get; protected set; }
    public ContainerRuntime BestStreakRow { get; protected set; }
    public TextRuntime BestStreakLabel { get; protected set; }
    public TextRuntime BestStreakValue { get; protected set; }
    public ContainerRuntime BallsClearedRow { get; protected set; }
    public TextRuntime BallsClearedLabel { get; protected set; }
    public TextRuntime BallsClearedValue { get; protected set; }
    public ContainerRuntime TimeSurvivedRow { get; protected set; }
    public TextRuntime TimeSurvivedLabel { get; protected set; }
    public TextRuntime TimeSurvivedValue { get; protected set; }
    public PillButtonGum PlayAgainButton { get; protected set; }

    public GameOverGum(InteractiveGue visual) : base(visual)
    {
    }
    public GameOverGum()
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
        ScoreRow = this.Visual?.GetGraphicalUiElementByName("ScoreRow") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        ScoreValue = this.Visual?.GetGraphicalUiElementByName("ScoreValue") as global::MonoGameGum.GueDeriving.TextRuntime;
        BestStreakRow = this.Visual?.GetGraphicalUiElementByName("BestStreakRow") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        BestStreakLabel = this.Visual?.GetGraphicalUiElementByName("BestStreakLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        BestStreakValue = this.Visual?.GetGraphicalUiElementByName("BestStreakValue") as global::MonoGameGum.GueDeriving.TextRuntime;
        BallsClearedRow = this.Visual?.GetGraphicalUiElementByName("BallsClearedRow") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        BallsClearedLabel = this.Visual?.GetGraphicalUiElementByName("BallsClearedLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        BallsClearedValue = this.Visual?.GetGraphicalUiElementByName("BallsClearedValue") as global::MonoGameGum.GueDeriving.TextRuntime;
        TimeSurvivedRow = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedRow") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        TimeSurvivedLabel = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedLabel") as global::MonoGameGum.GueDeriving.TextRuntime;
        TimeSurvivedValue = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedValue") as global::MonoGameGum.GueDeriving.TextRuntime;
        PlayAgainButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.TryGetFrameworkElementByName<PillButtonGum>(this.Visual,"PlayAgainButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
