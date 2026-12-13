//Code for HudGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
[global::Gum.DataTypes.GumElement("HudGum")]
partial class HudGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("HudGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new HudGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(HudGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("HudGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime TopCap { get; protected set; }
    public ContainerRuntime ScoreGroup { get; protected set; }
    public TextRuntime ScoreLabel { get; protected set; }
    public TextRuntime ScoreText { get; protected set; }
    public ContainerRuntime MultiplierGroup { get; protected set; }
    public TextRuntime MultiplierLabel { get; protected set; }
    public TextRuntime MultiplierText { get; protected set; }
    public PillButtonGum PauseButton { get; protected set; }
    public RectangleRuntime PauseIconLeft { get; protected set; }
    public RectangleRuntime PauseIconRight { get; protected set; }

    public HudGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public HudGum() : base(new ContainerRuntime())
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
            this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            this.Visual.Width = 0f;
            this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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
        TopCap = new global::Gum.GueDeriving.RectangleRuntime();
        TopCap.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (TopCap.ElementSave != null) TopCap.AddStatesAndCategoriesRecursivelyToGue(TopCap.ElementSave);
        if (TopCap.ElementSave != null)
        {
            if ((object)this.TopCap is global::Gum.Wireframe.InteractiveGue TopCapInteractive) TopCapInteractive.ExposeChildrenEvents = false;
            this.TopCap.Alpha2 = 255;
            this.TopCap.Blue2 = 0;
            this.TopCap.DropshadowOffsetY = 3f;
            this.TopCap.GradientInnerRadius = 50f;
            this.TopCap.GradientOuterRadius = 100f;
            this.TopCap.GradientX2 = 100f;
            this.TopCap.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.TopCap.GradientY2 = 100f;
            this.TopCap.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.TopCap.Green2 = 255;
            this.TopCap.Red2 = 255;
            this.TopCap.StrokeWidth = 2f;
        }
        TopCap.AfterFullCreation();
        TopCap.Tag = this.Visual.ElementSave?.GetInstance("TopCap");
        TopCap.ElementGueContainingThis = this.Visual;
        TopCap.Name = "TopCap";
        ScoreGroup = new global::Gum.GueDeriving.ContainerRuntime();
        ScoreGroup.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (ScoreGroup.ElementSave != null) ScoreGroup.AddStatesAndCategoriesRecursivelyToGue(ScoreGroup.ElementSave);
        if (ScoreGroup.ElementSave != null)
        {
            this.ScoreGroup.IsRenderTarget = false;
        }
        ScoreGroup.AfterFullCreation();
        ScoreGroup.Tag = this.Visual.ElementSave?.GetInstance("ScoreGroup");
        ScoreGroup.ElementGueContainingThis = this.Visual;
        ScoreGroup.Name = "ScoreGroup";
        ScoreLabel = new global::Gum.GueDeriving.TextRuntime();
        ScoreLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (ScoreLabel.ElementSave != null) ScoreLabel.AddStatesAndCategoriesRecursivelyToGue(ScoreLabel.ElementSave);
        if (ScoreLabel.ElementSave != null)
        {
            this.ScoreLabel.ExposeChildrenEvents = false;
            this.ScoreLabel.CustomFontFile = @"";
            this.ScoreLabel.DropshadowAlpha = 255;
            this.ScoreLabel.DropshadowBlue = 0;
            this.ScoreLabel.DropshadowBlur = 3f;
            this.ScoreLabel.DropshadowGreen = 0;
            this.ScoreLabel.DropshadowOffsetX = 0f;
            this.ScoreLabel.DropshadowOffsetY = 3f;
            this.ScoreLabel.DropshadowRed = 0;
            this.ScoreLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.ScoreLabel.FontScale = 1f;
            this.ScoreLabel.FontSize = 18;
            this.ScoreLabel.HasDropshadow = false;
            this.ScoreLabel.Height = 50f;
            this.ScoreLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.ScoreLabel.IsBold = false;
            this.ScoreLabel.IsItalic = false;
            this.ScoreLabel.LineHeightMultiplier = 1f;
            this.ScoreLabel.OutlineThickness = 0;
            this.ScoreLabel.Text = @"Hello";
            this.ScoreLabel.UseCustomFont = false;
            this.ScoreLabel.UseFontSmoothing = true;
            this.ScoreLabel.Width = 100f;
            this.ScoreLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        ScoreLabel.AfterFullCreation();
        ScoreLabel.Tag = this.Visual.ElementSave?.GetInstance("ScoreLabel");
        ScoreLabel.ElementGueContainingThis = this.Visual;
        ScoreLabel.Name = "ScoreLabel";
        ScoreText = new global::Gum.GueDeriving.TextRuntime();
        ScoreText.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (ScoreText.ElementSave != null) ScoreText.AddStatesAndCategoriesRecursivelyToGue(ScoreText.ElementSave);
        if (ScoreText.ElementSave != null)
        {
            this.ScoreText.ExposeChildrenEvents = false;
            this.ScoreText.CustomFontFile = @"";
            this.ScoreText.DropshadowAlpha = 255;
            this.ScoreText.DropshadowBlue = 0;
            this.ScoreText.DropshadowBlur = 3f;
            this.ScoreText.DropshadowGreen = 0;
            this.ScoreText.DropshadowOffsetX = 0f;
            this.ScoreText.DropshadowOffsetY = 3f;
            this.ScoreText.DropshadowRed = 0;
            this.ScoreText.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.ScoreText.FontScale = 1f;
            this.ScoreText.FontSize = 18;
            this.ScoreText.HasDropshadow = false;
            this.ScoreText.Height = 50f;
            this.ScoreText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.ScoreText.IsBold = false;
            this.ScoreText.IsItalic = false;
            this.ScoreText.LineHeightMultiplier = 1f;
            this.ScoreText.OutlineThickness = 0;
            this.ScoreText.Text = @"Hello";
            this.ScoreText.UseCustomFont = false;
            this.ScoreText.UseFontSmoothing = true;
            this.ScoreText.Width = 100f;
            this.ScoreText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        ScoreText.AfterFullCreation();
        ScoreText.Tag = this.Visual.ElementSave?.GetInstance("ScoreText");
        ScoreText.ElementGueContainingThis = this.Visual;
        ScoreText.Name = "ScoreText";
        MultiplierGroup = new global::Gum.GueDeriving.ContainerRuntime();
        MultiplierGroup.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (MultiplierGroup.ElementSave != null) MultiplierGroup.AddStatesAndCategoriesRecursivelyToGue(MultiplierGroup.ElementSave);
        if (MultiplierGroup.ElementSave != null)
        {
            this.MultiplierGroup.IsRenderTarget = false;
        }
        MultiplierGroup.AfterFullCreation();
        MultiplierGroup.Tag = this.Visual.ElementSave?.GetInstance("MultiplierGroup");
        MultiplierGroup.ElementGueContainingThis = this.Visual;
        MultiplierGroup.Name = "MultiplierGroup";
        MultiplierLabel = new global::Gum.GueDeriving.TextRuntime();
        MultiplierLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (MultiplierLabel.ElementSave != null) MultiplierLabel.AddStatesAndCategoriesRecursivelyToGue(MultiplierLabel.ElementSave);
        if (MultiplierLabel.ElementSave != null)
        {
            this.MultiplierLabel.ExposeChildrenEvents = false;
            this.MultiplierLabel.CustomFontFile = @"";
            this.MultiplierLabel.DropshadowAlpha = 255;
            this.MultiplierLabel.DropshadowBlue = 0;
            this.MultiplierLabel.DropshadowBlur = 3f;
            this.MultiplierLabel.DropshadowGreen = 0;
            this.MultiplierLabel.DropshadowOffsetX = 0f;
            this.MultiplierLabel.DropshadowOffsetY = 3f;
            this.MultiplierLabel.DropshadowRed = 0;
            this.MultiplierLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.MultiplierLabel.FontScale = 1f;
            this.MultiplierLabel.FontSize = 18;
            this.MultiplierLabel.HasDropshadow = false;
            this.MultiplierLabel.Height = 50f;
            this.MultiplierLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.MultiplierLabel.IsBold = false;
            this.MultiplierLabel.IsItalic = false;
            this.MultiplierLabel.LineHeightMultiplier = 1f;
            this.MultiplierLabel.OutlineThickness = 0;
            this.MultiplierLabel.Text = @"Hello";
            this.MultiplierLabel.UseCustomFont = false;
            this.MultiplierLabel.UseFontSmoothing = true;
            this.MultiplierLabel.Width = 100f;
            this.MultiplierLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        MultiplierLabel.AfterFullCreation();
        MultiplierLabel.Tag = this.Visual.ElementSave?.GetInstance("MultiplierLabel");
        MultiplierLabel.ElementGueContainingThis = this.Visual;
        MultiplierLabel.Name = "MultiplierLabel";
        MultiplierText = new global::Gum.GueDeriving.TextRuntime();
        MultiplierText.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (MultiplierText.ElementSave != null) MultiplierText.AddStatesAndCategoriesRecursivelyToGue(MultiplierText.ElementSave);
        if (MultiplierText.ElementSave != null)
        {
            this.MultiplierText.ExposeChildrenEvents = false;
            this.MultiplierText.CustomFontFile = @"";
            this.MultiplierText.DropshadowAlpha = 255;
            this.MultiplierText.DropshadowBlue = 0;
            this.MultiplierText.DropshadowBlur = 3f;
            this.MultiplierText.DropshadowGreen = 0;
            this.MultiplierText.DropshadowOffsetX = 0f;
            this.MultiplierText.DropshadowOffsetY = 3f;
            this.MultiplierText.DropshadowRed = 0;
            this.MultiplierText.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.MultiplierText.FontScale = 1f;
            this.MultiplierText.FontSize = 18;
            this.MultiplierText.HasDropshadow = false;
            this.MultiplierText.Height = 50f;
            this.MultiplierText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.MultiplierText.IsBold = false;
            this.MultiplierText.IsItalic = false;
            this.MultiplierText.LineHeightMultiplier = 1f;
            this.MultiplierText.OutlineThickness = 0;
            this.MultiplierText.Text = @"Hello";
            this.MultiplierText.UseCustomFont = false;
            this.MultiplierText.UseFontSmoothing = true;
            this.MultiplierText.Width = 100f;
            this.MultiplierText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        MultiplierText.AfterFullCreation();
        MultiplierText.Tag = this.Visual.ElementSave?.GetInstance("MultiplierText");
        MultiplierText.ElementGueContainingThis = this.Visual;
        MultiplierText.Name = "MultiplierText";
        PauseButton = new IGB4.Components.PillButtonGum();
        PauseButton.Visual.Tag = this.Visual.ElementSave?.GetInstance("PauseButton");
        PauseButton.Visual.ElementGueContainingThis = this.Visual;
        PauseButton.Name = "PauseButton";
        PauseIconLeft = new global::Gum.GueDeriving.RectangleRuntime();
        PauseIconLeft.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (PauseIconLeft.ElementSave != null) PauseIconLeft.AddStatesAndCategoriesRecursivelyToGue(PauseIconLeft.ElementSave);
        if (PauseIconLeft.ElementSave != null)
        {
            if ((object)this.PauseIconLeft is global::Gum.Wireframe.InteractiveGue PauseIconLeftInteractive) PauseIconLeftInteractive.ExposeChildrenEvents = false;
            this.PauseIconLeft.Alpha2 = 255;
            this.PauseIconLeft.Blue2 = 0;
            this.PauseIconLeft.DropshadowOffsetY = 3f;
            this.PauseIconLeft.GradientInnerRadius = 50f;
            this.PauseIconLeft.GradientOuterRadius = 100f;
            this.PauseIconLeft.GradientX2 = 100f;
            this.PauseIconLeft.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PauseIconLeft.GradientY2 = 100f;
            this.PauseIconLeft.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PauseIconLeft.Green2 = 255;
            this.PauseIconLeft.Red2 = 255;
            this.PauseIconLeft.StrokeWidth = 2f;
        }
        PauseIconLeft.AfterFullCreation();
        PauseIconLeft.Tag = this.Visual.ElementSave?.GetInstance("PauseIconLeft");
        PauseIconLeft.ElementGueContainingThis = this.Visual;
        PauseIconLeft.Name = "PauseIconLeft";
        PauseIconRight = new global::Gum.GueDeriving.RectangleRuntime();
        PauseIconRight.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (PauseIconRight.ElementSave != null) PauseIconRight.AddStatesAndCategoriesRecursivelyToGue(PauseIconRight.ElementSave);
        if (PauseIconRight.ElementSave != null)
        {
            if ((object)this.PauseIconRight is global::Gum.Wireframe.InteractiveGue PauseIconRightInteractive) PauseIconRightInteractive.ExposeChildrenEvents = false;
            this.PauseIconRight.Alpha2 = 255;
            this.PauseIconRight.Blue2 = 0;
            this.PauseIconRight.DropshadowOffsetY = 3f;
            this.PauseIconRight.GradientInnerRadius = 50f;
            this.PauseIconRight.GradientOuterRadius = 100f;
            this.PauseIconRight.GradientX2 = 100f;
            this.PauseIconRight.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PauseIconRight.GradientY2 = 100f;
            this.PauseIconRight.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PauseIconRight.Green2 = 255;
            this.PauseIconRight.Red2 = 255;
            this.PauseIconRight.StrokeWidth = 2f;
        }
        PauseIconRight.AfterFullCreation();
        PauseIconRight.Tag = this.Visual.ElementSave?.GetInstance("PauseIconRight");
        PauseIconRight.ElementGueContainingThis = this.Visual;
        PauseIconRight.Name = "PauseIconRight";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        TopCap = this.Visual?.GetGraphicalUiElementByName("TopCap") as global::Gum.GueDeriving.RectangleRuntime;
        ScoreGroup = this.Visual?.GetGraphicalUiElementByName("ScoreGroup") as global::Gum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::Gum.GueDeriving.TextRuntime;
        ScoreText = this.Visual?.GetGraphicalUiElementByName("ScoreText") as global::Gum.GueDeriving.TextRuntime;
        MultiplierGroup = this.Visual?.GetGraphicalUiElementByName("MultiplierGroup") as global::Gum.GueDeriving.ContainerRuntime;
        MultiplierLabel = this.Visual?.GetGraphicalUiElementByName("MultiplierLabel") as global::Gum.GueDeriving.TextRuntime;
        MultiplierText = this.Visual?.GetGraphicalUiElementByName("MultiplierText") as global::Gum.GueDeriving.TextRuntime;
        PauseButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"PauseButton");
        PauseIconLeft = this.Visual?.GetGraphicalUiElementByName("PauseIconLeft") as global::Gum.GueDeriving.RectangleRuntime;
        PauseIconRight = this.Visual?.GetGraphicalUiElementByName("PauseIconRight") as global::Gum.GueDeriving.RectangleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("HudGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.TopCap);
        this.Visual.AddChild(this.ScoreGroup);
        ScoreGroup.AddChild(ScoreLabel);
        ScoreGroup.AddChild(ScoreText);
        this.Visual.AddChild(this.MultiplierGroup);
        MultiplierGroup.AddChild(MultiplierLabel);
        MultiplierGroup.AddChild(MultiplierText);
        this.Visual.AddChild(this.PauseButton.Visual);
        PauseButton.AddChild(PauseIconLeft);
        PauseButton.AddChild(PauseIconRight);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.TopCap.FillBlue = 92;
        this.TopCap.FillGreen = 46;
        this.TopCap.FillRed = 58;
        this.TopCap.Height = 0f;
        this.TopCap.IsFilled = true;
        this.TopCap.StrokeWidth = 0f;
        this.TopCap.Width = 480f;
        this.TopCap.X = 0f;
        this.TopCap.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TopCap.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.TopCap.Y = 0f;

        this.ScoreGroup.ChildrenLayout = global::Gum.Managers.ChildrenLayout.TopToBottomStack;
        this.ScoreGroup.Height = 0f;
        this.ScoreGroup.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreGroup.Width = 0f;
        this.ScoreGroup.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreGroup.X = 48f;
        this.ScoreGroup.Y = -41f;
        this.ScoreGroup.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.ScoreGroup.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.ScoreLabel.Blue = 240;
        this.ScoreLabel.FontSize = 11;
        this.ScoreLabel.Green = 162;
        this.ScoreLabel.Height = 0f;
        this.ScoreLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreLabel.Red = 185;
        this.ScoreLabel.Text = @"SCORE";
        this.ScoreLabel.Width = 0f;
        this.ScoreLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;

        this.ScoreText.Blue = 232;
        this.ScoreText.FontSize = 34;
        this.ScoreText.Green = 239;
        this.ScoreText.Height = 0f;
        this.ScoreText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreText.Red = 241;
        this.ScoreText.Text = @"0";
        this.ScoreText.Width = 0f;
        this.ScoreText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;

        this.MultiplierGroup.ChildrenLayout = global::Gum.Managers.ChildrenLayout.TopToBottomStack;
        this.MultiplierGroup.Height = 0f;
        this.MultiplierGroup.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.MultiplierGroup.Width = 0f;
        this.MultiplierGroup.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.MultiplierGroup.X = -48f;
        this.MultiplierGroup.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.MultiplierGroup.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.MultiplierGroup.Y = -41f;
        this.MultiplierGroup.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.MultiplierGroup.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.MultiplierLabel.Blue = 240;
        this.MultiplierLabel.FontSize = 11;
        this.MultiplierLabel.Green = 162;
        this.MultiplierLabel.Height = 0f;
        this.MultiplierLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        ((TextRuntime)this.MultiplierLabel).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.MultiplierLabel.Red = 185;
        this.MultiplierLabel.Text = @"MULTIPLIER";
        this.MultiplierLabel.Width = 0f;
        this.MultiplierLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.MultiplierLabel.X = 0f;
        this.MultiplierLabel.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.MultiplierLabel.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.MultiplierText.Blue = 200;
        this.MultiplierText.FontSize = 34;
        this.MultiplierText.Green = 182;
        this.MultiplierText.Height = 0f;
        this.MultiplierText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        ((TextRuntime)this.MultiplierText).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.MultiplierText.Red = 247;
        this.MultiplierText.Text = @"×1.0";
        this.MultiplierText.Width = 0f;
        this.MultiplierText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.MultiplierText.X = 0f;
        this.MultiplierText.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.MultiplierText.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.PauseButton.Visual.Height = 40f;
        this.PauseButton.Text = @"";
        this.PauseButton.Visual.Width = 56f;
        this.PauseButton.Visual.X = 0f;
        this.PauseButton.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.PauseButton.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.PauseButton.Visual.Y = -41f;
        this.PauseButton.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.PauseButton.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.PauseIconLeft.CornerRadius = 2.5f;
        this.PauseIconLeft.FillBlue = 250;
        this.PauseIconLeft.FillGreen = 230;
        this.PauseIconLeft.FillRed = 235;
        this.PauseIconLeft.Height = 18f;
        this.PauseIconLeft.IsFilled = true;
        this.PauseIconLeft.StrokeWidth = 0f;
        this.PauseIconLeft.Width = 5f;
        this.PauseIconLeft.X = -5f;
        this.PauseIconLeft.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.PauseIconLeft.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.PauseIconLeft.Y = 0f;
        this.PauseIconLeft.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.PauseIconLeft.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.PauseIconRight.CornerRadius = 2.5f;
        this.PauseIconRight.FillBlue = 250;
        this.PauseIconRight.FillGreen = 230;
        this.PauseIconRight.FillRed = 235;
        this.PauseIconRight.Height = 18f;
        this.PauseIconRight.IsFilled = true;
        this.PauseIconRight.StrokeWidth = 0f;
        this.PauseIconRight.Width = 5f;
        this.PauseIconRight.X = 5f;
        this.PauseIconRight.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.PauseIconRight.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.PauseIconRight.Y = 0f;
        this.PauseIconRight.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.PauseIconRight.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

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
