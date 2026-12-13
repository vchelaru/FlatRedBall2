//Code for NoMovesOverlayGum (Container)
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
namespace Mahjong.Components;
[global::Gum.DataTypes.GumElement("NoMovesOverlayGum")]
partial class NoMovesOverlayGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("NoMovesOverlayGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new NoMovesOverlayGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(NoMovesOverlayGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("NoMovesOverlayGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ShuffleAvailability
    {
        CanShuffle,
        CannotShuffle,
    }

    ShuffleAvailability? _shuffleAvailabilityState;
    public ShuffleAvailability? ShuffleAvailabilityState
    {
        get => _shuffleAvailabilityState;
        set
        {
            _shuffleAvailabilityState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("ShuffleAvailability"))
                {
                    var category = Visual.Categories["ShuffleAvailability"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "ShuffleAvailability");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public RectangleRuntime Shade { get; protected set; }
    public RectangleRuntime Card { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public TextRuntime MessageText { get; protected set; }
    public ContainerRuntime ButtonStack { get; protected set; }
    public PrimaryButtonGum ShuffleButton { get; protected set; }
    public OutlineButtonGum UndoButton { get; protected set; }
    public OutlineButtonGum RestartButton { get; protected set; }

    public NoMovesOverlayGum(InteractiveGue visual) : base(visual)
    {
    }
    public NoMovesOverlayGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Shade = this.Visual?.GetGraphicalUiElementByName("Shade") as global::Gum.GueDeriving.RectangleRuntime;
        Card = this.Visual?.GetGraphicalUiElementByName("Card") as global::Gum.GueDeriving.RectangleRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        MessageText = this.Visual?.GetGraphicalUiElementByName("MessageText") as global::Gum.GueDeriving.TextRuntime;
        ButtonStack = this.Visual?.GetGraphicalUiElementByName("ButtonStack") as global::Gum.GueDeriving.ContainerRuntime;
        ShuffleButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PrimaryButtonGum>(this.Visual,"ShuffleButton");
        UndoButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<OutlineButtonGum>(this.Visual,"UndoButton");
        RestartButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<OutlineButtonGum>(this.Visual,"RestartButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
