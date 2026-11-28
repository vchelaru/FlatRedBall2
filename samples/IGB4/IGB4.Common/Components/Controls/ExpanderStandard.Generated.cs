//Code for Controls/ExpanderStandard (Container)
using Gum.Converters;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components.Elements;
using MonoGameGum;
using MonoGameGum.GueDeriving;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
partial class ExpanderStandard : global::Gum.Forms.Controls.Expander
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::MonoGameGum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("Controls/ExpanderStandard") ?? throw new System.InvalidOperationException("Could not find an element named Controls/ExpanderStandard - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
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

    public string Header
    {
        get => TextInstance.Text;
        set => TextInstance.Text = value;
    }

    public ExpanderStandard(InteractiveGue visual) : base(visual)
    {
    }
    public ExpanderStandard()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        HeaderContainer = this.Visual?.GetGraphicalUiElementByName("HeaderContainer") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        HeaderBackground = this.Visual?.GetGraphicalUiElementByName("HeaderBackground") as global::MonoGameGum.GueDeriving.RectangleRuntime;
        ArrowIndicator = global::Gum.Forms.GraphicalUiElementFormsExtensions.TryGetFrameworkElementByName<Icon>(this.Visual,"ArrowIndicator");
        TextInstance = this.Visual?.GetGraphicalUiElementByName("TextInstance") as global::MonoGameGum.GueDeriving.TextRuntime;
        ContentContainer = this.Visual?.GetGraphicalUiElementByName("ContentContainer") as global::MonoGameGum.GueDeriving.ContainerRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
