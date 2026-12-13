//Code for ScorePopupGum (Container)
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
[global::Gum.DataTypes.GumElement("ScorePopupGum")]
partial class ScorePopupGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("ScorePopupGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ScorePopupGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ScorePopupGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("ScorePopupGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public TextRuntime AmountText { get; protected set; }

    public ScorePopupGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ScorePopupGum() : base(new ContainerRuntime())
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
            this.Visual.Height = 0f;
            this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
            this.Visual.Width = 0f;
            this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
            this.Visual.X = 0f;
            this.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
            this.Visual.Y = 0f;
            this.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
            this.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;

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
        AmountText = new global::Gum.GueDeriving.TextRuntime();
        AmountText.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (AmountText.ElementSave != null) AmountText.AddStatesAndCategoriesRecursivelyToGue(AmountText.ElementSave);
        if (AmountText.ElementSave != null)
        {
            this.AmountText.ExposeChildrenEvents = false;
            this.AmountText.CustomFontFile = @"";
            this.AmountText.DropshadowAlpha = 255;
            this.AmountText.DropshadowBlue = 0;
            this.AmountText.DropshadowBlur = 3f;
            this.AmountText.DropshadowGreen = 0;
            this.AmountText.DropshadowOffsetX = 0f;
            this.AmountText.DropshadowOffsetY = 3f;
            this.AmountText.DropshadowRed = 0;
            this.AmountText.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.AmountText.FontScale = 1f;
            this.AmountText.FontSize = 18;
            this.AmountText.HasDropshadow = false;
            this.AmountText.Height = 50f;
            this.AmountText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.AmountText.IsBold = false;
            this.AmountText.IsItalic = false;
            this.AmountText.LineHeightMultiplier = 1f;
            this.AmountText.OutlineThickness = 0;
            this.AmountText.Text = @"Hello";
            this.AmountText.UseCustomFont = false;
            this.AmountText.UseFontSmoothing = true;
            this.AmountText.Width = 100f;
            this.AmountText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        AmountText.AfterFullCreation();
        AmountText.Tag = this.Visual.ElementSave?.GetInstance("AmountText");
        AmountText.ElementGueContainingThis = this.Visual;
        AmountText.Name = "AmountText";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        AmountText = this.Visual?.GetGraphicalUiElementByName("AmountText") as global::Gum.GueDeriving.TextRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("ScorePopupGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.AmountText);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.AmountText.Blue = 200;
        this.AmountText.FontSize = 24;
        this.AmountText.Green = 182;
        this.AmountText.Height = 0f;
        this.AmountText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.AmountText.OutlineThickness = 2;
        this.AmountText.Red = 247;
        this.AmountText.Text = @"+0";
        this.AmountText.Width = 0f;
        this.AmountText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;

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
