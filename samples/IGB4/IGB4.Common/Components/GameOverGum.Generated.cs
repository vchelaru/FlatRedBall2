//Code for GameOverGum (Container)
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
[global::Gum.DataTypes.GumElement("GameOverGum")]
partial class GameOverGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("GameOverGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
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
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::Gum.GueDeriving.RectangleRuntime;
        Panel = this.Visual?.GetGraphicalUiElementByName("Panel") as global::Gum.GueDeriving.ContainerRuntime;
        PanelBackground = this.Visual?.GetGraphicalUiElementByName("PanelBackground") as global::Gum.GueDeriving.RectangleRuntime;
        Content = this.Visual?.GetGraphicalUiElementByName("Content") as global::Gum.GueDeriving.ContainerRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        ScoreRow = this.Visual?.GetGraphicalUiElementByName("ScoreRow") as global::Gum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::Gum.GueDeriving.TextRuntime;
        ScoreValue = this.Visual?.GetGraphicalUiElementByName("ScoreValue") as global::Gum.GueDeriving.TextRuntime;
        BestStreakRow = this.Visual?.GetGraphicalUiElementByName("BestStreakRow") as global::Gum.GueDeriving.ContainerRuntime;
        BestStreakLabel = this.Visual?.GetGraphicalUiElementByName("BestStreakLabel") as global::Gum.GueDeriving.TextRuntime;
        BestStreakValue = this.Visual?.GetGraphicalUiElementByName("BestStreakValue") as global::Gum.GueDeriving.TextRuntime;
        BallsClearedRow = this.Visual?.GetGraphicalUiElementByName("BallsClearedRow") as global::Gum.GueDeriving.ContainerRuntime;
        BallsClearedLabel = this.Visual?.GetGraphicalUiElementByName("BallsClearedLabel") as global::Gum.GueDeriving.TextRuntime;
        BallsClearedValue = this.Visual?.GetGraphicalUiElementByName("BallsClearedValue") as global::Gum.GueDeriving.TextRuntime;
        TimeSurvivedRow = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedRow") as global::Gum.GueDeriving.ContainerRuntime;
        TimeSurvivedLabel = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedLabel") as global::Gum.GueDeriving.TextRuntime;
        TimeSurvivedValue = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedValue") as global::Gum.GueDeriving.TextRuntime;
        PlayAgainButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"PlayAgainButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
