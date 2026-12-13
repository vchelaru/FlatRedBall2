//Code for TileGum (Container)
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
[global::Gum.DataTypes.GumElement("TileGum")]
partial class TileGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("TileGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new TileGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(TileGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("TileGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum Selection
    {
        None,
        Selected,
        Hinted,
    }

    Selection? _selectionState;
    public Selection? SelectionState
    {
        get => _selectionState;
        set
        {
            _selectionState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("Selection"))
                {
                    var category = Visual.Categories["Selection"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "Selection");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public RectangleRuntime Edge { get; protected set; }
    public RectangleRuntime Body { get; protected set; }
    public RectangleRuntime FaceFrame { get; protected set; }
    public TextRuntime FaceText { get; protected set; }
    public TextRuntime SuitText { get; protected set; }
    public RectangleRuntime Highlight { get; protected set; }
    public RectangleRuntime Dim { get; protected set; }

    public TileGum(InteractiveGue visual) : base(visual)
    {
    }
    public TileGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Edge = this.Visual?.GetGraphicalUiElementByName("Edge") as global::Gum.GueDeriving.RectangleRuntime;
        Body = this.Visual?.GetGraphicalUiElementByName("Body") as global::Gum.GueDeriving.RectangleRuntime;
        FaceFrame = this.Visual?.GetGraphicalUiElementByName("FaceFrame") as global::Gum.GueDeriving.RectangleRuntime;
        FaceText = this.Visual?.GetGraphicalUiElementByName("FaceText") as global::Gum.GueDeriving.TextRuntime;
        SuitText = this.Visual?.GetGraphicalUiElementByName("SuitText") as global::Gum.GueDeriving.TextRuntime;
        Highlight = this.Visual?.GetGraphicalUiElementByName("Highlight") as global::Gum.GueDeriving.RectangleRuntime;
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::Gum.GueDeriving.RectangleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
