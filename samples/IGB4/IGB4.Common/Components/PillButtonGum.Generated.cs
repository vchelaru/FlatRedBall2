//Code for PillButtonGum (Container)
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
[global::Gum.DataTypes.GumElement("PillButtonGum")]
partial class PillButtonGum : global::Gum.Forms.Controls.Button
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PillButtonGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PillButtonGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PillButtonGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PillButtonGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ButtonCategory
    {
        Enabled,
        Disabled,
        Highlighted,
        Pushed,
        HighlightedFocused,
        Focused,
        DisabledFocused,
    }

    private ButtonCategory? _buttonCategoryState;
    public ButtonCategory? ButtonCategoryState
    {
        get => _buttonCategoryState;
        set
        {
            _buttonCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ButtonCategory.Enabled:
                        this.Background.FillAlpha = 255;
                        this.Background.FillBlue = 114;
                        this.Background.FillGreen = 61;
                        this.Background.FillRed = 74;
                        this.FocusRing.Visible = false;
                        this.TextInstance.Blue = 250;
                        this.TextInstance.Green = 230;
                        this.TextInstance.Red = 235;
                        break;
                    case ButtonCategory.Disabled:
                        this.Background.FillAlpha = 130;
                        this.Background.FillBlue = 114;
                        this.Background.FillGreen = 61;
                        this.Background.FillRed = 74;
                        this.FocusRing.Visible = false;
                        this.TextInstance.Blue = 250;
                        this.TextInstance.Green = 230;
                        this.TextInstance.Red = 235;
                        break;
                    case ButtonCategory.Highlighted:
                        this.Background.FillAlpha = 255;
                        this.Background.FillBlue = 146;
                        this.Background.FillGreen = 80;
                        this.Background.FillRed = 96;
                        this.FocusRing.Visible = false;
                        this.TextInstance.Blue = 250;
                        this.TextInstance.Green = 230;
                        this.TextInstance.Red = 235;
                        break;
                    case ButtonCategory.Pushed:
                        this.Background.FillAlpha = 255;
                        this.Background.FillBlue = 172;
                        this.Background.FillGreen = 150;
                        this.Background.FillRed = 226;
                        this.FocusRing.Visible = true;
                        this.TextInstance.Blue = 92;
                        this.TextInstance.Green = 46;
                        this.TextInstance.Red = 58;
                        break;
                    case ButtonCategory.HighlightedFocused:
                        this.Background.FillAlpha = 255;
                        this.Background.FillBlue = 212;
                        this.Background.FillGreen = 198;
                        this.Background.FillRed = 250;
                        this.FocusRing.Visible = true;
                        this.TextInstance.Blue = 92;
                        this.TextInstance.Green = 46;
                        this.TextInstance.Red = 58;
                        break;
                    case ButtonCategory.Focused:
                        this.Background.FillAlpha = 255;
                        this.Background.FillBlue = 200;
                        this.Background.FillGreen = 182;
                        this.Background.FillRed = 247;
                        this.FocusRing.Visible = true;
                        this.TextInstance.Blue = 92;
                        this.TextInstance.Green = 46;
                        this.TextInstance.Red = 58;
                        break;
                    case ButtonCategory.DisabledFocused:
                        this.Background.FillAlpha = 130;
                        this.Background.FillBlue = 200;
                        this.Background.FillGreen = 182;
                        this.Background.FillRed = 247;
                        this.FocusRing.Visible = true;
                        this.TextInstance.Blue = 92;
                        this.TextInstance.Green = 46;
                        this.TextInstance.Red = 58;
                        break;
                }
            }
        }
    }
    public RectangleRuntime FocusRing { get; protected set; }
    public RectangleRuntime Background { get; protected set; }
    public TextRuntime TextInstance { get; protected set; }


    public PillButtonGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public PillButtonGum() : base(new ContainerRuntime())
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
            this.Visual.Height = 48f;
            this.Visual.Width = 220f;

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
        FocusRing = new global::Gum.GueDeriving.RectangleRuntime();
        FocusRing.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (FocusRing.ElementSave != null) FocusRing.AddStatesAndCategoriesRecursivelyToGue(FocusRing.ElementSave);
        if (FocusRing.ElementSave != null)
        {
            if ((object)this.FocusRing is global::Gum.Wireframe.InteractiveGue FocusRingInteractive) FocusRingInteractive.ExposeChildrenEvents = false;
            this.FocusRing.Alpha2 = 255;
            this.FocusRing.Blue2 = 0;
            this.FocusRing.DropshadowOffsetY = 3f;
            this.FocusRing.GradientInnerRadius = 50f;
            this.FocusRing.GradientOuterRadius = 100f;
            this.FocusRing.GradientX2 = 100f;
            this.FocusRing.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.FocusRing.GradientY2 = 100f;
            this.FocusRing.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.FocusRing.Green2 = 255;
            this.FocusRing.Red2 = 255;
            this.FocusRing.StrokeWidth = 2f;
        }
        FocusRing.AfterFullCreation();
        FocusRing.Tag = this.Visual.ElementSave?.GetInstance("FocusRing");
        FocusRing.ElementGueContainingThis = this.Visual;
        FocusRing.Name = "FocusRing";
        Background = new global::Gum.GueDeriving.RectangleRuntime();
        Background.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Background.ElementSave != null) Background.AddStatesAndCategoriesRecursivelyToGue(Background.ElementSave);
        if (Background.ElementSave != null)
        {
            if ((object)this.Background is global::Gum.Wireframe.InteractiveGue BackgroundInteractive) BackgroundInteractive.ExposeChildrenEvents = false;
            this.Background.Alpha2 = 255;
            this.Background.Blue2 = 0;
            this.Background.DropshadowOffsetY = 3f;
            this.Background.GradientInnerRadius = 50f;
            this.Background.GradientOuterRadius = 100f;
            this.Background.GradientX2 = 100f;
            this.Background.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Background.GradientY2 = 100f;
            this.Background.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Background.Green2 = 255;
            this.Background.Red2 = 255;
            this.Background.StrokeWidth = 2f;
        }
        Background.AfterFullCreation();
        Background.Tag = this.Visual.ElementSave?.GetInstance("Background");
        Background.ElementGueContainingThis = this.Visual;
        Background.Name = "Background";
        TextInstance = new global::Gum.GueDeriving.TextRuntime();
        TextInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TextInstance.ElementSave != null) TextInstance.AddStatesAndCategoriesRecursivelyToGue(TextInstance.ElementSave);
        if (TextInstance.ElementSave != null)
        {
            this.TextInstance.ExposeChildrenEvents = false;
            this.TextInstance.CustomFontFile = @"";
            this.TextInstance.DropshadowAlpha = 255;
            this.TextInstance.DropshadowBlue = 0;
            this.TextInstance.DropshadowBlur = 3f;
            this.TextInstance.DropshadowGreen = 0;
            this.TextInstance.DropshadowOffsetX = 0f;
            this.TextInstance.DropshadowOffsetY = 3f;
            this.TextInstance.DropshadowRed = 0;
            this.TextInstance.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TextInstance.FontScale = 1f;
            this.TextInstance.FontSize = 18;
            this.TextInstance.HasDropshadow = false;
            this.TextInstance.Height = 50f;
            this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TextInstance.IsBold = false;
            this.TextInstance.IsItalic = false;
            this.TextInstance.LineHeightMultiplier = 1f;
            this.TextInstance.OutlineThickness = 0;
            this.TextInstance.Text = @"Hello";
            this.TextInstance.UseCustomFont = false;
            this.TextInstance.UseFontSmoothing = true;
            this.TextInstance.Width = 100f;
            this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TextInstance.AfterFullCreation();
        TextInstance.Tag = this.Visual.ElementSave?.GetInstance("TextInstance");
        TextInstance.ElementGueContainingThis = this.Visual;
        TextInstance.Name = "TextInstance";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        FocusRing = this.Visual?.GetGraphicalUiElementByName("FocusRing") as global::Gum.GueDeriving.RectangleRuntime;
        Background = this.Visual?.GetGraphicalUiElementByName("Background") as global::Gum.GueDeriving.RectangleRuntime;
        TextInstance = this.Visual?.GetGraphicalUiElementByName("TextInstance") as global::Gum.GueDeriving.TextRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("PillButtonGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.FocusRing);
        this.Visual.AddChild(this.Background);
        this.Visual.AddChild(this.TextInstance);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.FocusRing.CornerRadius = 29f;
        this.FocusRing.Height = 10f;
        this.FocusRing.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.FocusRing.IsFilled = false;
        this.FocusRing.StrokeBlue = 200;
        this.FocusRing.StrokeGreen = 182;
        this.FocusRing.StrokeRed = 247;
        this.FocusRing.StrokeWidth = 3f;
        this.FocusRing.Visible = false;
        this.FocusRing.Width = 10f;
        this.FocusRing.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.FocusRing.X = 0f;
        this.FocusRing.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.FocusRing.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.FocusRing.Y = 0f;
        this.FocusRing.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.FocusRing.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.Background.CornerRadius = 24f;
        this.Background.FillBlue = 114;
        this.Background.FillGreen = 61;
        this.Background.FillRed = 74;
        this.Background.Height = 0f;
        this.Background.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Background.IsFilled = true;
        this.Background.StrokeWidth = 0f;
        this.Background.Width = 0f;
        this.Background.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.TextInstance.Blue = 250;
        this.TextInstance.FontSize = 22;
        this.TextInstance.Green = 230;
        this.TextInstance.Height = 0f;
        this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        ((TextRuntime)this.TextInstance).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TextInstance.Red = 235;
        this.TextInstance.Text = @"Button";
        ((TextRuntime)this.TextInstance).VerticalAlignment = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TextInstance.Width = 0f;
        this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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
