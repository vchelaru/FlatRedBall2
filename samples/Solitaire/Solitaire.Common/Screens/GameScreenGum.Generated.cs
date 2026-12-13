//Code for GameScreenGum
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using Solitaire.Components;
using Solitaire.Components.Controls;
using System.Linq;
namespace Solitaire.Screens;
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
    public RectangleRuntime StockSlot { get; protected set; }
    public RectangleRuntime WasteSlot { get; protected set; }
    public FoundationSlot Foundation0 { get; protected set; }
    public FoundationSlot Foundation1 { get; protected set; }
    public FoundationSlot Foundation2 { get; protected set; }
    public FoundationSlot Foundation3 { get; protected set; }
    public RectangleRuntime Tableau0 { get; protected set; }
    public RectangleRuntime Tableau1 { get; protected set; }
    public RectangleRuntime Tableau2 { get; protected set; }
    public RectangleRuntime Tableau3 { get; protected set; }
    public RectangleRuntime Tableau4 { get; protected set; }
    public RectangleRuntime Tableau5 { get; protected set; }
    public RectangleRuntime Tableau6 { get; protected set; }
    public RectangleRuntime Felt { get; protected set; }
    public ContainerRuntime StockWasteContainer { get; protected set; }
    public ContainerRuntime FoundationContainer { get; protected set; }
    public ContainerRuntime TableauContainer { get; protected set; }
    public HudButton RestartGameButton { get; protected set; }
    public HudButton FullscreenButton { get; protected set; }

    public GameScreenGum(InteractiveGue visual) : base(visual)
    {
    }
    public GameScreenGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        StockSlot = this.Visual?.GetGraphicalUiElementByName("StockSlot") as global::Gum.GueDeriving.RectangleRuntime;
        WasteSlot = this.Visual?.GetGraphicalUiElementByName("WasteSlot") as global::Gum.GueDeriving.RectangleRuntime;
        Foundation0 = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<FoundationSlot>(this.Visual,"Foundation0");
        Foundation1 = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<FoundationSlot>(this.Visual,"Foundation1");
        Foundation2 = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<FoundationSlot>(this.Visual,"Foundation2");
        Foundation3 = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<FoundationSlot>(this.Visual,"Foundation3");
        Tableau0 = this.Visual?.GetGraphicalUiElementByName("Tableau0") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau1 = this.Visual?.GetGraphicalUiElementByName("Tableau1") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau2 = this.Visual?.GetGraphicalUiElementByName("Tableau2") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau3 = this.Visual?.GetGraphicalUiElementByName("Tableau3") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau4 = this.Visual?.GetGraphicalUiElementByName("Tableau4") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau5 = this.Visual?.GetGraphicalUiElementByName("Tableau5") as global::Gum.GueDeriving.RectangleRuntime;
        Tableau6 = this.Visual?.GetGraphicalUiElementByName("Tableau6") as global::Gum.GueDeriving.RectangleRuntime;
        Felt = this.Visual?.GetGraphicalUiElementByName("Felt") as global::Gum.GueDeriving.RectangleRuntime;
        StockWasteContainer = this.Visual?.GetGraphicalUiElementByName("StockWasteContainer") as global::Gum.GueDeriving.ContainerRuntime;
        FoundationContainer = this.Visual?.GetGraphicalUiElementByName("FoundationContainer") as global::Gum.GueDeriving.ContainerRuntime;
        TableauContainer = this.Visual?.GetGraphicalUiElementByName("TableauContainer") as global::Gum.GueDeriving.ContainerRuntime;
        RestartGameButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<HudButton>(this.Visual,"RestartGameButton");
        FullscreenButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<HudButton>(this.Visual,"FullscreenButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
