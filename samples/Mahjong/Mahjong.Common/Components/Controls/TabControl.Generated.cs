//Code for Controls/TabControl (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Mahjong.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/TabControl", FormsType = typeof(global::Gum.Forms.Controls.TabControl))]
partial class TabControl : global::Gum.Forms.Controls.TabControl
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/TabControl");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new TabControl(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(TabControl)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.TabControl)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/TabControl", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime InnerPanelInstance { get; protected set; }
    public NineSliceRuntime ContentBackground { get; protected set; }
    public ContainerRuntime ContentPanelInstance { get; protected set; }

    public TabControl(InteractiveGue visual) : base(visual)
    {
    }
    public TabControl()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        InnerPanelInstance = this.Visual?.GetGraphicalUiElementByName("InnerPanelInstance") as global::Gum.GueDeriving.ContainerRuntime;
        ContentBackground = this.Visual?.GetGraphicalUiElementByName("ContentBackground") as global::Gum.GueDeriving.NineSliceRuntime;
        ContentPanelInstance = this.Visual?.GetGraphicalUiElementByName("ContentPanelInstance") as global::Gum.GueDeriving.ContainerRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
