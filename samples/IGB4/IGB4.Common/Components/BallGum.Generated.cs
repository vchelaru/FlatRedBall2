//Code for BallGum (Container)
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
[global::Gum.DataTypes.GumElement("BallGum")]
partial class BallGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("BallGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new BallGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(BallGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("BallGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum BallColorCategory
    {
        Pink,
        Cranberry,
        SkyBlue,
        Orange,
        Butter,
    }

    BallColorCategory? _ballColorCategoryState;
    public BallColorCategory? BallColorCategoryState
    {
        get => _ballColorCategoryState;
        set
        {
            _ballColorCategoryState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("BallColorCategory"))
                {
                    var category = Visual.Categories["BallColorCategory"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "BallColorCategory");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public CircleRuntime Circle { get; protected set; }
    public CircleRuntime Outline { get; protected set; }
    public RectangleRuntime Highlight { get; protected set; }
    public CircleRuntime Sparkle { get; protected set; }

    public BallGum(InteractiveGue visual) : base(visual)
    {
    }
    public BallGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Circle = this.Visual?.GetGraphicalUiElementByName("Circle") as global::Gum.GueDeriving.CircleRuntime;
        Outline = this.Visual?.GetGraphicalUiElementByName("Outline") as global::Gum.GueDeriving.CircleRuntime;
        Highlight = this.Visual?.GetGraphicalUiElementByName("Highlight") as global::Gum.GueDeriving.RectangleRuntime;
        Sparkle = this.Visual?.GetGraphicalUiElementByName("Sparkle") as global::Gum.GueDeriving.CircleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
