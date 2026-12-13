//Code for Controls/ExpanderStandard (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using Mahjong.Components.Elements;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ExpanderStandard", FormsType = typeof(global::Gum.Forms.Controls.Expander))]
partial class ExpanderStandard : global::Gum.Forms.Controls.Expander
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ExpanderStandard");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ExpanderStandard(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ExpanderStandard)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.Expander)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ExpanderStandard", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ExpanderCategory
    {
        Collapsed,
        Expanded,
        DisabledCollapsed,
        DisabledExpanded,
    }

    ExpanderCategory? _expanderCategoryState;
    public ExpanderCategory? ExpanderCategoryState
    {
        get => _expanderCategoryState;
        set
        {
            _expanderCategoryState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("ExpanderCategory"))
                {
                    var category = Visual.Categories["ExpanderCategory"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "ExpanderCategory");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public ContainerRuntime HeaderContainer { get; protected set; }
    public RectangleRuntime HeaderBackground { get; protected set; }
    public Icon ArrowIndicator { get; protected set; }
    public TextRuntime TextInstance { get; protected set; }
    public ContainerRuntime ContentContainer { get; protected set; }


    public ExpanderStandard(InteractiveGue visual) : base(visual)
    {
    }
    public ExpanderStandard()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        HeaderContainer = this.Visual?.GetGraphicalUiElementByName("HeaderContainer") as global::Gum.GueDeriving.ContainerRuntime;
        HeaderBackground = this.Visual?.GetGraphicalUiElementByName("HeaderBackground") as global::Gum.GueDeriving.RectangleRuntime;
        ArrowIndicator = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Icon>(this.Visual,"ArrowIndicator");
        TextInstance = this.Visual?.GetGraphicalUiElementByName("TextInstance") as global::Gum.GueDeriving.TextRuntime;
        ContentContainer = this.Visual?.GetGraphicalUiElementByName("ContentContainer") as global::Gum.GueDeriving.ContainerRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
