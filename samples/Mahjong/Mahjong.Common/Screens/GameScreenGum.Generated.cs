//Code for GameScreenGum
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
namespace Mahjong.Screens;
[global::Gum.DataTypes.GumElement("GameScreenGum")]
partial class GameScreenGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("GameScreenGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new GameScreenGum(visual);
            visual.Width = 0;
            visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.Height = 0;
            visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(GameScreenGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("GameScreenGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum Orientation
    {
        Portrait,
        Landscape,
    }

    Orientation? _orientationState;
    public Orientation? OrientationState
    {
        get => _orientationState;
        set
        {
            _orientationState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("Orientation"))
                {
                    var category = Visual.Categories["Orientation"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "Orientation");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public IconButtonGum PauseButton { get; protected set; }
    public IconButtonGum SettingsButton { get; protected set; }
    public TextRuntime LevelText { get; protected set; }
    public TextRuntime StatsText { get; protected set; }
    public TextRuntime MessageText { get; protected set; }
    public RoundButtonGum HintButton { get; protected set; }
    public RoundButtonGum UndoButton { get; protected set; }
    public RoundButtonGum ShuffleButton { get; protected set; }
    public WinOverlayGum WinOverlay { get; protected set; }
    public NoMovesOverlayGum NoMovesOverlay { get; protected set; }
    public SettingsOverlayGum SettingsOverlay { get; protected set; }
    public PauseOverlayGum PauseOverlay { get; protected set; }

    public GameScreenGum(InteractiveGue visual) : base(visual)
    {
    }
    public GameScreenGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        PauseButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<IconButtonGum>(this.Visual,"PauseButton");
        SettingsButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<IconButtonGum>(this.Visual,"SettingsButton");
        LevelText = this.Visual?.GetGraphicalUiElementByName("LevelText") as global::Gum.GueDeriving.TextRuntime;
        StatsText = this.Visual?.GetGraphicalUiElementByName("StatsText") as global::Gum.GueDeriving.TextRuntime;
        MessageText = this.Visual?.GetGraphicalUiElementByName("MessageText") as global::Gum.GueDeriving.TextRuntime;
        HintButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<RoundButtonGum>(this.Visual,"HintButton");
        UndoButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<RoundButtonGum>(this.Visual,"UndoButton");
        ShuffleButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<RoundButtonGum>(this.Visual,"ShuffleButton");
        WinOverlay = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<WinOverlayGum>(this.Visual,"WinOverlay");
        NoMovesOverlay = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<NoMovesOverlayGum>(this.Visual,"NoMovesOverlay");
        SettingsOverlay = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<SettingsOverlayGum>(this.Visual,"SettingsOverlay");
        PauseOverlay = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PauseOverlayGum>(this.Visual,"PauseOverlay");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
