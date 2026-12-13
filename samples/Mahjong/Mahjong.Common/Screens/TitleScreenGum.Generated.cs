//Code for TitleScreenGum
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
[global::Gum.DataTypes.GumElement("TitleScreenGum")]
partial class TitleScreenGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("TitleScreenGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new TitleScreenGum(visual);
            visual.Width = 0;
            visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.Height = 0;
            visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(TitleScreenGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("TitleScreenGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public FeltGum Felt { get; protected set; }
    public TileGum TileLeft { get; protected set; }
    public TileGum TileCenter { get; protected set; }
    public TileGum TileRight { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public PillButtonGum PlayButton { get; protected set; }

    public TitleScreenGum(InteractiveGue visual) : base(visual)
    {
    }
    public TitleScreenGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Felt = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<FeltGum>(this.Visual,"Felt");
        TileLeft = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<TileGum>(this.Visual,"TileLeft");
        TileCenter = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<TileGum>(this.Visual,"TileCenter");
        TileRight = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<TileGum>(this.Visual,"TileRight");
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        PlayButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"PlayButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
