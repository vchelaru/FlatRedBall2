//Code for PlayfieldGum (Container)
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
[global::Gum.DataTypes.GumElement("PlayfieldGum")]
partial class PlayfieldGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PlayfieldGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PlayfieldGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PlayfieldGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PlayfieldGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Field { get; protected set; }

    public PlayfieldGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public PlayfieldGum() : base(new ContainerRuntime())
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
            this.Visual.Height = 900f;
            this.Visual.Width = 480f;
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
        Field = new global::Gum.GueDeriving.RectangleRuntime();
        Field.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Field.ElementSave != null) Field.AddStatesAndCategoriesRecursivelyToGue(Field.ElementSave);
        if (Field.ElementSave != null)
        {
            if ((object)this.Field is global::Gum.Wireframe.InteractiveGue FieldInteractive) FieldInteractive.ExposeChildrenEvents = false;
            this.Field.Alpha2 = 255;
            this.Field.Blue2 = 0;
            this.Field.DropshadowOffsetY = 3f;
            this.Field.GradientInnerRadius = 50f;
            this.Field.GradientOuterRadius = 100f;
            this.Field.GradientX2 = 100f;
            this.Field.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Field.GradientY2 = 100f;
            this.Field.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Field.Green2 = 255;
            this.Field.Red2 = 255;
            this.Field.StrokeWidth = 2f;
        }
        Field.AfterFullCreation();
        Field.Tag = this.Visual.ElementSave?.GetInstance("Field");
        Field.ElementGueContainingThis = this.Visual;
        Field.Name = "Field";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Field = this.Visual?.GetGraphicalUiElementByName("Field") as global::Gum.GueDeriving.RectangleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("PlayfieldGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Field);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Field.CornerRadius = 12f;
        this.Field.FillBlue = 64;
        this.Field.FillGreen = 35;
        this.Field.FillRed = 27;
        this.Field.Height = -62f;
        this.Field.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Field.IsFilled = true;
        this.Field.StrokeWidth = 0f;
        this.Field.Width = -28f;
        this.Field.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Field.X = 0f;
        this.Field.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Field.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Field.Y = 0f;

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
