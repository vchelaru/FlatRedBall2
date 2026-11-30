//Code for AimDotGum (Container)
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
[global::Gum.DataTypes.GumElement("AimDotGum")]
partial class AimDotGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("AimDotGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new AimDotGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(AimDotGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("AimDotGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public CircleRuntime Dot { get; protected set; }

    public AimDotGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public AimDotGum() : base(new ContainerRuntime())
    {

        var wasSuspended = global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended;
        global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = true;
        try
        {
            var elementSave = GetGumElementSave();
            if (elementSave != null)
            {
                this.Visual.Tag = elementSave;
                this.Visual.ElementSave = elementSave;
                global::GumRuntime.ElementSaveExtensions.AddStatesAndCategoriesRecursivelyToGue(this.Visual, elementSave);
            }
            if (this.Visual.ElementSave != null)
            {
                ((global::Gum.GueDeriving.ContainerRuntime)this.Visual).IsRenderTarget = false;
                 
            }
            this.Visual.Height = 6f;
            this.Visual.Width = 6f;
            this.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
            this.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;

            InitializeInstances();

            ApplyDefaultVariables();
            AssignParents();
            if (elementSave != null)
            {
                var referenceGraph = global::GumRuntime.VariableReferenceGraph.GetFor(elementSave);
                if (referenceGraph.HasRows) referenceGraph.ApplyAll(elementSave, this.Visual);
            }
            this.Visual.AfterFullCreation();
            ReactToGeneratedVisual();
        }
        finally
        {
            global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = wasSuspended;
        }
        if (!wasSuspended)
        {
            this.Visual.UpdateFontRecursive();
            this.Visual.UpdateLayout();
            this.Visual.ReevaluateLiveLayoutReferences();
        }
        CustomInitialize();
    }
    protected virtual void InitializeInstances()
    {
        Dot = new global::Gum.GueDeriving.CircleRuntime();
        Dot.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (Dot.ElementSave != null) Dot.AddStatesAndCategoriesRecursivelyToGue(Dot.ElementSave);
        if (Dot.ElementSave != null)
        {
            if ((object)this.Dot is global::Gum.Wireframe.InteractiveGue DotInteractive) DotInteractive.ExposeChildrenEvents = false;
            this.Dot.Alpha2 = 255;
            this.Dot.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.Dot.Blue2 = 0;
            this.Dot.DropshadowOffsetY = 3f;
            this.Dot.GradientInnerRadius = 50f;
            this.Dot.GradientOuterRadius = 100f;
            this.Dot.GradientX2 = 100f;
            this.Dot.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Dot.GradientY2 = 100f;
            this.Dot.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Dot.Green2 = 255;
            this.Dot.Red2 = 255;
            this.Dot.StrokeWidth = 2f;
        }
        Dot.AfterFullCreation();
        Dot.Tag = this.Visual.ElementSave?.GetInstance("Dot");
        Dot.ElementGueContainingThis = this.Visual;
        Dot.Name = "Dot";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Dot = this.Visual?.GetGraphicalUiElementByName("Dot") as global::Gum.GueDeriving.CircleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("AimDotGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Dot);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Dot.FillAlpha = 200;
        this.Dot.FillBlue = 255;
        this.Dot.FillGreen = 225;
        this.Dot.FillRed = 230;
        this.Dot.Height = 0f;
        this.Dot.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Dot.IsFilled = true;
        this.Dot.StrokeWidth = 0f;
        this.Dot.Width = 0f;
        this.Dot.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

    }
    private bool _isGeneratedVisualBuilt;
    protected override void ReactToVisualChanged()
    {
        if (_isGeneratedVisualBuilt) base.ReactToVisualChanged();
    }
    private void ReactToGeneratedVisual()
    {
        _isGeneratedVisualBuilt = true;
        ReactToVisualChanged();
    }
    partial void CustomInitialize();
}
